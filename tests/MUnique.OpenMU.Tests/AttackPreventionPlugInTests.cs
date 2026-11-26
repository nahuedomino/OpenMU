// <copyright file="AttackPreventionPlugInTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using System.ComponentModel;
using System.Runtime.InteropServices;
using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.Pathfinding;
using BasicModel = MUnique.OpenMU.Persistence.BasicModel;

/// <summary>
/// Tests the <see cref="IAttackPreventionPlugIn"/> plugin point between players and monsters.
/// </summary>
[TestFixture]
public class AttackPreventionPlugInTests
{
    /// <summary>
    /// Verifies that a prevented monster attack, poison and reflected damage don't damage the player.
    /// </summary>
    [Test]
    public async ValueTask PreventedDamageOnPlayerAsync()
    {
        var (player, monster) = await CreateAsync(prevent: true).ConfigureAwait(false);
        var healthBefore = player.Attributes![Stats.CurrentHealth];

        var hitInfo = await player.AttackByAsync(monster, null, false).ConfigureAwait(false);
        await player.ApplyPoisonDamageAsync(monster, 10).ConfigureAwait(false);
        await player.ApplyBleedingDamageAsync(monster, 10).ConfigureAwait(false);
        await player.ReflectDamageAsync(monster, 10).ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(hitInfo, Is.Null);
            Assert.That(player.Attributes[Stats.CurrentHealth], Is.EqualTo(healthBefore));
        });
    }

    /// <summary>
    /// Verifies that a prevented player attack, poison and reflected damage don't damage the monster.
    /// </summary>
    [Test]
    public async ValueTask PreventedDamageOnMonsterAsync()
    {
        var (player, monster) = await CreateAsync(prevent: true).ConfigureAwait(false);
        var healthBefore = monster.Health;

        var hitInfo = await monster.AttackByAsync(player, null, false).ConfigureAwait(false);
        await monster.ApplyPoisonDamageAsync(player, 10).ConfigureAwait(false);
        await monster.ApplyBleedingDamageAsync(player, 10).ConfigureAwait(false);
        await monster.ReflectDamageAsync(player, 10).ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(hitInfo, Is.Null);
            Assert.That(monster.Health, Is.EqualTo(healthBefore));
        });
    }

    /// <summary>
    /// Verifies that damage still applies when no plugin prevents it.
    /// </summary>
    [Test]
    public async ValueTask DamageWithoutPreventionAsync()
    {
        var (player, monster) = await CreateAsync(prevent: false).ConfigureAwait(false);
        var playerHealthBefore = player.Attributes![Stats.CurrentHealth];
        var monsterHealthBefore = monster.Health;

        await player.ApplyPoisonDamageAsync(monster, 10).ConfigureAwait(false);
        await monster.ApplyPoisonDamageAsync(player, 10).ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(player.Attributes[Stats.CurrentHealth], Is.LessThan(playerHealthBefore));
            Assert.That(monster.Health, Is.LessThan(monsterHealthBefore));
        });
    }

    private static async ValueTask<(Player Player, Monster Monster)> CreateAsync(bool prevent)
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var gameContext = player.GameContext;
        if (prevent)
        {
            gameContext.PlugInManager.RegisterPlugInAtPlugInPoint<IAttackPreventionPlugIn>(new PreventAll());
        }

        var mapDefinition = new BasicModel.GameMapDefinition { Number = 77, TerrainData = new byte[ushort.MaxValue + 3] };
        gameContext.Configuration.Maps.Add(mapDefinition);
        var map = new GameMap(mapDefinition, TimeSpan.FromMinutes(1), 8);
        player.Position = new Point(100, 100);
        player.SetCurrentMapSilently(map);

        // A unique id, because the attributes of monster definitions are cached by their id.
        var monsterDefinition = new BasicModel.MonsterDefinition { Id = Guid.NewGuid(), Designation = "Spider" };
        monsterDefinition.Attributes.Add(new BasicModel.MonsterAttribute { AttributeDefinition = Stats.MaximumHealth, Value = 1000 });
        var spawnArea = new MonsterSpawnArea
        {
            MonsterDefinition = monsterDefinition,
            GameMap = mapDefinition,
            X1 = 101,
            Y1 = 100,
            X2 = 101,
            Y2 = 100,
            Quantity = 1,
        };
        var monster = new Monster(
            spawnArea,
            monsterDefinition,
            map,
            NullDropGenerator.Instance,
            new Mock<INpcIntelligence>().Object,
            gameContext.PlugInManager,
            gameContext.PathFinderPool);
        monster.Initialize();
        return (player, monster);
    }

    [Guid("2B9E64C1-7F0A-4D83-9E5B-C16A0F3D8E27")]
    private sealed class PreventAll : IAttackPreventionPlugIn
    {
        public void CheckAttack(IAttacker attacker, IAttackable defender, CancelEventArgs eventArgs) => eventArgs.Cancel = true;
    }
}
