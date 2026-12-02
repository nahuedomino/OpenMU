// <copyright file="MagicGladiatorPvpDamageTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic;

/// <summary>
/// Tests <see cref="MagicGladiatorPvpDamage"/>.
/// </summary>
[TestFixture]
internal class MagicGladiatorPvpDamageTest
{
    /// <summary>
    /// Every spell (wizardry skill) of a Magic Gladiator or Duel Master deals 25 % less to players.
    /// </summary>
    /// <param name="classNumber">The attacker's class.</param>
    [TestCase((byte)12)]
    [TestCase((byte)13)]
    public void MagicGladiatorSpellsDealLessToPlayers(byte classNumber)
    {
        Assert.That(MagicGladiatorPvpDamage.Of(classNumber, DamageType.Wizardry, true), Is.EqualTo(0.75));
    }

    /// <summary>
    /// Monsters, other classes (a Dark Wizard's spells) and the Magic Gladiator's physical skills keep their damage.
    /// </summary>
    /// <param name="classNumber">The attacker's class, <c>null</c> for no player.</param>
    /// <param name="damageType">The skill's damage type.</param>
    /// <param name="isPvp">Whether the target is a player.</param>
    [TestCase((byte)13, DamageType.Wizardry, false)]
    [TestCase((byte)0, DamageType.Wizardry, true)]
    [TestCase((byte)1, DamageType.Wizardry, true)]
    [TestCase((byte)12, DamageType.Physical, true)]
    [TestCase((byte)13, DamageType.Physical, true)]
    [TestCase(null, DamageType.Wizardry, true)]
    public void OthersKeepTheirDamage(byte? classNumber, DamageType damageType, bool isPvp)
    {
        Assert.That(MagicGladiatorPvpDamage.Of(classNumber, damageType, isPvp), Is.EqualTo(1.0));
    }
}
