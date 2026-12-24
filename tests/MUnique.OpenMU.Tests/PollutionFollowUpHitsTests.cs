// <copyright file="PollutionFollowUpHitsTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.PlayerActions.Skills;
using MUnique.OpenMU.Pathfinding;
using BasicModel = MUnique.OpenMU.Persistence.BasicModel;

/// <summary>
/// MU Volta: Pollution (Book of Lagle) pays its mana and AG once per cast; the damage ticks of the Lagul don't.
/// </summary>
[TestFixture]
public class PollutionFollowUpHitsTests
{
    private const ushort Pollution = 225;
    private const int ManaCost = 120;
    private const int AbilityCost = 15;

    /// <summary>
    /// The cast pays mana and AG once; five ticks afterwards keep hitting without paying again.
    /// </summary>
    [Test]
    public async Task TicksDontPayManaAndAbilityAgainAsync()
    {
        var (attacker, defender) = await this.CreatePlayersAsync().ConfigureAwait(false);
        await using var a = attacker;
        await using var d = defender;
        var action = new AreaSkillAttackAction();

        var performed = await action.AttackAsync(attacker, defender.Id, Pollution, defender.Position, 0).ConfigureAwait(false);
        var manaAfterCast = attacker.Attributes![Stats.CurrentMana];
        var abilityAfterCast = attacker.Attributes[Stats.CurrentAbility];
        var healthAfterCast = defender.Attributes![Stats.CurrentHealth];

        for (var i = 0; i < 5; i++)
        {
            Assert.That(
                await action.PerformFollowUpHitsAsync(attacker, defender.Id, Pollution, defender.Position, 0, attacker.CurrentMap).ConfigureAwait(false),
                Is.True);
        }

        Assert.Multiple(() =>
        {
            Assert.That(performed, Is.True);
            Assert.That(manaAfterCast, Is.EqualTo(ManaCost * 10 - ManaCost));
            Assert.That(abilityAfterCast, Is.EqualTo(AbilityCost * 10 - AbilityCost));
            Assert.That(attacker.Attributes[Stats.CurrentMana], Is.EqualTo(manaAfterCast));
            Assert.That(attacker.Attributes[Stats.CurrentAbility], Is.EqualTo(abilityAfterCast));
            Assert.That(defender.Attributes[Stats.CurrentHealth], Is.LessThan(healthAfterCast));
        });
    }

    /// <summary>
    /// A cast which can't be paid isn't performed, so the handler schedules no ticks for it.
    /// </summary>
    [Test]
    public async Task CastWithoutManaIsNotPerformedAsync()
    {
        var (attacker, defender) = await this.CreatePlayersAsync().ConfigureAwait(false);
        await using var a = attacker;
        await using var d = defender;
        attacker.Attributes![Stats.CurrentMana] = ManaCost - 1;
        var healthBefore = defender.Attributes![Stats.CurrentHealth];

        var performed = await new AreaSkillAttackAction().AttackAsync(attacker, defender.Id, Pollution, defender.Position, 0).ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(performed, Is.False);
            Assert.That(attacker.Attributes[Stats.CurrentMana], Is.EqualTo(ManaCost - 1));
            Assert.That(attacker.Attributes[Stats.CurrentAbility], Is.EqualTo(AbilityCost * 10));
            Assert.That(defender.Attributes[Stats.CurrentHealth], Is.EqualTo(healthBefore));
        });
    }

    /// <summary>
    /// The ticks stop when the caster died or is no longer on the map of the cast.
    /// </summary>
    /// <param name="dead">Whether the caster died (otherwise the cast map differs).</param>
    [TestCase(true)]
    [TestCase(false)]
    public async Task TicksStopWhenCasterIsGoneAsync(bool dead)
    {
        var (attacker, defender) = await this.CreatePlayersAsync().ConfigureAwait(false);
        await using var a = attacker;
        await using var d = defender;
        var action = new AreaSkillAttackAction();
        await action.AttackAsync(attacker, defender.Id, Pollution, defender.Position, 0).ConfigureAwait(false);
        var castMap = attacker.CurrentMap;
        if (dead)
        {
            attacker.IsAlive = false;
        }
        else
        {
            castMap = null;
        }

        var healthBefore = defender.Attributes![Stats.CurrentHealth];

        var hit = await action.PerformFollowUpHitsAsync(attacker, defender.Id, Pollution, defender.Position, 0, castMap).ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(hit, Is.False);
            Assert.That(defender.Attributes[Stats.CurrentHealth], Is.EqualTo(healthBefore));
        });
    }

    private async Task<(Player Attacker, Player Defender)> CreatePlayersAsync()
    {
        var attacker = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var gameContext = attacker.GameContext;
        gameContext.Configuration.AreaSkillHitsPlayer = true;
        gameContext.Configuration.Maps.Single().BattleZone = new BattleZoneDefinition();
        var defender = await PlayerTestHelper.CreatePlayerAsync(gameContext).ConfigureAwait(false);
        attacker.Position = new Point(10, 10);
        defender.Position = new Point(11, 10);
        attacker.Attributes!.AddElement(new ConstValueAttribute(1, Stats.AttackRatePvp), Stats.AttackRatePvp);
        var skill = new BasicModel.Skill
        {
            Number = (short)Pollution,
            Range = 6,
            AttackDamage = 10,
            DamageType = DamageType.Physical,
            SkillType = SkillType.AreaSkillAutomaticHits,
        };
        skill.ConsumeRequirements.Add(new BasicModel.AttributeRequirement { Attribute = Stats.CurrentMana, MinimumValue = ManaCost });
        skill.ConsumeRequirements.Add(new BasicModel.AttributeRequirement { Attribute = Stats.CurrentAbility, MinimumValue = AbilityCost });
        await attacker.SkillList!.AddLearnedSkillAsync(skill).ConfigureAwait(false);
        attacker.Attributes[Stats.CurrentMana] = ManaCost * 10;
        attacker.Attributes[Stats.CurrentAbility] = AbilityCost * 10;
        defender.Attributes![Stats.CurrentHealth] = 1_000_000;
        return (attacker, defender);
    }
}
