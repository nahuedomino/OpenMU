// <copyright file="RageSkillHitsPerTargetTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using MUnique.OpenMU.GameLogic.PlayerActions.Skills;

/// <summary>
/// Tests <see cref="RageSkillAttackAction.GetHitsPerTarget"/>.
/// </summary>
[TestFixture]
internal class RageSkillHitsPerTargetTest
{
    /// <summary>
    /// Dark Side (and its strengthener) hits a player 4 times.
    /// </summary>
    /// <param name="skillNumber">The skill.</param>
    [TestCase((short)263)]
    [TestCase((short)559)]
    public void DarkSideHitsPlayersFourTimes(short skillNumber)
    {
        Assert.That(RageSkillAttackAction.GetHitsPerTarget(skillNumber, true), Is.EqualTo(4));
    }

    /// <summary>
    /// Dark Side keeps 2 hits on monsters, and other rage skills keep 2 hits on everyone.
    /// </summary>
    /// <param name="skillNumber">The skill.</param>
    /// <param name="targetIsPlayer">Whether the target is a player.</param>
    [TestCase((short)263, false)]
    [TestCase((short)559, false)]
    [TestCase((short)262, true)]
    [TestCase((short)261, true)]
    [TestCase((short)0, true)]
    public void OthersHitTwice(short skillNumber, bool targetIsPlayer)
    {
        Assert.That(RageSkillAttackAction.GetHitsPerTarget(skillNumber, targetIsPlayer), Is.EqualTo(2));
    }
}
