// <copyright file="IPlayerCompanionServer.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Interfaces;

using System.Threading;

/// <summary>
/// The part of a game server which a companion app or website of the players needs: the live state of the
/// character of an account, and assigning its free level up points.
/// </summary>
/// <remarks>Internal server channel. Public front ends must authorize and audit before calling it.</remarks>
public interface IPlayerCompanionServer
{
    /// <summary>
    /// Gets the session of an account on this game server, including offline leveling sessions, which the login
    /// server doesn't know.
    /// </summary>
    /// <param name="loginName">The login name of the account.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The session; <c>null</c>, if the account has none on this server.</returns>
    ValueTask<CompanionSession?> GetCompanionSessionAsync(string loginName, CancellationToken cancellationToken);

    /// <summary>
    /// Assigns free level up points to a stat of the character which the account currently plays on this server.
    /// </summary>
    /// <param name="loginName">The login name of the account.</param>
    /// <param name="characterName">The name of the character.</param>
    /// <param name="stat">The stat.</param>
    /// <param name="amount">The amount of points.</param>
    /// <param name="expectedValue">The value of the stat which the player saw, so that a repeated request isn't assigned twice; <c>null</c> skips the check.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The result.</returns>
    ValueTask<CompanionStatResult> AssignCompanionStatAsync(string loginName, string characterName, CompanionStat stat, ushort amount, int? expectedValue, CancellationToken cancellationToken);
}
