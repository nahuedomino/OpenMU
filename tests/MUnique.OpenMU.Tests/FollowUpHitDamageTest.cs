// <copyright file="FollowUpHitDamageTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using MUnique.OpenMU.GameLogic.PlayerActions.Skills;

/// <summary>
/// Tests <see cref="FollowUpHitDamage"/>.
/// </summary>
[TestFixture]
internal class FollowUpHitDamageTest
{
    /// <summary>
    /// Fire Slash's (and its strengthener's) second hit on a target deals half damage.
    /// </summary>
    /// <param name="skill">The skill number.</param>
    /// <param name="hitNumber">The hit number on the target.</param>
    [TestCase((short)55, 2)]
    [TestCase((short)55, 3)]
    [TestCase((short)490, 2)]
    public void FireSlashFollowUpHitDealsHalf(short skill, int hitNumber)
    {
        Assert.That(FollowUpHitDamage.Of(skill, hitNumber), Is.EqualTo(0.5));
    }

    /// <summary>
    /// The first hit and other skills keep their damage.
    /// </summary>
    /// <param name="skill">The skill number.</param>
    /// <param name="hitNumber">The hit number on the target.</param>
    [TestCase((short)55, 1)]
    [TestCase((short)490, 1)]
    [TestCase((short)236, 2)]
    [TestCase((short)238, 2)]
    public void OthersKeepTheirDamage(short skill, int hitNumber)
    {
        Assert.That(FollowUpHitDamage.Of(skill, hitNumber), Is.EqualTo(1.0));
    }
}
