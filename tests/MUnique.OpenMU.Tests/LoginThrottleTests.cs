// <copyright file="LoginThrottleTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using System.Threading;
using Moq;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.PlayerActions;
using MUnique.OpenMU.GameLogic.Views.Login;
using MUnique.OpenMU.GameServer;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence;

/// <summary>
/// Tests for the game login's wrong password lockout (MU Volta).
/// </summary>
[TestFixture]
public class LoginThrottleTests
{
    private const string LoginName = "victim";
    private const string RightPassword = "right";

    private readonly List<GameServerContext> _contexts = new();
    private DateTime _now = new(2026, 12, 10, 8, 0, 0, DateTimeKind.Utc);
    private Mock<IPlayerContext> _playerContext = null!;

    /// <summary>
    /// Sets up an account which accepts only <see cref="RightPassword"/>.
    /// </summary>
    [SetUp]
    public void SetUp()
    {
        this._playerContext = new Mock<IPlayerContext> { DefaultValue = DefaultValue.Mock };
        this._playerContext
            .Setup(c => c.AuthenticateAsync(LoginName, It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string _, string password, CancellationToken _) => password == RightPassword ? AccountState.Normal : (AccountState?)null);
    }

    /// <summary>
    /// Disposes the game server contexts.
    /// </summary>
    /// <returns>The task.</returns>
    [TearDown]
    public async Task TearDownAsync()
    {
        foreach (var context in this._contexts)
        {
            await context.DisposeAsync().ConfigureAwait(false);
        }

        this._contexts.Clear();
    }

    /// <summary>
    /// Four wrong passwords don't lock; the fifth does, for 15 minutes.
    /// </summary>
    [Test]
    public void LocksAfterFiveWrongPasswordsForFifteenMinutes()
    {
        var throttle = this.CreateThrottle();
        for (var i = 0; i < LoginThrottle.MaximumFailedAttempts - 1; i++)
        {
            Assert.That(throttle.RecordFailure(LoginName), Is.False);
        }

        Assert.That(throttle.IsLockedOut(LoginName), Is.False);
        Assert.That(throttle.RecordFailure(LoginName), Is.True);
        Assert.That(throttle.IsLockedOut("VICTIM"), Is.True, "login names are case insensitive");

        this._now += LoginThrottle.LockoutDuration - TimeSpan.FromSeconds(1);
        Assert.That(throttle.IsLockedOut(LoginName), Is.True);
        this._now += TimeSpan.FromSeconds(2);
        Assert.That(throttle.IsLockedOut(LoginName), Is.False);
    }

    /// <summary>
    /// A success clears the count, and old wrong passwords stop counting.
    /// </summary>
    [Test]
    public void SuccessAndTimeClearTheCount()
    {
        var throttle = this.CreateThrottle();
        for (var i = 0; i < LoginThrottle.MaximumFailedAttempts - 1; i++)
        {
            throttle.RecordFailure(LoginName);
        }

        throttle.RecordSuccess(LoginName);
        Assert.That(throttle.RecordFailure(LoginName), Is.False);

        for (var i = 0; i < LoginThrottle.MaximumFailedAttempts - 2; i++)
        {
            throttle.RecordFailure(LoginName);
        }

        this._now += LoginThrottle.LockoutDuration + TimeSpan.FromSeconds(1);
        Assert.That(throttle.RecordFailure(LoginName), Is.False, "the earlier wrong passwords expired");
        Assert.That(throttle.IsLockedOut("other"), Is.False);
    }

    /// <summary>
    /// After five wrong passwords in the game, even the right one is refused as temporarily blocked, without checking it.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async ValueTask GameLoginRefusesTheRightPasswordWhileLockedAsync()
    {
        var throttle = this.CreateThrottle();
        for (var i = 0; i < LoginThrottle.MaximumFailedAttempts; i++)
        {
            var guesser = await this.CreatePlayerAtLoginScreenAsync().ConfigureAwait(false);
            await new LoginAction(throttle).LoginAsync(guesser, LoginName, "guess" + i).ConfigureAwait(false);
            VerifyLoginResult(guesser, LoginResult.InvalidPassword);
        }

        var owner = await this.CreatePlayerAtLoginScreenAsync().ConfigureAwait(false);
        await new LoginAction(throttle).LoginAsync(owner, LoginName, RightPassword).ConfigureAwait(false);

        VerifyLoginResult(owner, LoginResult.TemporaryBlocked);
        this._playerContext.Verify(c => c.AuthenticateAsync(LoginName, RightPassword, It.IsAny<CancellationToken>()), Times.Never);
        Assert.That(owner.Account, Is.Null);
    }

    private static void VerifyLoginResult(Player player, LoginResult result)
    {
        Mock.Get(player.ViewPlugIns.GetPlugIn<IShowLoginResultPlugIn>()!)
            .Verify(p => p.ShowLoginResultAsync(result), Times.Once);
    }

    private LoginThrottle CreateThrottle() => new(() => this._now);

    private async ValueTask<Player> CreatePlayerAtLoginScreenAsync()
    {
        var gameServer = LoginTestSetup.CreateGameServerContext(LoginTestSetup.CreatePersistence(this._playerContext.Object), new Mock<ILoginServer>().Object);
        this._contexts.Add(gameServer);
        var player = new LoginTestPlayer(gameServer);
        await player.PlayerState.TryAdvanceToAsync(PlayerState.LoginScreen).ConfigureAwait(false);
        return player;
    }
}
