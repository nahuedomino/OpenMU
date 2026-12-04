// <copyright file="DarkWizardSpellDefenseTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic;

/// <summary>
/// Tests <see cref="DarkWizardSpellDefense"/>.
/// </summary>
[TestFixture]
internal class DarkWizardSpellDefenseTest
{
    /// <summary>
    /// A Dark Wizard, Soul Master or Grand Master spell keeps half of its damage against a player whose defense is
    /// higher than that (Flame 95 against a Dark Knight with defense 93: 2 before, now 47).
    /// </summary>
    /// <param name="classNumber">The class of the attacker.</param>
    [TestCase((byte)0)]
    [TestCase((byte)2)]
    [TestCase((byte)3)]
    public void HighDefenseTakesAtMostHalf(byte classNumber)
    {
        Assert.That(DarkWizardSpellDefense.Subtract(95, 93, classNumber, DamageType.Wizardry, true), Is.EqualTo(47));
    }

    /// <summary>
    /// A defense below half of the damage is subtracted in full, as before.
    /// </summary>
    [Test]
    public void LowDefenseIsSubtractedInFull()
    {
        Assert.That(DarkWizardSpellDefense.Subtract(95, 30, 0, DamageType.Wizardry, true), Is.EqualTo(65));
    }

    /// <summary>
    /// Monsters, other classes (Magic Gladiator 12, Summoner 20), physical and curse damage and non-players keep the
    /// full defense.
    /// </summary>
    /// <param name="classNumber">The class of the attacker, <c>null</c> for a non-player.</param>
    /// <param name="damageType">The damage type.</param>
    /// <param name="isPvp">Whether the target is a player.</param>
    [TestCase((byte)0, DamageType.Wizardry, false)]
    [TestCase((byte)12, DamageType.Wizardry, true)]
    [TestCase((byte)20, DamageType.Curse, true)]
    [TestCase((byte)0, DamageType.Physical, true)]
    [TestCase(null, DamageType.Wizardry, true)]
    public void OthersKeepFullDefense(byte? classNumber, DamageType damageType, bool isPvp)
    {
        Assert.That(DarkWizardSpellDefense.Subtract(95, 93, classNumber, damageType, isPvp), Is.EqualTo(2));
    }
}
