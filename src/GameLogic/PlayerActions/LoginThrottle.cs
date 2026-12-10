// <copyright file="LoginThrottle.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions;

using System.Collections.Concurrent;

/// <summary>
/// Locks an account out of the game login after too many wrong passwords, so a password can't be guessed by trying
/// without limit (MU Volta). The same rule as the website login: <see cref="MaximumFailedAttempts"/> wrong passwords,
/// each less than <see cref="LockoutDuration"/> after the previous one, lock the account for <see cref="LockoutDuration"/>.
/// While locked, even the right password is refused. A successful login clears the count.
/// </summary>
public sealed class LoginThrottle
{
    /// <summary>
    /// The wrong passwords in a row which lock the account.
    /// </summary>
    public const int MaximumFailedAttempts = 5;

    /// <summary>
    /// How long a lockout lasts, and how long a wrong password counts.
    /// </summary>
    public static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);

    private const int MaximumTrackedAccounts = 10_000;

    private readonly ConcurrentDictionary<string, Entry> _entries = new(StringComparer.OrdinalIgnoreCase);

    private readonly Func<DateTime> _utcNow;

    /// <summary>
    /// Initializes a new instance of the <see cref="LoginThrottle"/> class.
    /// </summary>
    /// <param name="utcNow">The clock; <c>null</c> for <see cref="DateTime.UtcNow"/>.</param>
    public LoginThrottle(Func<DateTime>? utcNow = null)
    {
        this._utcNow = utcNow ?? (() => DateTime.UtcNow);
    }

    /// <summary>
    /// Gets the throttle of the game servers in this process.
    /// </summary>
    public static LoginThrottle Shared { get; } = new();

    /// <summary>
    /// Gets the throttle for wrong vault pins of the game servers in this process, with the same rule, per account.
    /// A pin has only 10,000 combinations.
    /// </summary>
    public static LoginThrottle VaultPin { get; } = new();

    /// <summary>
    /// Determines whether the account is locked out.
    /// </summary>
    /// <param name="loginName">The login name.</param>
    /// <returns><c>true</c> while it is locked out.</returns>
    public bool IsLockedOut(string loginName)
        => this._entries.TryGetValue(loginName, out var entry) && entry.LockedUntil > this._utcNow();

    /// <summary>
    /// Records a wrong password.
    /// </summary>
    /// <param name="loginName">The login name.</param>
    /// <returns><c>true</c> when this wrong password locked the account.</returns>
    public bool RecordFailure(string loginName)
    {
        var now = this._utcNow();
        if (this._entries.Count >= MaximumTrackedAccounts)
        {
            this.RemoveStale(now);
        }

        var entry = this._entries.AddOrUpdate(
            loginName,
            _ => Next(new Entry(0, DateTime.MinValue, now)),
            (_, previous) => Next(now - previous.LastFailure > LockoutDuration ? new Entry(0, DateTime.MinValue, now) : previous));
        return entry.LockedUntil > now;

        Entry Next(Entry previous)
        {
            var failures = previous.Failures + 1;
            return failures >= MaximumFailedAttempts
                ? new Entry(0, now + LockoutDuration, now)
                : previous with { Failures = failures, LastFailure = now };
        }
    }

    /// <summary>
    /// Records a successful login, which clears the count.
    /// </summary>
    /// <param name="loginName">The login name.</param>
    public void RecordSuccess(string loginName) => this._entries.TryRemove(loginName, out _);

    private void RemoveStale(DateTime now)
    {
        foreach (var (key, entry) in this._entries)
        {
            if (entry.LockedUntil <= now && now - entry.LastFailure > LockoutDuration)
            {
                this._entries.TryRemove(key, out _);
            }
        }
    }

    private sealed record Entry(int Failures, DateTime LockedUntil, DateTime LastFailure);
}
