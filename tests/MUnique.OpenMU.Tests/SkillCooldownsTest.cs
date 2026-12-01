// <copyright file="SkillCooldownsTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;

/// <summary>
/// Tests the <see cref="SkillCooldowns"/> as <see cref="Player.TryConsumeForSkillAsync"/> applies them.
/// </summary>
[TestFixture]
internal class SkillCooldownsTest
{
    /// <summary>
    /// Chaotic Diseier can't be cast again within 0.5 s (less the tolerance), and the refused cast costs nothing.
    /// </summary>
    [Test]
    public async ValueTask ChaoticDiseierWaitsHalfASecondAsync()
    {
        var (player, entry) = await CreatePlayerWithSkillAsync(SkillCooldowns.ChaoticDiseier).ConfigureAwait(false);

        Assert.That(await player.TryConsumeForSkillAsync(entry).ConfigureAwait(false), Is.True);
        Assert.That(await player.TryConsumeForSkillAsync(entry).ConfigureAwait(false), Is.False);
        Assert.That(player.Attributes![Stats.CurrentMana], Is.EqualTo(75));

        await Task.Delay(500).ConfigureAwait(false);
        Assert.That(await player.TryConsumeForSkillAsync(entry).ConfigureAwait(false), Is.True);
        Assert.That(player.Attributes[Stats.CurrentMana], Is.EqualTo(50));
    }

    /// <summary>
    /// Sleep and its master skill wait 10 s between casts.
    /// </summary>
    /// <param name="number">The skill number.</param>
    [TestCase(SkillCooldowns.Sleep)]
    [TestCase(SkillCooldowns.SleepStrengthener)]
    public async ValueTask SleepWaitsTenSecondsAsync(short number)
    {
        var (player, entry) = await CreatePlayerWithSkillAsync(number).ConfigureAwait(false);

        Assert.That(await player.TryConsumeForSkillAsync(entry).ConfigureAwait(false), Is.True);
        Assert.That(await player.TryConsumeForSkillAsync(entry).ConfigureAwait(false), Is.False);
        Assert.That(player.SkillReadyAt[number] - DateTime.UtcNow, Is.GreaterThan(TimeSpan.FromSeconds(9.5)));
    }

    /// <summary>
    /// A skill without a cooldown can be cast right again.
    /// </summary>
    [Test]
    public async ValueTask OtherSkillsHaveNoCooldownAsync()
    {
        var (player, entry) = await CreatePlayerWithSkillAsync(236).ConfigureAwait(false);

        Assert.That(await player.TryConsumeForSkillAsync(entry).ConfigureAwait(false), Is.True);
        Assert.That(await player.TryConsumeForSkillAsync(entry).ConfigureAwait(false), Is.True);
    }

    private static async ValueTask<(Player Player, DataModel.Entities.SkillEntry Entry)> CreatePlayerWithSkillAsync(short number)
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var skill = new Persistence.BasicModel.Skill { Number = number };
        skill.ConsumeRequirements.Add(new Persistence.BasicModel.AttributeRequirement { Attribute = Stats.CurrentMana, MinimumValue = 25 });
        await player.SkillList!.AddLearnedSkillAsync(skill).ConfigureAwait(false);
        player.Attributes![Stats.MaximumMana] = 1000;
        player.Attributes[Stats.CurrentMana] = 100;
        return (player, player.SkillList.GetSkill((ushort)number)!);
    }
}
