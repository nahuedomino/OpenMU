// <copyright file="GameServer.Companion.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameServer;

using System.Threading;
using MUnique.OpenMU.GameLogic.Administration;
using MUnique.OpenMU.Interfaces;

/// <summary>The companion app channel of a game server.</summary>
public sealed partial class GameServer : IPlayerCompanionServer
{
    private GameServerCompanion Companion => new(this._gameContext);

    /// <inheritdoc />
    public ValueTask<CompanionSession?> GetCompanionSessionAsync(string loginName, CancellationToken cancellationToken)
        => this.Companion.GetCompanionSessionAsync(loginName, cancellationToken);

    /// <inheritdoc />
    public ValueTask<CompanionStatResult> AssignCompanionStatAsync(string loginName, string characterName, CompanionStat stat, ushort amount, int? expectedValue, CancellationToken cancellationToken)
        => this.Companion.AssignCompanionStatAsync(loginName, characterName, stat, amount, expectedValue, cancellationToken);
}
