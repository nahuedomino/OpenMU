// <copyright file="ShieldLostEffectTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Moq;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.Views.Character;

/// <summary>
/// Tests that a player whose shield (SD) breaks shows the shield lost effect (the client's breaking glass bubble).
/// </summary>
[TestFixture]
public class ShieldLostEffectTest
{
    /// <summary>
    /// A hit which empties the shield shows the effect once; a hit on an empty shield doesn't.
    /// </summary>
    [Test]
    public async ValueTask HitEmptyingTheShieldShowsTheEffectAsync()
    {
        var gameContext = GameContextTestHelper.CreateGameContext();
        var attacker = await PlayerTestHelper.CreatePlayerAsync(gameContext).ConfigureAwait(false);
        var defender = await PlayerTestHelper.CreatePlayerAsync(gameContext).ConfigureAwait(false);
        defender.Attributes![Stats.MaximumHealth] = 100_000;
        defender.Attributes[Stats.CurrentHealth] = 100_000;
        defender.Attributes[Stats.MaximumShield] = 100;
        defender.Attributes[Stats.CurrentShield] = 100;
        var effects = Mock.Get(defender.ViewPlugIns.GetPlugIn<IShowEffectPlugIn>()!);

        await defender.ReflectDamageAsync(attacker, 5000).ConfigureAwait(false);
        Assume.That(defender.Attributes[Stats.CurrentShield], Is.Zero, "the reflected damage reaches the shield in PvP");
        effects.Verify(p => p.ShowEffectAsync(defender, IShowEffectPlugIn.EffectType.ShieldLost), Times.Once);

        await defender.ReflectDamageAsync(attacker, 5000).ConfigureAwait(false);
        effects.Verify(p => p.ShowEffectAsync(defender, IShowEffectPlugIn.EffectType.ShieldLost), Times.Once);
    }
}
