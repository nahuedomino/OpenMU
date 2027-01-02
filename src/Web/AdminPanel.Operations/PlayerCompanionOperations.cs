// <copyright file="PlayerCompanionOperations.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations;

using System.Security.Cryptography;
using System.Threading;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic.Administration;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.AdminAuth;

/// <summary>
/// Shows the characters of an account and assigns their free level up points, for a companion app or website which
/// authenticated the player. Everything is scoped by the login name, so a character of another account is never found.
/// </summary>
/// <param name="servers">The servers.</param>
/// <param name="persistence">The persistence context provider.</param>
/// <param name="configurations">The game configuration source.</param>
/// <param name="login">The login server.</param>
/// <param name="executor">The shared audit executor.</param>
public sealed class PlayerCompanionOperations(IServerProvider servers, IPersistenceContextProvider persistence, IDataSource<GameConfiguration> configurations, ILoginServer login, AdminOperationExecutor executor)
{
    /// <summary>
    /// Gets the characters of an account.
    /// </summary>
    /// <param name="loginName">The login name.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The characters; <c>null</c>, if the account doesn't exist.</returns>
    [NotExposedToAgents("It's for the companion app of the players; agents have accounts_get and characters_get.")]
    public async ValueTask<CompanionAccount?> GetAsync(string loginName, CancellationToken cancellationToken)
    {
        await executor.RequireAsync(AdminRoles.Companion, cancellationToken).ConfigureAwait(false);
        var configuration = await configurations.GetOwnerAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
        using var context = persistence.CreateNewPlayerContext(configuration);
        if (await context.GetAccountByLoginNameAsync(loginName, cancellationToken).ConfigureAwait(false) is not { } account)
        {
            return null;
        }

        var session = (await this.FindSessionAsync(loginName, cancellationToken).ConfigureAwait(false))?.Session;
        var experienceTable = CharacterLevelEditor.CreateExperienceTable(configuration);
        var characters = account.Characters
            .OrderBy(c => c.CharacterSlot)
            .Select(c => session?.Character is { } live && live.Name == c.Name ? live : CompanionCharacterReader.Read(c, experienceTable))
            .ToList();
        return new CompanionAccount(session is { Character: null }, characters);
    }

    /// <summary>
    /// Assigns free level up points, in the game if the character is there, otherwise in the database.
    /// </summary>
    /// <param name="loginName">The login name.</param>
    /// <param name="characterName">The character name.</param>
    /// <param name="stat">The stat.</param>
    /// <param name="amount">The amount of points.</param>
    /// <param name="expectedValue">The value of the stat which the player saw, so that a repeated request isn't assigned twice; <c>null</c> skips the check.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The result; <c>null</c>, if the account has no such character.</returns>
    [NotExposedToAgents("Only the player decides about the points of a character; agents have characters_update.")]
    public ValueTask<CompanionStatResult?> AssignStatAsync(string loginName, string characterName, CompanionStat stat, ushort amount, int? expectedValue, CancellationToken cancellationToken)
        => executor.ExecuteAsync(
            AdminRoles.Companion,
            "companion_assign_stat",
            new { loginName, characterName, stat = stat.ToString(), amount },
            _ => this.AssignStatCoreAsync(loginName, characterName, stat, amount, expectedValue, cancellationToken),
            cancellationToken,
            result => result?.Outcome == CompanionStatOutcome.Assigned);

    private async ValueTask<CompanionStatResult?> AssignStatCoreAsync(string loginName, string characterName, CompanionStat stat, ushort amount, int? expectedValue, CancellationToken cancellationToken)
    {
        if (await this.FindSessionAsync(loginName, cancellationToken).ConfigureAwait(false) is { } live)
        {
            return await live.Server.AssignCompanionStatAsync(loginName, characterName, stat, amount, expectedValue, cancellationToken).ConfigureAwait(false);
        }

        // Reservation identifiers above the byte range can't collide with the ones of game servers.
        var reservationId = RandomNumberGenerator.GetInt32(byte.MaxValue + 1, int.MaxValue);
        try
        {
            if (!await login.TryReserveAccountAsync(loginName, reservationId).ConfigureAwait(false))
            {
                return new CompanionStatResult(CompanionStatOutcome.Busy);
            }

            // An offline leveling session is logged off at the login server, so the reservation doesn't exclude it.
            // It registers itself before that, so a session which started just before the reservation is found here.
            if (await this.FindSessionAsync(loginName, cancellationToken).ConfigureAwait(false) is not null)
            {
                return new CompanionStatResult(CompanionStatOutcome.Busy);
            }

            var configuration = await configurations.GetOwnerAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
            using var context = persistence.CreateNewPlayerContext(configuration);
            var account = await context.GetAccountByLoginNameAsync(loginName, cancellationToken).ConfigureAwait(false);
            if (account?.Characters.FirstOrDefault(c => c.Name == characterName) is not { } character)
            {
                return null;
            }

            var result = CompanionStatRules.Assign(character, CharacterLevelEditor.CreateExperienceTable(configuration), stat, amount, expectedValue);
            if (result.Outcome == CompanionStatOutcome.Assigned
                && !await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false))
            {
                throw new AdminOperationException("The character could not be saved; nothing was changed.");
            }

            return result;
        }
        finally
        {
            await login.ReleaseAccountReservationAsync(loginName, reservationId).ConfigureAwait(false);
        }
    }

    private async ValueTask<(IPlayerCompanionServer Server, CompanionSession Session)?> FindSessionAsync(string loginName, CancellationToken cancellationToken)
    {
        foreach (var server in servers.Servers.OfType<IGameServer>())
        {
            // Without the live state of every game server, a saved character could be changed while it's played.
            if (server is not IPlayerCompanionServer companionServer)
            {
                throw new AdminOperationException("The game server doesn't support the companion operations.", AdminOperationErrorKind.Unavailable);
            }

            if (await companionServer.GetCompanionSessionAsync(loginName, cancellationToken).ConfigureAwait(false) is { } session)
            {
                return (companionServer, session);
            }
        }

        return null;
    }
}
