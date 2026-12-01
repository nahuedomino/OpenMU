// <copyright file="MagicGladiatorPvpDamageTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using MUnique.OpenMU.GameLogic;

/// <summary>
/// Tests <see cref="MagicGladiatorPvpDamage"/>.
/// </summary>
[TestFixture]
internal class MagicGladiatorPvpDamageTest
{
    /// <summary>
    /// Blast and Gigantic Storm of a Magic Gladiator or Duel Master deal 25 % less to players.
    /// </summary>
    /// <param name="classNumber">The attacker's class.</param>
    /// <param name="skill">The skill.</param>
    [TestCase((byte)12, (short)13)]
    [TestCase((byte)13, (short)13)]
    [TestCase((byte)13, (short)237)]
    [TestCase((byte)13, (short)484)]
    public void MagicGladiatorSpellsDealLessToPlayers(byte classNumber, short skill)
    {
        Assert.That(MagicGladiatorPvpDamage.Of(classNumber, skill, true), Is.EqualTo(0.75));
    }

    /// <summary>
    /// Monsters, other classes (a Dark Wizard's Blast) and other skills keep their damage.
    /// </summary>
    /// <param name="classNumber">The attacker's class, <c>null</c> for no player.</param>
    /// <param name="skill">The skill.</param>
    /// <param name="isPvp">Whether the target is a player.</param>
    [TestCase((byte)13, (short)237, false)]
    [TestCase((byte)1, (short)13, true)]
    [TestCase((byte)2, (short)13, true)]
    [TestCase((byte)13, (short)55, true)]
    [TestCase(null, (short)13, true)]
    public void OthersKeepTheirDamage(byte? classNumber, short skill, bool isPvp)
    {
        Assert.That(MagicGladiatorPvpDamage.Of(classNumber, skill, isPvp), Is.EqualTo(1.0));
    }
}
