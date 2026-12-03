// <copyright file="MagicGladiatorSpellDamageTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic;

/// <summary>
/// Tests <see cref="MagicGladiatorSpellDamage"/>.
/// </summary>
[TestFixture]
internal class MagicGladiatorSpellDamageTest
{
    /// <summary>
    /// Every spell (wizardry skill) of a Magic Gladiator or Duel Master deals half damage, to players and monsters.
    /// </summary>
    /// <param name="classNumber">The attacker's class.</param>
    [TestCase((byte)12)]
    [TestCase((byte)13)]
    public void MagicGladiatorSpellsDealHalf(byte classNumber)
    {
        Assert.That(MagicGladiatorSpellDamage.Of(classNumber, DamageType.Wizardry), Is.EqualTo(0.5));
    }

    /// <summary>
    /// Other classes (a Dark Wizard's spells), monsters and the Magic Gladiator's physical skills keep their damage.
    /// </summary>
    /// <param name="classNumber">The attacker's class, <c>null</c> for no player.</param>
    /// <param name="damageType">The skill's damage type.</param>
    [TestCase((byte)0, DamageType.Wizardry)]
    [TestCase((byte)1, DamageType.Wizardry)]
    [TestCase((byte)12, DamageType.Physical)]
    [TestCase((byte)13, DamageType.Physical)]
    [TestCase(null, DamageType.Wizardry)]
    public void OthersKeepTheirDamage(byte? classNumber, DamageType damageType)
    {
        Assert.That(MagicGladiatorSpellDamage.Of(classNumber, damageType), Is.EqualTo(1.0));
    }
}
