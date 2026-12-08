// <copyright file="DarkLordFireBurstWeaponTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.PlayerActions.Skills;
using MUnique.OpenMU.Pathfinding;
using MUnique.OpenMU.Persistence.InMemory;
using MUnique.OpenMU.PlugIns;
using MUnique.OpenMU.GameLogic.Views;
using MonsterDefinition = MUnique.OpenMU.Persistence.BasicModel.MonsterDefinition;

/// <summary>
/// A Dark Lord's Fire Burst deals damage with any weapon, e.g. a Blade with Cyclone.
/// </summary>
[TestFixture]
public class DarkLordFireBurstWeaponTest
{
    private GameConfiguration _configuration = null!;

    /// <summary>
    /// Creates the season 6 data once for all tests.
    /// </summary>
    [OneTimeSetUp]
    public async Task SetUpAsync()
    {
        var contextProvider = new InMemoryPersistenceContextProvider();
        var dataInitialization = new Persistence.Initialization.VersionSeasonSix.DataInitialization(contextProvider, new NullLoggerFactory());
        await dataInitialization.CreateInitialDataAsync(1, false).ConfigureAwait(false);
        using var context = contextProvider.CreateNewContext();
        this._configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).First();

        // Live since 2026-12-08 (dl-weapon-skills.sql): Falling Slash, Lunge and Cyclone qualify the Dark Lord.
        var darkLord = this._configuration.CharacterClasses.Single(c => c.Number == 16);
        foreach (var skill in this._configuration.Skills.Where(s => s.Number is 19 or 20 or 22))
        {
            skill.QualifiedCharacters.Add(darkLord);
        }

        // Live since 2026-12-04 (dark-lord-pvp.sql): Fire Burst PvM 1 x and PvP 0.8 x the skill multiplier (2 + Ene / 2000).
        var fireBurst = this._configuration.Skills.Single(s => s.Number == 61);
        fireBurst.AttributeRelationships.Add(new Persistence.BasicModel.AttributeRelationship { TargetAttribute = Stats.SkillFinalMultiplierPvm, InputOperand = 1, InputAttribute = Stats.SkillMultiplier });
        fireBurst.AttributeRelationships.Add(new Persistence.BasicModel.AttributeRelationship { TargetAttribute = Stats.SkillFinalMultiplier, InputOperand = 0.8f, InputAttribute = Stats.SkillMultiplier });
    }

    /// <summary>
    /// Fire Burst hits the monster with a Blade (Cyclone) and with a Battle Scepter (Force Wave).
    /// </summary>
    /// <param name="group">The weapon's item group.</param>
    /// <param name="number">The weapon's item number.</param>
    [TestCase(2, 8)] // Battle Scepter
    [TestCase(0, 5)] // Blade
    public async ValueTask FireBurstDealsDamageAsync(byte group, short number)
    {
        var gameContext = GameContextTestHelper.CreateGameContext();
        gameContext.Configuration.HitsPerOneItemDurability = 1000;
        var player = await this.CreateDarkLordAsync(gameContext, group, number).ConfigureAwait(false);
        var monster = await CreateMonsterAsync(gameContext, new Point(102, 100)).ConfigureAwait(false);
        var healthBefore = monster.Attributes[Stats.CurrentHealth];

        await new TargetedSkillDefaultPlugin().PerformSkillAsync(player, monster, 61).ConfigureAwait(false);

        Assert.That(player.SkillList!.ContainsSkill(group == 0 ? (ushort)22 : (ushort)66), Is.True, "the weapon skill");
        Assert.That(monster.Attributes[Stats.CurrentHealth], Is.LessThan(healthBefore));
    }

    private static async ValueTask<Monster> CreateMonsterAsync(IGameContext gameContext, Point position)
    {
        var monsterDefinition = new MonsterDefinition { ObjectKind = NpcObjectKind.Monster };
        monsterDefinition.Attributes.Add(new Persistence.BasicModel.MonsterAttribute { AttributeDefinition = Stats.MaximumHealth, Value = 1_000_000 });
        var map = await gameContext.GetMapAsync(0).ConfigureAwait(false);
        var spawnArea = new MonsterSpawnArea
        {
            MonsterDefinition = monsterDefinition,
            GameMap = map!.Definition,
            X1 = position.X,
            Y1 = position.Y,
            X2 = position.X,
            Y2 = position.Y,
            Quantity = 1,
        };

        var monster = new Monster(spawnArea, monsterDefinition, map, NullDropGenerator.Instance, new Mock<INpcIntelligence>().Object, gameContext.PlugInManager, gameContext.PathFinderPool);
        monster.Initialize();
        await map.AddAsync(monster).ConfigureAwait(false);
        return monster;
    }

    private async ValueTask<Player> CreateDarkLordAsync(IGameContext gameContext, byte group, short number)
    {
        var darkLord = this._configuration.CharacterClasses.Single(c => c.Number == 16);
        var characterMock = new Mock<Character>();
        characterMock.SetupAllProperties();
        characterMock.Setup(c => c.LearnedSkills).Returns(new List<SkillEntry>
        {
            new() { Skill = this._configuration.Skills.Single(s => s.Number == 61) },
        });
        characterMock.Setup(c => c.Attributes).Returns(new List<StatAttribute>());
        characterMock.Setup(c => c.DropItemGroups).Returns(new List<DropItemGroup>());
        var inventoryMock = new Mock<ItemStorage>();
        inventoryMock.SetupAllProperties();
        inventoryMock.Setup(i => i.Items).Returns(new List<Item>
        {
            this.CreateItem(group, number, 0),
            this.CreateItem(6, 21, 1), // Cross Shield
        });

        var character = characterMock.Object;
        character.Inventory = inventoryMock.Object;
        character.CurrentMap = gameContext.Configuration.Maps.First(m => m.Number == 0);
        character.PositionX = 100;
        character.PositionY = 100;
        character.CharacterClass = darkLord;
        foreach (var attributeDef in darkLord.StatAttributes)
        {
            character.Attributes.Add(new StatAttribute(attributeDef.Attribute!, attributeDef.BaseValue));
        }

        character.Attributes.Single(a => a.Definition == Stats.Level).Value = 240;
        character.Attributes.Single(a => a.Definition == Stats.BaseStrength).Value = 400;
        character.Attributes.Single(a => a.Definition == Stats.BaseAgility).Value = 200;
        character.Attributes.Single(a => a.Definition == Stats.BaseEnergy).Value = 300;
        character.Attributes.Single(a => a.Definition == Stats.BaseLeadership).Value = 200;

        var player = new DarkLordPlayer(gameContext);
        await PlayerTestHelper.EnterWorldAsync(player, character).ConfigureAwait(false);
        await player.PlayerState.TryAdvanceToAsync(PlayerState.EnteredWorld).ConfigureAwait(false);
        var map = await gameContext.GetMapAsync(0).ConfigureAwait(false);
        await map!.AddAsync(player).ConfigureAwait(false);
        player.Attributes![Stats.CurrentMana] = 10_000;
        player.Attributes[Stats.CurrentAbility] = 10_000;
        return player;
    }

    private Item CreateItem(byte group, short number, byte slot)
    {
        return new Persistence.BasicModel.Item
        {
            Definition = this._configuration.Items.Single(i => i.Group == group && i.Number == number),
            ItemSlot = slot,
            Durability = 50,
            HasSkill = true,
        };
    }

    private sealed class DarkLordPlayer : Player
    {
        public DarkLordPlayer(IGameContext gameContext)
            : base(gameContext)
        {
        }

        protected override ICustomPlugInContainer<IViewPlugIn> CreateViewPlugInContainer() => new MockViewPlugInContainer();
    }
}
