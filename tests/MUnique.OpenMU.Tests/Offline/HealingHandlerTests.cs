// <copyright file="HealingHandlerTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests.Offline;

using Moq;
using MUnique.OpenMU.DataModel;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.MuHelper;
using MUnique.OpenMU.GameLogic.Offline;
using MUnique.OpenMU.GameServer.RemoteView.MuHelper;
using MUnique.OpenMU.Pathfinding;

/// <summary>
/// Tests for <see cref="HealingHandler"/>.
/// </summary>
[TestFixture]
public class HealingHandlerTests
{
    private IGameContext _gameContext = null!;

    /// <summary>
    /// Sets up a fresh game context before each test.
    /// </summary>
    [SetUp]
    public void SetUp()
    {
        this._gameContext = GameContextTestHelper.CreateGameContext();
    }

    /// <summary>
    /// Tests that <see cref="HealingHandler.PerformHealthRecoveryAsync"/> does nothing
    /// when config is null.
    /// </summary>
    [Test]
    public async ValueTask DoesNothingWhenConfigNullAsync()
    {
        // Arrange
        var player = await this.CreateOfflinePlayerAsync().ConfigureAwait(false);
        var handler = new HealingHandler(player, null);

        // Act
        await handler.PerformHealthRecoveryAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Tests that <see cref="HealingHandler.PerformHealthRecoveryAsync"/> does not consume
    /// a potion when the player's HP is above the threshold.
    /// </summary>
    [Test]
    public async ValueTask DoesNotUsePotionAboveThresholdAsync()
    {
        // Arrange
        var player = await this.CreateOfflinePlayerAsync().ConfigureAwait(false);
        var maxHp = player.Attributes![Stats.MaximumHealth];
        player.Attributes[Stats.CurrentHealth] = maxHp * 0.9f;

        var potion = this.CreateHealthPotion();
        await player.Inventory!.AddItemAsync((byte)(InventoryConstants.FirstEquippableItemSlotIndex + 12), potion).ConfigureAwait(false);

        var config = new MuHelperSettings
        {
            UseHealPotion = true,
            PotionThresholdPercent = 50,
        };

        var handler = new HealingHandler(player, config);

        // Act
        await handler.PerformHealthRecoveryAsync().ConfigureAwait(false);

        // Assert
        Assert.That(player.Inventory?.GetItem(potion.ItemSlot), Is.Not.Null);
    }

    /// <summary>
    /// The client's MU Helper has no mana potion setting: a player's offline session drinks mana potions
    /// when the potion setting is on, like the HP potions.
    /// </summary>
    /// <param name="useHealPotion">The potion setting of the client's MU Helper.</param>
    [TestCase(true)]
    [TestCase(false)]
    public void PlayersDrinkManaPotionsWithThePotionSetting(bool useHealPotion)
    {
        Assert.That(new MuHelperSettings { UseHealPotion = useHealPotion }.UseManaPotion, Is.EqualTo(useHealPotion));
    }

    /// <summary>
    /// Tests that the elf heals her health with Heal, even when Recovery (which restores the shield only)
    /// comes first in her skill list. Picking Recovery made her cast it on herself on every tick.
    /// </summary>
    [Test]
    public async ValueTask SelfHealUsesHealNotRecoveryAsync()
    {
        var player = await this.CreateOfflinePlayerAsync().ConfigureAwait(false);
        await AddRegenerationSkillAsync(player, 234, Stats.CurrentShield, range: 6).ConfigureAwait(false);
        await AddRegenerationSkillAsync(player, 26, Stats.CurrentHealth, range: 6).ConfigureAwait(false);
        var maxHp = player.Attributes![Stats.MaximumHealth];
        player.Attributes[Stats.CurrentHealth] = maxHp * 0.5f;
        player.Attributes[Stats.CurrentShield] = 0;

        var handler = new HealingHandler(player, new MuHelperSettings { AutoHeal = true, HealThresholdPercent = 80 });
        await handler.PerformHealthRecoveryAsync().ConfigureAwait(false);

        Assert.That(player.Attributes[Stats.CurrentHealth], Is.GreaterThan(maxHp * 0.5f));
        Assert.That(player.Attributes[Stats.CurrentShield], Is.EqualTo(0));
    }

    /// <summary>
    /// Tests that Recovery alone is never cast to heal health.
    /// </summary>
    [Test]
    public async ValueTask RecoveryIsNotUsedAsHealAsync()
    {
        var player = await this.CreateOfflinePlayerAsync().ConfigureAwait(false);
        await AddRegenerationSkillAsync(player, 234, Stats.CurrentShield, range: 6).ConfigureAwait(false);
        var maxHp = player.Attributes![Stats.MaximumHealth];
        player.Attributes[Stats.CurrentHealth] = maxHp * 0.5f;
        player.Attributes[Stats.CurrentShield] = 0;

        var handler = new HealingHandler(player, new MuHelperSettings { AutoHeal = true, HealThresholdPercent = 80 });
        await handler.PerformHealthRecoveryAsync().ConfigureAwait(false);

        Assert.That(player.Attributes[Stats.CurrentShield], Is.EqualTo(0));
        Assert.That(player.Attributes[Stats.CurrentHealth], Is.EqualTo(maxHp * 0.5f));
    }

    /// <summary>
    /// Tests that a party member is healed within the reach of Heal (6 + 2 tiles), even with a hunting range of 1,
    /// and not further away or on another map.
    /// </summary>
    /// <param name="distance">The distance of the member in tiles.</param>
    /// <param name="sameMap">Whether the member is on the elf's map.</param>
    /// <param name="healed">Whether the member is expected to be healed.</param>
    [TestCase(5, true, true)]
    [TestCase(8, true, true)]
    [TestCase(9, true, false)]
    [TestCase(1, false, false)]
    public async ValueTask PartyHealUsesTheSkillRangeAsync(int distance, bool sameMap, bool healed)
    {
        var player = await this.CreateOfflinePlayerAsync().ConfigureAwait(false);
        var member = await PlayerTestHelper.CreatePlayerAsync(this._gameContext).ConfigureAwait(false);
        await AddRegenerationSkillAsync(player, 234, Stats.CurrentShield, range: 6).ConfigureAwait(false);
        await AddRegenerationSkillAsync(player, 26, Stats.CurrentHealth, range: 6).ConfigureAwait(false);
        var map = CreateMap(1);
        player.SetCurrentMapSilently(map);
        member.SetCurrentMapSilently(sameMap ? map : CreateMap(2));
        player.Position = new Point(100, 100);
        member.Position = new Point((byte)(100 + distance), 100);
        player.IsAlive = true;
        member.IsAlive = true;
        var maxHp = member.Attributes![Stats.MaximumHealth];
        member.Attributes[Stats.CurrentHealth] = maxHp * 0.5f;
        member.Attributes[Stats.CurrentShield] = 0;
        var party = this._gameContext.PartyManager.CreateParty();
        await party.AddAsync(player).ConfigureAwait(false);
        await party.AddAsync(member).ConfigureAwait(false);

        var handler = new HealingHandler(player, new MuHelperSettings { AutoHealParty = true, HealPartyThresholdPercent = 80, HuntingRange = 1 });
        await handler.PerformHealthRecoveryAsync().ConfigureAwait(false);

        Assert.That(member.Attributes[Stats.CurrentHealth] > maxHp * 0.5f, Is.EqualTo(healed));
        Assert.That(member.Attributes[Stats.CurrentShield], Is.EqualTo(0));
    }

    /// <summary>
    /// MU Volta: a heal costs mana and takes the time of a cast, during which nothing else is cast.
    /// </summary>
    [Test]
    public async ValueTask HealCostsManaAndTimeAsync()
    {
        var (player, combat, handler) = await this.CreateHealerAsync().ConfigureAwait(false);

        Assert.That(await handler.PerformHealthRecoveryAsync().ConfigureAwait(false), Is.True);
        Assert.That(player.Attributes![Stats.CurrentMana], Is.EqualTo(80));
        Assert.That(combat.IsSwingInProgress, Is.True);

        player.Attributes[Stats.CurrentHealth] = 1;
        Assert.That(await handler.PerformHealthRecoveryAsync().ConfigureAwait(false), Is.False, "the attack has to wait for the next heal");
        Assert.That(player.Attributes[Stats.CurrentHealth], Is.EqualTo(1));

        while (combat.IsSwingInProgress)
        {
            combat.AdvanceTick();
        }

        Assert.That(await handler.PerformHealthRecoveryAsync().ConfigureAwait(false), Is.True);
        Assert.That(player.Attributes[Stats.CurrentHealth], Is.GreaterThan(1));
        Assert.That(player.Attributes[Stats.CurrentMana], Is.EqualTo(60));
    }

    /// <summary>
    /// MU Volta: without enough mana or while being stunned nothing is healed, but the other actions go on.
    /// </summary>
    /// <param name="isStunned">Whether the player is stunned; otherwise it has not enough mana.</param>
    [TestCase(true)]
    [TestCase(false)]
    public async ValueTask NoHealWithoutManaOrWhileStunnedAsync(bool isStunned)
    {
        var (player, combat, handler) = await this.CreateHealerAsync().ConfigureAwait(false);
        if (isStunned)
        {
            player.Attributes!.AddElement(new AttributeSystem.SimpleElement(1, AttributeSystem.AggregateType.AddRaw), Stats.IsStunned);
        }
        else
        {
            player.Attributes![Stats.CurrentMana] = 19;
        }

        Assert.That(await handler.PerformHealthRecoveryAsync().ConfigureAwait(false), Is.True);
        Assert.That(player.Attributes[Stats.CurrentHealth], Is.EqualTo(1));
        Assert.That(combat.IsSwingInProgress, Is.False);
    }

    /// <summary>
    /// MU Volta: party members are healed one after another, each with an own cast.
    /// </summary>
    [Test]
    public async ValueTask PartyMembersAreHealedOneByOneAsync()
    {
        var (player, combat, handler) = await this.CreateHealerAsync(healParty: true).ConfigureAwait(false);
        player.Attributes![Stats.CurrentHealth] = player.Attributes[Stats.MaximumHealth];
        var map = CreateMap(1);
        var party = this._gameContext.PartyManager.CreateParty();
        var members = new List<Player>();
        player.SetCurrentMapSilently(map);
        player.IsAlive = true;
        await party.AddAsync(player).ConfigureAwait(false);
        for (var i = 0; i < 2; i++)
        {
            var member = await PlayerTestHelper.CreatePlayerAsync(this._gameContext).ConfigureAwait(false);
            member.SetCurrentMapSilently(map);
            member.Position = player.Position;
            member.IsAlive = true;
            member.Attributes![Stats.CurrentHealth] = 1;
            await party.AddAsync(member).ConfigureAwait(false);
            members.Add(member);
        }

        await handler.PerformHealthRecoveryAsync().ConfigureAwait(false);
        Assert.That(members.Count(m => m.Attributes![Stats.CurrentHealth] > 1), Is.EqualTo(1));

        while (combat.IsSwingInProgress)
        {
            combat.AdvanceTick();
        }

        // Even when the first one needs a heal again, it's the turn of the other one.
        members.ForEach(m => m.Attributes![Stats.CurrentHealth] = Math.Min(2, m.Attributes[Stats.CurrentHealth]));
        await handler.PerformHealthRecoveryAsync().ConfigureAwait(false);
        Assert.That(members.Select(m => m.Attributes![Stats.CurrentHealth]).Order().First(), Is.EqualTo(2));
        Assert.That(player.Attributes[Stats.CurrentMana], Is.EqualTo(60));
    }

    /// <summary>
    /// Bots keep healing without costs and without waiting.
    /// </summary>
    [Test]
    public async ValueTask BotsHealAsBeforeAsync()
    {
        var (player, combat, handler) = await this.CreateHealerAsync().ConfigureAwait(false);
        player.Account!.IsBot = true;

        await handler.PerformHealthRecoveryAsync().ConfigureAwait(false);

        Assert.That(player.Attributes![Stats.CurrentHealth], Is.GreaterThan(1));
        Assert.That(player.Attributes[Stats.CurrentMana], Is.EqualTo(100));
        Assert.That(combat.IsSwingInProgress, Is.False);
    }

    private static GameMap CreateMap(short number)
    {
        return new GameMap(new Persistence.BasicModel.GameMapDefinition { Number = number }, TimeSpan.FromMinutes(1), 8);
    }

    private static async ValueTask AddRegenerationSkillAsync(OfflinePlayer player, short number, AttributeSystem.AttributeDefinition target, short range)
    {
        var powerUp = new Persistence.BasicModel.PowerUpDefinition
        {
            TargetAttribute = target,
            Boost = new Persistence.BasicModel.PowerUpDefinitionValue { ConstantValue = { Value = 100 } },
        };
        var magicEffect = new Persistence.BasicModel.MagicEffectDefinition { Number = number };
        magicEffect.PowerUpDefinitions.Add(powerUp);
        var skill = new Persistence.BasicModel.Skill
        {
            Number = number,
            SkillType = SkillType.Regeneration,
            Range = range,
            MagicEffectDef = magicEffect,
        };
        await player.SkillList!.AddLearnedSkillAsync(skill).ConfigureAwait(false);
    }

    /// <summary>
    /// Creates a player with 1 health and 100 mana, whose Heal costs 20 mana.
    /// </summary>
    private async ValueTask<(OfflinePlayer Player, CombatHandler Combat, HealingHandler Handler)> CreateHealerAsync(bool healParty = false)
    {
        var player = await this.CreateOfflinePlayerAsync().ConfigureAwait(false);
        await AddRegenerationSkillAsync(player, 26, Stats.CurrentHealth, range: 6).ConfigureAwait(false);
        player.SkillList!.GetSkill(26)!.Skill!.ConsumeRequirements.Add(
            new Persistence.BasicModel.AttributeRequirement { Attribute = Stats.CurrentMana, MinimumValue = 20 });
        player.Attributes![Stats.CurrentHealth] = 1;
        player.Attributes[Stats.CurrentMana] = 100;
        var config = new MuHelperSettings { AutoHeal = true, HealThresholdPercent = 80, AutoHealParty = healParty, HealPartyThresholdPercent = 80 };
        var combat = new CombatHandler(player, config, new MovementHandler(player, config));
        return (player, combat, new HealingHandler(player, config, combat));
    }

    private async ValueTask<OfflinePlayer> CreateOfflinePlayerAsync()
    {
        return await PlayerTestHelper.CreateOfflineLevelingPlayerAsync(this._gameContext).ConfigureAwait(false);
    }

    private MUnique.OpenMU.DataModel.Entities.Item CreateHealthPotion()
    {
        var definition = new Mock<MUnique.OpenMU.DataModel.Configuration.Items.ItemDefinition>();
        definition.SetupAllProperties();
        definition.Setup(d => d.BasePowerUpAttributes).Returns(new List<ItemBasePowerUpDefinition>());
        definition.Setup(d => d.PossibleItemOptions).Returns(new List<ItemOptionDefinition>());
        definition.Object.Number = ItemConstants.SmallHealingPotion.Number!.Value;
        definition.Object.Group = ItemConstants.SmallHealingPotion.Group;

        var item = new Mock<MUnique.OpenMU.DataModel.Entities.Item>();
        item.SetupAllProperties();
        item.Setup(i => i.Definition).Returns(definition.Object);
        item.Setup(i => i.ItemOptions).Returns(new List<ItemOptionLink>());
        item.Setup(i => i.ItemSetGroups).Returns(new List<ItemOfItemSet>());
        item.Object.Durability = 1;

        return item.Object;
    }

}
