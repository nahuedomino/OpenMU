// <copyright file="SkillReachTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.PlayerActions.Skills;
using MUnique.OpenMU.Pathfinding;

/// <summary>
/// Tests the server-side reach of skills (MU Volta): range, +1 on the Dark Horse, +1 slack.
/// </summary>
[TestFixture]
internal class SkillReachTest
{
    /// <summary>
    /// The Dark Horse adds one tile, the slack another one.
    /// </summary>
    [Test]
    public void MaximumDistanceIsRangePlusHorsePlusSlack()
    {
        Assert.Multiple(() =>
        {
            Assert.That(SkillReach.GetMaximumDistance(4, false), Is.EqualTo(5));
            Assert.That(SkillReach.GetMaximumDistance(4, true), Is.EqualTo(6));
        });
    }

    /// <summary>
    /// Only skills which hit around the aimed point check it: Earthshake's and Decay's do, frustum
    /// skills (Electric Spike, Chaotic Diseier) and skills without area settings don't.
    /// </summary>
    [Test]
    public void OnlySkillsHittingAroundTheAimedPointCheckIt()
    {
        var earthshake = new Skill { Range = 10, AreaSkillSettings = new AreaSkillSettings { UseTargetAreaFilter = true, TargetAreaDiameter = 10 } };
        var decay = new Skill { Range = 6, AreaSkillSettings = new AreaSkillSettings { EffectRange = 2 } };
        var diseier = new Skill { Range = 6, AreaSkillSettings = new AreaSkillSettings { UseFrustumFilter = true, FrustumDistance = 6 } };
        var force = new Skill { Range = 4 };

        Assert.Multiple(() =>
        {
            Assert.That(SkillReach.HitsAroundAimedPoint(earthshake), Is.True);
            Assert.That(SkillReach.HitsAroundAimedPoint(decay), Is.True);
            Assert.That(SkillReach.HitsAroundAimedPoint(diseier), Is.False);
            Assert.That(SkillReach.HitsAroundAimedPoint(force), Is.False);
        });
    }

    /// <summary>
    /// An aimed point within range + 1 slack is accepted without the horse; one tile further isn't.
    /// </summary>
    [Test]
    public async ValueTask AimedPointBeyondReachIsRefusedAsync()
    {
        var gameContext = GameContextTestHelper.CreateGameContext();
        var player = await PlayerTestHelper.CreatePlayerAsync(gameContext).ConfigureAwait(false);
        player.Position = new Point(100, 100);
        var decay = new Skill { Range = 6, AreaSkillSettings = new AreaSkillSettings { EffectRange = 2 } };
        var diseier = new Skill { Range = 6, AreaSkillSettings = new AreaSkillSettings { UseFrustumFilter = true, FrustumDistance = 6 } };

        Assert.Multiple(() =>
        {
            Assert.That(SkillReach.IsRidingDarkHorse(player), Is.False);
            Assert.That(SkillReach.IsAimedPointInReach(player, decay, new Point(107, 100)), Is.True);
            Assert.That(SkillReach.IsAimedPointInReach(player, decay, new Point(108, 100)), Is.False);
            Assert.That(SkillReach.IsAimedPointInReach(player, decay, new Point(200, 200)), Is.False);
            Assert.That(SkillReach.IsAimedPointInReach(player, diseier, new Point(200, 200)), Is.True);
        });
    }
}
