// <copyright file="SleepImmunityTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.Pathfinding;

/// <summary>
/// Tests <see cref="Player.SleepImmunity"/>: a player can't be put to sleep again right after a sleep.
/// </summary>
[TestFixture]
public class SleepImmunityTest
{
    /// <summary>
    /// A player woken up is immune to sleep for a while, then can be put to sleep again.
    /// </summary>
    [Test]
    public async ValueTask WokenPlayerIsImmuneForFiveSecondsAsync()
    {
        var gameContext = GameContextTestHelper.CreateGameContext();
        var summoner = await PlayerTestHelper.CreatePlayerAsync(gameContext).ConfigureAwait(false);
        var target = await PlayerTestHelper.CreatePlayerAsync(gameContext).ConfigureAwait(false);
        await summoner.MoveAsync(new Point(100, 100)).ConfigureAwait(false);
        await target.MoveAsync(new Point(101, 100)).ConfigureAwait(false);
        var sleep = CreateSleep();

        await target.ApplyMagicEffectAsync(summoner, sleep).ConfigureAwait(false);
        Assert.That(target.Attributes![Stats.IsAsleep], Is.GreaterThan(0));

        // Woken up (as by a hit), a new sleep is refused for 5 s.
        await target.MagicEffectList.ClearAllEffectsProducingSpecificStatAsync(Stats.IsAsleep).ConfigureAwait(false);
        Assert.That(target.Attributes[Stats.IsAsleep], Is.Zero);
        await target.ApplyMagicEffectAsync(summoner, sleep).ConfigureAwait(false);
        Assert.That(target.Attributes[Stats.IsAsleep], Is.Zero);

        target.SleepImmuneUntil = DateTime.UtcNow.AddMilliseconds(-1);
        await target.ApplyMagicEffectAsync(summoner, sleep).ConfigureAwait(false);
        Assert.That(target.Attributes[Stats.IsAsleep], Is.GreaterThan(0));
    }

    /// <summary>
    /// The immunity lasts from the end of the sleep: the sleep's duration plus 5 s.
    /// </summary>
    [Test]
    public async ValueTask ImmunityStartsWhenTheSleepEndsAsync()
    {
        var gameContext = GameContextTestHelper.CreateGameContext();
        var summoner = await PlayerTestHelper.CreatePlayerAsync(gameContext).ConfigureAwait(false);
        var target = await PlayerTestHelper.CreatePlayerAsync(gameContext).ConfigureAwait(false);
        var before = DateTime.UtcNow;

        await target.ApplyMagicEffectAsync(summoner, CreateSleep()).ConfigureAwait(false);

        Assert.That(target.SleepImmuneUntil, Is.GreaterThanOrEqualTo(before + TimeSpan.FromSeconds(5) + Player.SleepImmunity));
    }

    /// <summary>
    /// A high level target still sleeps 5 s: its level is subtracted before the 5 s cap, not after it.
    /// </summary>
    [Test]
    public async ValueTask HighLevelTargetSleepsFiveSecondsAsync()
    {
        var gameContext = GameContextTestHelper.CreateGameContext();
        var summoner = await PlayerTestHelper.CreatePlayerAsync(gameContext).ConfigureAwait(false);
        var target = await PlayerTestHelper.CreatePlayerAsync(gameContext).ConfigureAwait(false);
        target.Attributes![Stats.Level] = 400;
        var sleep = CreateSleep(durationPvp: 10);
        var before = DateTime.UtcNow;

        await target.ApplyMagicEffectAsync(summoner, sleep).ConfigureAwait(false);

        Assert.That(target.Attributes[Stats.IsAsleep], Is.GreaterThan(0));
        var sleptUntil = target.SleepImmuneUntil - Player.SleepImmunity;
        Assert.That(sleptUntil - before, Is.EqualTo(Player.SleepMaximumDuration).Within(TimeSpan.FromMilliseconds(500)));
    }

    private static SkillEntry CreateSleep(float durationPvp = 5)
    {
        static Persistence.BasicModel.PowerUpDefinitionValue Constant(float value) => new() { ConstantValue = { Value = value } };
        var effect = new Persistence.BasicModel.MagicEffectDefinition
        {
            Number = 72,
            Chance = Constant(1),
            ChancePvp = Constant(1),
            Duration = Constant(5),
            DurationPvp = Constant(durationPvp),
            DurationDependsOnTargetLevel = true,
            PlayerTargetLevelDivisor = 100,
            MonsterTargetLevelDivisor = 20,
        };
        effect.PowerUpDefinitions.Add(new Persistence.BasicModel.PowerUpDefinition { TargetAttribute = Stats.IsAsleep, Boost = Constant(1) });
        var skill = new Persistence.BasicModel.Skill { Number = 219, SkillType = DataModel.Configuration.SkillType.Buff, MagicEffectDef = effect };
        return new SkillEntry { Skill = skill };
    }
}
