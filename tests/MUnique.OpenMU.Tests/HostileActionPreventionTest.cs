// <copyright file="HostileActionPreventionTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using System.ComponentModel;
using System.Runtime.InteropServices;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.Pathfinding;

/// <summary>
/// Tests <see cref="Player.IsHostileActionPrevented"/>, which area debuffs (Weakness, Innovation) check before they
/// land on a player, like an attack.
/// </summary>
[TestFixture]
public class HostileActionPreventionTest
{
    /// <summary>
    /// A player attack restriction plugin (MU Volta: party members, area PvP) prevents a hostile action, and an attack.
    /// </summary>
    [Test]
    public async ValueTask RestrictionPlugInPreventsHostileActionsAsync()
    {
        var gameContext = GameContextTestHelper.CreateGameContext();
        var attacker = await PlayerTestHelper.CreatePlayerAsync(gameContext).ConfigureAwait(false);
        var defender = await PlayerTestHelper.CreatePlayerAsync(gameContext).ConfigureAwait(false);
        await attacker.MoveAsync(new Point(100, 100)).ConfigureAwait(false);
        await defender.MoveAsync(new Point(101, 100)).ConfigureAwait(false);

        Assert.That(defender.IsHostileActionPrevented(attacker), Is.False);

        gameContext.PlugInManager.RegisterPlugInAtPlugInPoint<IPlayerAttackRestrictionPlugIn>(new RefuseAllPlugIn());

        Assert.That(defender.IsHostileActionPrevented(attacker), Is.True);
        Assert.That(await defender.AttackByAsync(attacker, null, false).ConfigureAwait(false), Is.Null);
    }

    /// <summary>
    /// Refuses every attack between players.
    /// </summary>
    [Guid("0E2B6C51-2D4B-4C2F-9A27-6F1C3D8E5A10")]
    private sealed class RefuseAllPlugIn : IPlayerAttackRestrictionPlugIn
    {
        /// <inheritdoc />
        public void CheckAttack(Player attacker, Player defender, CancelEventArgs eventArgs) => eventArgs.Cancel = true;
    }
}
