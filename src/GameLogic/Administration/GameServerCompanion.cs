// <copyright file="GameServerCompanion.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Administration;

using System.Threading;
using MUnique.OpenMU.GameLogic.PlayerActions.Character;
using MUnique.OpenMU.Interfaces;

/// <summary>
/// Reads and changes the character which an account currently plays on a game server, for a companion app.
/// </summary>
/// <param name="context">The owning game context.</param>
public sealed class GameServerCompanion(IGameContext context) : IPlayerCompanionServer
{
    private readonly IncreaseStatsAction _increaseStatsAction = new();

    /// <inheritdoc />
    public async ValueTask<CompanionSession?> GetCompanionSessionAsync(string loginName, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return await this.FindPlayerAsync(loginName).ConfigureAwait(false) is { } player
            ? new CompanionSession(CompanionCharacterReader.Read(player))
            : null;
    }

    /// <inheritdoc />
    public async ValueTask<CompanionStatResult> AssignCompanionStatAsync(string loginName, string characterName, CompanionStat stat, ushort amount, int? expectedValue, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfZero(amount);
        if (await this.FindPlayerAsync(loginName).ConfigureAwait(false) is not { } player)
        {
            return new(CompanionStatOutcome.Busy);
        }

        // The same lock as the packet handlers and saves hold, so the state can't change between check and assignment.
        return await player.RunPersistenceExclusiveAsync(
            async () =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (CompanionCharacterReader.Read(player) is not { } before
                    || !string.Equals(before.Name, characterName, StringComparison.Ordinal))
                {
                    return new CompanionStatResult(CompanionStatOutcome.Busy);
                }

                if (CompanionStatRules.Check(before, stat, amount, expectedValue) is { } refusal)
                {
                    return new CompanionStatResult(refusal, 0, before);
                }

                if (player.CurrentMiniGame is not null)
                {
                    return new CompanionStatResult(CompanionStatOutcome.InMiniGame, 0, before);
                }

                await this._increaseStatsAction.IncreaseStatsAsync(player, CompanionCharacterReader.GetAttribute(stat), amount).ConfigureAwait(false);
                var after = CompanionCharacterReader.Read(player) ?? before;
                return new CompanionStatResult(CompanionStatOutcome.Assigned, before.FreePoints - after.FreePoints, after);
            },
            cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Finds the player of an account. A player which is just being saved and removed is found as well, because it's
    /// in the player list until it was saved; an offline leveling session is registered before its player is in the list.
    /// </summary>
    private async ValueTask<Player?> FindPlayerAsync(string loginName)
    {
        if (context.OfflinePlayerManager.TryGetPlayer(loginName, out var offlinePlayer))
        {
            return offlinePlayer;
        }

        var players = await context.GetPlayersAsync().ConfigureAwait(false);
        return players.FirstOrDefault(p => p.Account?.LoginName == loginName);
    }
}
