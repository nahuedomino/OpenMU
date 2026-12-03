// <copyright file="PvpHitChanceTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using MUnique.OpenMU.GameLogic;

/// <summary>
/// Tests <see cref="PvpHitChance"/>.
/// </summary>
[TestFixture]
internal class PvpHitChanceTest
{
    /// <summary>
    /// The chance is attack / (attack + defense).
    /// </summary>
    /// <param name="attackRate">The attack rate.</param>
    /// <param name="defenseRate">The defense rate.</param>
    /// <param name="expected">The expected chance.</param>
    [TestCase(1950f, 550f, 0.78f)] // level 200 DK, 300 Agility, against the same
    [TestCase(880f, 550f, 0.6154f)] // level 200 RF, 100 Agility, against that DK (was 0.375)
    [TestCase(1000f, 1000f, 0.5f)] // defense as high as the attack no longer means 3 %
    [TestCase(100f, 0f, 1f)]
    public void ChanceIsAttackOverAttackPlusDefense(float attackRate, float defenseRate, float expected)
    {
        Assert.That(PvpHitChance.Of(attackRate, defenseRate), Is.EqualTo(expected).Within(0.001f));
    }

    /// <summary>
    /// The chance never goes below 3 %.
    /// </summary>
    /// <param name="attackRate">The attack rate.</param>
    /// <param name="defenseRate">The defense rate.</param>
    [TestCase(0f, 500f)]
    [TestCase(-10f, 500f)]
    [TestCase(10f, 100000f)]
    public void ChanceHasAMinimum(float attackRate, float defenseRate)
    {
        Assert.That(PvpHitChance.Of(attackRate, defenseRate), Is.EqualTo(PvpHitChance.Minimum));
    }
}
