// <copyright file="RageFighterMultiHitDefenseTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using MUnique.OpenMU.GameLogic;

/// <summary>
/// Tests <see cref="RageFighterMultiHitDefense"/>.
/// </summary>
[TestFixture]
internal class RageFighterMultiHitDefenseTest
{
    /// <summary>
    /// The Rage Fighter's Vitality skills subtract 65 % of a player's defense.
    /// </summary>
    /// <param name="skillNumber">The skill.</param>
    [TestCase((short)260)]
    [TestCase((short)261)]
    [TestCase((short)262)]
    [TestCase((short)270)]
    [TestCase((short)558)]
    public void VitalitySkillsTake65PercentAgainstPlayers(short skillNumber)
    {
        Assert.That(RageFighterMultiHitDefense.Of(skillNumber, true), Is.EqualTo(0.65));
    }

    /// <summary>
    /// Dark Side and Dragon Roar subtract half of a player's defense.
    /// </summary>
    /// <param name="skillNumber">The skill.</param>
    [TestCase((short)263)]
    [TestCase((short)559)]
    [TestCase((short)264)]
    [TestCase((short)560)]
    public void DarkSideAndDragonRoarHalveDefenseAgainstPlayers(short skillNumber)
    {
        Assert.That(RageFighterMultiHitDefense.Of(skillNumber, true), Is.EqualTo(0.5));
    }

    /// <summary>
    /// Monsters keep their full defense, and other skills (Dragon Slasher, Flame Strike) or plain hits keep the
    /// full defense of players.
    /// </summary>
    /// <param name="skillNumber">The skill, <c>null</c> for a plain hit.</param>
    /// <param name="isPvp">Whether the target is a player.</param>
    [TestCase((short)262, false)]
    [TestCase((short)263, false)]
    [TestCase((short)264, false)]
    [TestCase((short)265, true)]
    [TestCase((short)236, true)]
    [TestCase(null, true)]
    public void OthersKeepFullDefense(short? skillNumber, bool isPvp)
    {
        Assert.That(RageFighterMultiHitDefense.Of(skillNumber, isPvp), Is.EqualTo(1.0));
    }
}
