// <copyright file="NovaPvpTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using System.ComponentModel;
using System.Runtime.InteropServices;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.PlayerActions.Skills;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.Pathfinding;
using BasicModel = MUnique.OpenMU.Persistence.BasicModel;

/// <summary>
/// Tests that nova reaches players like other area skills (MU Volta: a fully charged nova did no damage to players).
/// </summary>
[TestFixture]
public class NovaPvpTests
{
    private const short NovaStartNumber = 58;
    private const short NovaNumber = 40;

    /// <summary>
    /// A nova released without a target (e.g. fully charged) hits a player in range when area skills hit players,
    /// and the hit passes the attack restrictions as an area hit without an explicit target.
    /// </summary>
    [Test]
    public async Task NovaWithoutTargetHitsPlayerInRangeAsync()
    {
        var (attacker, defender, restriction) = await this.SetupAsync(areaSkillHitsPlayer: true).ConfigureAwait(false);
        await using var a = attacker;
        await using var d = defender;
        var healthBefore = defender.Attributes![Stats.CurrentHealth];

        await this.CastNovaAsync(attacker, defender, null).ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(defender.Attributes[Stats.CurrentHealth], Is.LessThan(healthBefore));
            Assert.That(restriction.Contexts, Has.Count.EqualTo(1));
            Assert.That(restriction.Contexts[0]?.Skill.Number, Is.EqualTo(NovaNumber));
            Assert.That(restriction.Contexts[0]?.ExplicitTargetId, Is.EqualTo(ushort.MaxValue));
        });
    }

    /// <summary>
    /// A nova released on a player passes that player as the explicit area target.
    /// </summary>
    [Test]
    public async Task NovaReleasedOnPlayerPassesExplicitTargetAsync()
    {
        var (attacker, defender, restriction) = await this.SetupAsync(areaSkillHitsPlayer: true).ConfigureAwait(false);
        await using var a = attacker;
        await using var d = defender;
        var healthBefore = defender.Attributes![Stats.CurrentHealth];

        await this.CastNovaAsync(attacker, defender, defender.Id).ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(defender.Attributes[Stats.CurrentHealth], Is.LessThan(healthBefore));
            Assert.That(restriction.Contexts, Has.Count.EqualTo(1));
            Assert.That(restriction.Contexts[0]?.ExplicitTargetId, Is.EqualTo(defender.Id));
        });
    }

    /// <summary>
    /// Without <see cref="GameConfiguration.AreaSkillHitsPlayer"/>, a nova without a target leaves players alone.
    /// </summary>
    [Test]
    public async Task NovaWithoutTargetSparesPlayersWhenAreaSkillsDontHitPlayersAsync()
    {
        var (attacker, defender, restriction) = await this.SetupAsync(areaSkillHitsPlayer: false).ConfigureAwait(false);
        await using var a = attacker;
        await using var d = defender;
        var healthBefore = defender.Attributes![Stats.CurrentHealth];

        await this.CastNovaAsync(attacker, defender, null).ConfigureAwait(false);

        Assert.That(defender.Attributes[Stats.CurrentHealth], Is.EqualTo(healthBefore));
        Assert.That(restriction.Contexts, Is.Empty);
    }

    /// <summary>
    /// A restriction plugin (MU Volta area PvP rules) can still refuse the nova hit.
    /// </summary>
    [Test]
    public async Task RestrictionCanRefuseNovaHitAsync()
    {
        var (attacker, defender, restriction) = await this.SetupAsync(areaSkillHitsPlayer: true).ConfigureAwait(false);
        await using var a = attacker;
        await using var d = defender;
        restriction.Refuse = true;
        var healthBefore = defender.Attributes![Stats.CurrentHealth];

        await this.CastNovaAsync(attacker, defender, null).ConfigureAwait(false);

        Assert.That(defender.Attributes[Stats.CurrentHealth], Is.EqualTo(healthBefore));
        Assert.That(restriction.Contexts, Has.Count.EqualTo(1));
    }

    /// <summary>
    /// A fully charged nova waits for the client's release, so the aimed player of a release that comes 700 ms after
    /// the last stage (more than the 500 ms between stages) is still the explicit target (MU Volta).
    /// </summary>
    [Test]
    public async Task FullyChargedNovaWaitsForTheReleaseTargetAsync()
    {
        var (attacker, defender, restriction) = await this.SetupAsync(areaSkillHitsPlayer: true).ConfigureAwait(false);
        await using var a = attacker;
        await using var d = defender;

        await new NovaSkillStartPlugin().PerformSkillAsync(attacker, attacker, (ushort)NovaStartNumber).ConfigureAwait(false);
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (attacker.Attributes![Stats.NovaStageDamage] < 1320 && DateTime.UtcNow < deadline)
        {
            await Task.Delay(20).ConfigureAwait(false);
        }

        Assert.That(attacker.Attributes[Stats.NovaStageDamage], Is.EqualTo(1320), "nova didn't reach the last stage");
        await Task.Delay(700).ConfigureAwait(false);
        Assert.That(restriction.Contexts, Is.Empty, "nova fired before the release window ended");
        attacker.SkillCancelTokenSource!.CancelWithExtraTarget(defender.Id);
        await Task.Delay(1000).ConfigureAwait(false);

        Assert.That(restriction.Contexts, Has.Count.EqualTo(1));
        Assert.That(restriction.Contexts[0]?.ExplicitTargetId, Is.EqualTo(defender.Id));
    }

    private async Task<(Player Attacker, Player Defender, RecordingRestriction Restriction)> SetupAsync(bool areaSkillHitsPlayer)
    {
        var attacker = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var gameContext = attacker.GameContext;
        gameContext.Configuration.AreaSkillHitsPlayer = areaSkillHitsPlayer;
        gameContext.Configuration.Maps.Single().BattleZone = new BattleZoneDefinition();
        var defender = await PlayerTestHelper.CreatePlayerAsync(gameContext).ConfigureAwait(false);
        await attacker.MoveAsync(new Point(100, 100)).ConfigureAwait(false);
        await defender.MoveAsync(new Point(101, 100)).ConfigureAwait(false);
        attacker.Attributes!.AddElement(new ConstValueAttribute(1, Stats.AttackRatePvp), Stats.AttackRatePvp);

        var novaStart = new BasicModel.Skill { Number = NovaStartNumber, Range = 6, SkillType = SkillType.Other };
        var nova = new BasicModel.Skill
        {
            Number = NovaNumber,
            Range = 6,
            AttackDamage = 10,
            DamageType = DamageType.Physical,
            SkillType = SkillType.AreaSkillAutomaticHits,
        };
        gameContext.Configuration.Skills.Add(novaStart);
        gameContext.Configuration.Skills.Add(nova);
        await attacker.SkillList!.AddLearnedSkillAsync(novaStart).ConfigureAwait(false);
        await attacker.SkillList.AddLearnedSkillAsync(nova).ConfigureAwait(false);

        var restriction = new RecordingRestriction();
        gameContext.PlugInManager.RegisterPlugInAtPlugInPoint<IPlayerAttackRestrictionPlugIn>(restriction);
        return (attacker, defender, restriction);
    }

    private async Task CastNovaAsync(Player attacker, Player defender, ushort? releaseTarget)
    {
        await new NovaSkillStartPlugin().PerformSkillAsync(attacker, attacker, (ushort)NovaStartNumber).ConfigureAwait(false);
        Assert.That(attacker.SkillCancelTokenSource, Is.Not.Null, "nova didn't start");

        // Releasing without a target ends the nova like a full charge does.
        attacker.SkillCancelTokenSource!.CancelWithExtraTarget(releaseTarget);

        // The nova waits 500 ms after its animation before the hits.
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (attacker.SkillCancelTokenSource is not null && DateTime.UtcNow < deadline)
        {
            await Task.Delay(50).ConfigureAwait(false);
        }

        await Task.Delay(1000).ConfigureAwait(false);
    }

    [Guid("6A0C1F2E-7D3B-4E59-9C84-2B1E5F7A9D31")]
    private sealed class RecordingRestriction : IPlayerAttackRestrictionPlugIn
    {
        public List<AreaSkillAttackContext?> Contexts { get; } = new();

        public bool Refuse { get; set; }

        public void CheckAttack(Player attacker, Player defender, CancelEventArgs eventArgs)
        {
            this.Contexts.Add(AreaSkillAttackContext.Current);
            eventArgs.Cancel |= this.Refuse;
        }
    }
}
