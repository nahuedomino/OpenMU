// <copyright file="RageSkillAttackActionTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.PlayerActions.Skills;
using MUnique.OpenMU.Pathfinding;
using MonsterAttribute = MUnique.OpenMU.Persistence.BasicModel.MonsterAttribute;
using MonsterDefinition = MUnique.OpenMU.Persistence.BasicModel.MonsterDefinition;

/// <summary>
/// Tests the <see cref="RageSkillAttackAction"/>.
/// </summary>
[TestFixture]
internal class RageSkillAttackActionTest
{
    private const ushort DarkSideNumber = 263;

    /// <summary>
    /// Tests that a rage attack during a map change (no current map) is ignored
    /// instead of throwing a <see cref="NullReferenceException"/>.
    /// </summary>
    [Test]
    public async ValueTask AttackWithoutMapIsIgnoredAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        await player.SkillList!.AddLearnedSkillAsync(new Skill { Number = 263, Range = 4 }).ConfigureAwait(false);
        player.CurrentMap = null;

        Assert.DoesNotThrowAsync(async () => await new RageSkillAttackAction().AttackAsync(player, 0xFFFF, 263).ConfigureAwait(false));
    }
    /// <summary>
    /// Tests that a rage attack (Dark Side) consumes the mana of the skill, like every other attack skill.
    /// </summary>
    [Test]
    public async ValueTask AttackConsumesManaAsync()
    {
        var (player, monster) = await CreatePlayerAndMonsterAsync(100).ConfigureAwait(false);

        await new RageSkillAttackAction().AttackAsync(player, monster.Id, DarkSideNumber).ConfigureAwait(false);

        Assert.That(player.Attributes![Stats.CurrentMana], Is.EqualTo(30));
    }

    /// <summary>
    /// Tests that a rage attack (Dark Side) is refused when the player doesn't have enough mana.
    /// </summary>
    [Test]
    public async ValueTask AttackWithoutEnoughManaIsRefusedAsync()
    {
        var (player, monster) = await CreatePlayerAndMonsterAsync(50).ConfigureAwait(false);

        await new RageSkillAttackAction().AttackAsync(player, monster.Id, DarkSideNumber).ConfigureAwait(false);
        await Task.Delay(600).ConfigureAwait(false); // the hits run 200 ms apart in the background

        Assert.That(player.Attributes![Stats.CurrentMana], Is.EqualTo(50));
        Assert.That(monster.Health, Is.EqualTo(monster.Attributes[Stats.MaximumHealth]));
    }

    private static async ValueTask<(Player Player, Monster Monster)> CreatePlayerAndMonsterAsync(float mana)
    {
        var gameContext = GameContextTestHelper.CreateGameContext();
        var player = await PlayerTestHelper.CreatePlayerAsync(gameContext).ConfigureAwait(false);
        var darkSide = new Persistence.BasicModel.Skill { Number = (short)DarkSideNumber, Range = 4, DamageType = DamageType.Physical };
        darkSide.ConsumeRequirements.Add(new Persistence.BasicModel.AttributeRequirement { Attribute = Stats.CurrentMana, MinimumValue = 70 });
        await player.SkillList!.AddLearnedSkillAsync(darkSide).ConfigureAwait(false);
        player.Attributes![Stats.MaximumMana] = 1000;
        player.Attributes[Stats.CurrentMana] = mana;

        var monsterDefinition = new MonsterDefinition { Id = Guid.NewGuid(), ObjectKind = NpcObjectKind.Monster };
        monsterDefinition.Attributes.Add(new MonsterAttribute { AttributeDefinition = Stats.MaximumHealth, Value = 1_000_000 });
        var map = await gameContext.GetMapAsync(0).ConfigureAwait(false);
        var spawnArea = new MonsterSpawnArea
        {
            MonsterDefinition = monsterDefinition,
            GameMap = map!.Definition,
            SpawnTrigger = SpawnTrigger.Automatic,
            X1 = 101,
            Y1 = 100,
            X2 = 101,
            Y2 = 100,
            Quantity = 1,
        };
        var monster = new Monster(spawnArea, monsterDefinition, map, NullDropGenerator.Instance, new Mock<INpcIntelligence>().Object, gameContext.PlugInManager, gameContext.PathFinderPool);
        monster.Initialize();
        await map.AddAsync(monster).ConfigureAwait(false);
        await player.MoveAsync(new Point(100, 100)).ConfigureAwait(false);
        return (player, monster);
    }
}
