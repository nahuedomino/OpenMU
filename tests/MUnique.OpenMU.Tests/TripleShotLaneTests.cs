// <copyright file="TripleShotLaneTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using System.ComponentModel;
using System.Runtime.InteropServices;
using Moq;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.PlayerActions.Skills;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.GameLogic.Views.World;
using MUnique.OpenMU.Pathfinding;
using BasicModel = MUnique.OpenMU.Persistence.BasicModel;

/// <summary>
/// MU Volta: Triple Shot arrows fly past targets the attacker may not damage, and the
/// <see cref="IProjectileLaneCoveragePlugIn"/> lets every arrow hit a close target. Earth Shake doesn't push
/// targets the attacker may not damage.
/// </summary>
[TestFixture]
public class TripleShotLaneTests
{
    private const short TripleShot = 24;

    /// <summary>
    /// Without a coverage plugin, a target 2 tiles ahead is only in the middle lane; with it, every arrow hits.
    /// </summary>
    /// <param name="withCoverage">Whether the coverage plugin is registered.</param>
    /// <param name="expectedHits">The expected number of hits.</param>
    /// <param name="distance">The distance of the target.</param>
    [TestCase(false, 1, 2)]
    [TestCase(true, 3, 2)]
    [TestCase(false, 3, 1)]
    public async Task CloseTargetTakesEveryArrowWithCoveragePlugInAsync(bool withCoverage, int expectedHits, int distance)
    {
        var (attacker, defender, _) = await this.CreateDuelAsync(new Point(10, (byte)(10 + distance))).ConfigureAwait(false);
        await using var a = attacker;
        await using var d = defender;
        if (withCoverage)
        {
            attacker.GameContext.PlugInManager.RegisterPlugIn<IProjectileLaneCoveragePlugIn, CoverUpToTwoTiles>();
        }

        var counter = new HitCounter();
        attacker.GameContext.PlugInManager.RegisterPlugInAtPlugInPoint<IAttackableGotHitPlugIn>(counter);

        await new AreaSkillAttackAction().AttackAsync(attacker, defender.Id, (ushort)TripleShot, defender.Position, 0).ConfigureAwait(false);

        Assert.That(counter.Hits, Is.EqualTo(expectedHits));
    }

    /// <summary>
    /// A friendly player between the Elf and the aimed opponent doesn't stop the middle arrow.
    /// </summary>
    [Test]
    public async Task FriendlyPlayerDoesNotBlockTheArrowAsync()
    {
        var (attacker, enemy, restriction) = await this.CreateDuelAsync(new Point(10, 15)).ConfigureAwait(false);
        await using var a = attacker;
        await using var e = enemy;
        await using var friend = await PlayerTestHelper.CreatePlayerAsync(attacker.GameContext).ConfigureAwait(false);
        friend.Position = new Point(10, 12);
        await friend.CurrentMap!.AddAsync(friend).ConfigureAwait(false);
        restriction.Protected.Add(friend);
        var enemyHealth = enemy.Attributes![Stats.CurrentHealth];
        var friendHealth = friend.Attributes![Stats.CurrentHealth];

        await new AreaSkillAttackAction().AttackAsync(attacker, enemy.Id, (ushort)TripleShot, enemy.Position, 0).ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(enemy.Attributes[Stats.CurrentHealth], Is.LessThan(enemyHealth));
            Assert.That(friend.Attributes[Stats.CurrentHealth], Is.EqualTo(friendHealth));
        });
    }

    /// <summary>
    /// Earth Shake pushes a target the attacker may damage, but not one it may not (e.g. a party member).
    /// </summary>
    /// <param name="isProtected">Whether the restriction plugin protects the target.</param>
    [TestCase(false)]
    [TestCase(true)]
    public async Task EarthShakePushesOnlyTargetsWhichMayBeDamagedAsync(bool isProtected)
    {
        var (attacker, target, restriction) = await this.CreateDuelAsync(new Point(11, 10)).ConfigureAwait(false);
        await using var a = attacker;
        await using var t = target;
        if (isProtected)
        {
            restriction.Protected.Add(target);
        }

        var skillEntry = new BasicModel.SkillEntry { Skill = new BasicModel.Skill { Number = 62 } };
        await new EarthShakeSkillPlugIn().AfterTargetGotAttackedAsync(attacker, target, skillEntry, attacker.Position, null).ConfigureAwait(false);

        Assert.That(target.Position, isProtected ? Is.EqualTo(new Point(11, 10)) : Is.Not.EqualTo(new Point(11, 10)));
    }

    private async Task<(Player Attacker, Player Defender, ProtectingRestriction Restriction)> CreateDuelAsync(Point defenderPosition)
    {
        var attacker = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var gameContext = attacker.GameContext;
        gameContext.Configuration.AreaSkillHitsPlayer = true;
        gameContext.Configuration.Maps.Single().BattleZone = new BattleZoneDefinition();
        var defender = await PlayerTestHelper.CreatePlayerAsync(gameContext).ConfigureAwait(false);
        attacker.Position = new Point(10, 10);
        defender.Position = defenderPosition;
        await attacker.CurrentMap!.AddAsync(attacker).ConfigureAwait(false);
        await defender.CurrentMap!.AddAsync(defender).ConfigureAwait(false);
        defender.Attributes!.AddElement(new ConstValueAttribute(1_000_000, Stats.MaximumHealth), Stats.MaximumHealth);
        defender.Attributes[Stats.CurrentHealth] = 1_000_000;
        attacker.Attributes!.AddElement(new ConstValueAttribute(1, Stats.AttackRatePvp), Stats.AttackRatePvp);
        var skill = new BasicModel.Skill
        {
            Number = TripleShot,
            Range = 6,
            AttackDamage = 10,
            DamageType = DamageType.Physical,
            SkillType = SkillType.AreaSkillAutomaticHits,
            AreaSkillSettings = new BasicModel.AreaSkillSettings
            {
                UseFrustumFilter = true,
                FrustumStartWidth = 1f,
                FrustumEndWidth = 4.5f,
                FrustumDistance = 7f,
                ProjectileCount = 3,
                MinimumNumberOfHitsPerTarget = 1,
                MaximumNumberOfHitsPerTarget = 3,
                MaximumNumberOfHitsPerAttack = 3,
                HitChancePerDistanceMultiplier = 1f,
            },
        };
        await attacker.SkillList!.AddLearnedSkillAsync(skill).ConfigureAwait(false);
        var restriction = new ProtectingRestriction();
        gameContext.PlugInManager.RegisterPlugInAtPlugInPoint<IPlayerAttackRestrictionPlugIn>(restriction);
        return (attacker, defender, restriction);
    }

    [Guid("6F2B8E41-0C7D-4A93-9E15-B3D8A62C47F0")]
    private sealed class ProtectingRestriction : IPlayerAttackRestrictionPlugIn
    {
        public HashSet<Player> Protected { get; } = new();

        public void CheckAttack(Player attacker, Player defender, CancelEventArgs eventArgs)
        {
            eventArgs.Cancel |= this.Protected.Contains(defender);
        }
    }

    [Guid("8B3E1F27-5C9A-4D60-A2E7-0F4B9C81D365")]
    private sealed class HitCounter : IAttackableGotHitPlugIn
    {
        public int Hits { get; private set; }

        public void AttackableGotHit(IAttackable attackable, IAttacker attacker, HitInfo hitInfo) => this.Hits++;
    }

    [Guid("1A7C5D93-2E4F-4B68-8D01-F9C3E6B2A754")]
    private sealed class CoverUpToTwoTiles : IProjectileLaneCoveragePlugIn
    {
        public short Key => TripleShot;

        public bool IsCoveredByAllProjectiles(Player attacker, IAttackable target, double distance) => Math.Floor(distance) <= 2;
    }
}
