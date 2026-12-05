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
    /// Dark Side (and its strengthener) hits each target, player or monster, 4 times.
    /// </summary>
    /// <param name="skillNumber">The skill.</param>
    [TestCase((short)263)]
    [TestCase((short)559)]
    public void DarkSideHitsFourTimes(short skillNumber)
    {
        Assert.That(RageSkillAttackAction.GetHitsPerTarget(skillNumber), Is.EqualTo(4));
    }

    /// <summary>
    /// Other rage skills keep 2 hits.
    /// </summary>
    /// <param name="skillNumber">The skill.</param>
    [TestCase((short)262)]
    [TestCase((short)261)]
    [TestCase((short)0)]
    public void OthersHitTwice(short skillNumber)
    {
        Assert.That(RageSkillAttackAction.GetHitsPerTarget(skillNumber), Is.EqualTo(2));
    }
}
