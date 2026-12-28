// <copyright file="MonsterKillRecoveryTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.GameLogic.Attributes;

/// <summary>
/// Tests the recovery of a player after killing a monster.
/// </summary>
[TestFixture]
public class MonsterKillRecoveryTest
{
    /// <summary>
    /// Tests that a kill doesn't round down the fractions which come from the recovery over time.
    /// Otherwise, characters with few health points lose a big part of that recovery while hunting.
    /// </summary>
    [Test]
    public async Task KillKeepsFractionOfHealthAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var health = player.Attributes![Stats.MaximumHealth] - 10.25f;
        player.Attributes[Stats.CurrentHealth] = health;

        await player.AfterKilledMonsterAsync().ConfigureAwait(false);

        Assert.That(player.Attributes[Stats.CurrentHealth], Is.EqualTo(health).Within(0.001f));
    }

    /// <summary>
    /// Tests that the recovery after a kill adds the share of the maximum health, up to the maximum.
    /// </summary>
    /// <param name="missingHealth">The missing health before the kill.</param>
    /// <param name="expectedMissingHealth">The expected missing health after the kill.</param>
    [TestCase(10.25f, 5.25f)]
    [TestCase(3f, 0f)]
    public async Task KillRecoversHealthUpToMaximumAsync(float missingHealth, float expectedMissingHealth)
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var maximum = player.Attributes![Stats.MaximumHealth];
        player.Attributes.AddElement(new ConstantElement(5f / maximum), Stats.HealthAfterMonsterKillMultiplier);
        player.Attributes[Stats.CurrentHealth] = maximum - missingHealth;

        await player.AfterKilledMonsterAsync().ConfigureAwait(false);

        Assert.That(player.Attributes[Stats.CurrentHealth], Is.EqualTo(maximum - expectedMissingHealth).Within(0.001f));
    }
}
