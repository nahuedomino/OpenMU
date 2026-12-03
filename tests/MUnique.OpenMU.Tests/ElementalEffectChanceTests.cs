// <copyright file="ElementalEffectChanceTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using System.Runtime.InteropServices;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.PlugIns;

/// <summary>
/// MU Volta: the <see cref="IElementalEffectChancePlugIn"/> of a skill changes the chance of its elemental effect.
/// </summary>
[TestFixture]
public class ElementalEffectChanceTests
{
    private const short IceArrow = 51;

    /// <summary>
    /// Without a strategy the resistance chance stays; with one, the strategy decides (clamped to 0..1).
    /// </summary>
    [Test]
    public async Task StrategyDecidesTheChanceAsync()
    {
        await using var attacker = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        await using var target = await PlayerTestHelper.CreatePlayerAsync(attacker.GameContext).ConfigureAwait(false);

        Assert.That(AttackableExtensions.GetElementalEffectChance(attacker, target, IceArrow, 0.5), Is.EqualTo(0.5));

        attacker.GameContext.PlugInManager.RegisterPlugIn<IElementalEffectChancePlugIn, QuarterOfDefault>();
        Assert.Multiple(() =>
        {
            Assert.That(AttackableExtensions.GetElementalEffectChance(attacker, target, IceArrow, 1), Is.EqualTo(0.25));
            Assert.That(AttackableExtensions.GetElementalEffectChance(attacker, target, IceArrow, 8), Is.EqualTo(1));
            Assert.That(AttackableExtensions.GetElementalEffectChance(attacker, target, 52, 1), Is.EqualTo(1));
        });
    }

    /// <summary>
    /// Ice Arrow: a quarter of the default chance.
    /// </summary>
    [Guid("0B6D4E0A-7F3C-4C1A-9E52-3B8D1F6A2C47")]
    public class QuarterOfDefault : IElementalEffectChancePlugIn
    {
        /// <inheritdoc />
        public short Key => IceArrow;

        /// <inheritdoc />
        public double GetChance(IAttacker attacker, IAttackable target, double defaultChance) => defaultChance / 4;
    }
}
