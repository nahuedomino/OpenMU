// <copyright file="CombatHandlerTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests.Offline;

using Moq;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.Offline;
using MUnique.OpenMU.GameServer.RemoteView.MuHelper;
using MUnique.OpenMU.Pathfinding;
using MonsterDefinition = MUnique.OpenMU.Persistence.BasicModel.MonsterDefinition;
using MonsterAttribute = MUnique.OpenMU.Persistence.BasicModel.MonsterAttribute;

/// <summary>
/// Tests for <see cref="CombatHandler"/>.
/// </summary>
[TestFixture]
public class CombatHandlerTests
{
    private IGameContext _gameContext = null!;
    private readonly Point _origin = new(100, 100);

    /// <summary>
    /// Sets up a fresh game context before each test.
    /// </summary>
    [SetUp]
    public void SetUp()
    {
        this._gameContext = GameContextTestHelper.CreateGameContext();
    }

    /// <summary>
    /// Tests that <see cref="CombatHandler.PerformAttackAsync"/> moves closer to the target if out of range.
    /// </summary>
    [Test]
    public async ValueTask PerformAttackAsync_MovesCloserToTargetAsync()
    {
        // Arrange
        var player = await this.CreateOfflinePlayerAsync().ConfigureAwait(false);
        player.Position = this._origin;

        var monster = await this.CreateMonsterAsync(new Point(105, 105)).ConfigureAwait(false);
        await player.CurrentMap!.AddAsync(monster).ConfigureAwait(false);

        var config = new MuHelperSettings { HuntingRange = 10 };
        player.HuntingOrigin = this._origin;
        var movementHandler = new MovementHandler(player, config);

        var handler = new CombatHandler(player, config, movementHandler);

        // Act
        // The first call only acquires the target and turns towards it: a fresh target gets a small
        // randomized human-like reaction delay (up to 900 ms) before the bot engages, so we call
        // again after the delay has certainly elapsed.
        await handler.PerformAttackAsync().ConfigureAwait(false);
        await Task.Delay(1000).ConfigureAwait(false);
        await handler.PerformAttackAsync().ConfigureAwait(false);

        // Assert
        // Should have initiated a walk closer to the monster
        Assert.That(player.IsWalking, Is.True);
    }

    /// <summary>
    /// Tests that <see cref="CombatHandler.PerformAttackAsync"/> does not pick a monster summoned by a
    /// player as its target: it belongs to its owner, and hitting it grants the owner self-defense
    /// against the attacker.
    /// </summary>
    [Test]
    public async ValueTask PerformAttackAsync_IgnoresSummonedMonsterAsync()
    {
        // Arrange
        var player = await this.CreateOfflinePlayerAsync().ConfigureAwait(false);
        player.Position = this._origin;

        var owner = await PlayerTestHelper.CreatePlayerAsync(this._gameContext).ConfigureAwait(false);
        var summon = await this.CreateMonsterAsync(new Point(105, 105), new SummonedMonsterIntelligence(owner)).ConfigureAwait(false);
        await player.CurrentMap!.AddAsync(summon).ConfigureAwait(false);

        var config = new MuHelperSettings { HuntingRange = 10 };
        player.HuntingOrigin = this._origin;
        var movementHandler = new MovementHandler(player, config);

        var handler = new CombatHandler(player, config, movementHandler);

        // Act
        // Same timing as in PerformAttackAsync_MovesCloserToTargetAsync, which walks towards a regular
        // monster at the same spot.
        await handler.PerformAttackAsync().ConfigureAwait(false);
        await Task.Delay(1000).ConfigureAwait(false);
        await handler.PerformAttackAsync().ConfigureAwait(false);

        // Assert
        Assert.That(summon.SummonedBy, Is.SameAs(owner));
        Assert.That(player.IsWalking, Is.False);
        Assert.That(summon.Attributes[Stats.CurrentHealth], Is.EqualTo(100));
    }

    /// <summary>
    /// Tests that <see cref="CombatHandler.PerformDrainLifeRecoveryAsync"/> uses Drain Life when HP is low.
    /// </summary>
    [Test]
    public async ValueTask PerformDrainLifeRecoveryAsync_UsesDrainLifeWhenLowHpAsync()
    {
        // Arrange
        var player = await this.CreateOfflinePlayerAsync().ConfigureAwait(false);
        player.Position = this._origin;
        player.Attributes![Stats.CurrentHealth] = 10; // Low HP
        player.Attributes[Stats.MaximumHealth] = 100;

        // Place monster slightly away from player so GetDirectionTo doesn't return Undefined
        var monsterPosition = new Point((byte)(this._origin.X + 1), this._origin.Y);
        var monster = await this.CreateMonsterAsync(monsterPosition).ConfigureAwait(false);
        await player.CurrentMap!.AddAsync(monster).ConfigureAwait(false);

        var config = new MuHelperSettings
        {
            UseDrainLife = true,
            HealThresholdPercent = 50,
            HuntingRange = 10
        };

        // Add Drain Life skill to player
        var drainSkill = new TestSkill
        {
            Number = 214,
        };
        await player.SkillList!.AddLearnedSkillAsync(drainSkill).ConfigureAwait(false);

        player.HuntingOrigin = this._origin;
        var movementHandler = new MovementHandler(player, config);

        var handler = new CombatHandler(player, config, movementHandler);

        // Act
        await handler.PerformDrainLifeRecoveryAsync().ConfigureAwait(false);

        // Assert
        // We verify that rotation was updated, which happens during ExecuteAttackAsync
        Assert.That(player.Rotation, Is.Not.EqualTo(default(Direction)));
    }

    /// <summary>
    /// Tests that an area skill cast while leveling offline costs its mana, like it does online.
    /// It used to hit the monsters for free, so offline leveling never spent mana (or mana potions).
    /// </summary>
    [Test]
    public async ValueTask AreaSkill_ConsumesManaOncePerCastAsync()
    {
        var (player, handler) = await this.CreateDrainLifeSetupAsync(SkillType.AreaSkillAutomaticHits, manaCost: 10).ConfigureAwait(false);
        player.Attributes![Stats.CurrentMana] = 50;

        await handler.PerformDrainLifeRecoveryAsync().ConfigureAwait(false);

        Assert.That(player.Attributes[Stats.CurrentMana], Is.EqualTo(40));
    }

    /// <summary>
    /// Tests that an area skill is not cast offline without enough mana.
    /// </summary>
    [Test]
    public async ValueTask AreaSkill_NotCastWithoutManaAsync()
    {
        var (player, handler) = await this.CreateDrainLifeSetupAsync(SkillType.AreaSkillAutomaticHits, manaCost: 10).ConfigureAwait(false);
        player.Attributes![Stats.CurrentMana] = 5;

        await handler.PerformDrainLifeRecoveryAsync().ConfigureAwait(false);

        Assert.That(player.Attributes[Stats.CurrentMana], Is.EqualTo(5));
    }

    /// <summary>
    /// Tests that a bow without arrows doesn't shoot while leveling offline: online the attack is
    /// refused without ammunition, offline it used to keep shooting forever.
    /// </summary>
    [Test]
    public async ValueTask Attack_WithoutAmmunition_DoesNothingAsync()
    {
        var (player, handler) = await this.CreateDrainLifeSetupAsync(SkillType.AreaSkillAutomaticHits, manaCost: 10).ConfigureAwait(false);
        player.Attributes![Stats.CurrentMana] = 50;
        player.Attributes.AddElement(new SimpleElement(1, AggregateType.AddRaw), Stats.AmmunitionConsumptionRate);

        await handler.PerformDrainLifeRecoveryAsync().ConfigureAwait(false);

        // The skill was never cast: its mana is still there.
        Assert.That(player.Attributes[Stats.CurrentMana], Is.EqualTo(50));
    }

    /// <summary>
    /// Tests that <see cref="CombatHandler.IsSafeTarget"/> lets a fresh level-1 character engage a
    /// monster a few levels above it: without the level headroom every monster is above the fresh
    /// bot's effective level, so it could never acquire a target and just wandered.
    /// </summary>
    [Test]
    public async ValueTask IsSafeTarget_LevelOnePlayer_MayEngageLevelSixMonster()
    {
        var player = await this.CreateOfflinePlayerAsync().ConfigureAwait(false);
        player.Attributes![Stats.Level] = 1;
        await player.SkillList!.AddLearnedSkillAsync(new TestSkill { AttackDamage = 20 }).ConfigureAwait(false);

        var monster = await this.CreateMonsterAsync(default, 6, 2, 2, 5, 300, 28).ConfigureAwait(false);

        Assert.That(CombatHandler.IsSafeTarget(player, monster.Definition), Is.True);
    }

    /// <summary>
    /// Tests that the level headroom of <see cref="CombatHandler.IsSafeTarget"/> does not open the
    /// floodgates: a level-1 character still rejects a monster far above its tier.
    /// </summary>
    [Test]
    public async ValueTask IsSafeTarget_LevelOnePlayer_RejectsLevelThirtyMonster()
    {
        var player = await this.CreateOfflinePlayerAsync().ConfigureAwait(false);
        player.Attributes![Stats.Level] = 1;

        var monster = await this.CreateMonsterAsync(default, 30, 2, 2, 5, 300, 28).ConfigureAwait(false);

        Assert.That(CombatHandler.IsSafeTarget(player, monster.Definition), Is.False);
    }

    /// <summary>
    /// Tests that a combo which can't be paid as a whole isn't started with the basic attack fallback: the player
    /// hits plainly, and the combo starts when there is enough mana for all three skills.
    /// </summary>
    [Test]
    public async ValueTask Combo_WithFallback_HitsPlainlyUntilAllSkillsCanBePaidAsync()
    {
        var (player, handler) = await this.CreateComboSetupAsync(fallback: true).ConfigureAwait(false);
        player.Attributes![Stats.CurrentMana] = 29;

        await handler.PerformAttackAsync().ConfigureAwait(false);

        Assert.That(player.Attributes[Stats.CurrentMana], Is.EqualTo(29));
        Assert.That(handler.IsSwingInProgress, Is.True);

        (player, handler) = await this.CreateComboSetupAsync(fallback: true).ConfigureAwait(false);
        player.Attributes![Stats.CurrentMana] = 30;

        await handler.PerformAttackAsync().ConfigureAwait(false);

        Assert.That(player.Attributes[Stats.CurrentMana], Is.EqualTo(20));
    }

    /// <summary>
    /// Tests that a combo which costs more than the maximum mana starts with full mana.
    /// </summary>
    [Test]
    public async ValueTask Combo_WithFallback_StartsWithFullManaAsync()
    {
        var (player, handler) = await this.CreateComboSetupAsync(fallback: true, extraMaximumMana: 0).ConfigureAwait(false);
        var maximumMana = player.Attributes![Stats.MaximumMana];
        Assert.That(maximumMana, Is.GreaterThanOrEqualTo(10).And.LessThan(30));
        player.Attributes[Stats.CurrentMana] = maximumMana;

        await handler.PerformAttackAsync().ConfigureAwait(false);

        Assert.That(player.Attributes[Stats.CurrentMana], Is.EqualTo(maximumMana - 10));
    }

    /// <summary>
    /// Tests that without the basic attack fallback a combo casts what it can, as before.
    /// </summary>
    [Test]
    public async ValueTask Combo_WithoutFallback_CastsWhatItCanAsync()
    {
        var (player, handler) = await this.CreateComboSetupAsync(fallback: false).ConfigureAwait(false);
        player.Attributes![Stats.CurrentMana] = 29;

        await handler.PerformAttackAsync().ConfigureAwait(false);

        Assert.That(player.Attributes[Stats.CurrentMana], Is.EqualTo(19));
        Assert.That(handler.IsSwingInProgress, Is.False);
    }

    private async ValueTask<(OfflinePlayer Player, CombatHandler Handler)> CreateComboSetupAsync(bool fallback, int extraMaximumMana = 100)
    {
        var player = await this.CreateOfflinePlayerAsync().ConfigureAwait(false);
        player.Position = this._origin;
        player.HuntingOrigin = this._origin;
        player.Attributes!.AddElement(new ConstantElement(extraMaximumMana), Stats.MaximumMana);

        var monster = await this.CreateMonsterAsync(new Point((byte)(this._origin.X + 1), this._origin.Y)).ConfigureAwait(false);
        await player.CurrentMap!.AddAsync(monster).ConfigureAwait(false);

        for (short number = 41; number <= 43; number++)
        {
            var skill = new TestSkill { Number = number, SkillType = SkillType.AreaSkillAutomaticHits };
            skill.ConsumeRequirements.Add(new AttributeRequirement { Attribute = Stats.CurrentMana, MinimumValue = 10 });
            await player.SkillList!.AddLearnedSkillAsync(skill).ConfigureAwait(false);
        }

        var config = new MuHelperSettings
        {
            HuntingRange = 10,
            UseCombo = true,
            FallbackBasicAttack = fallback,
            BasicSkillId = 41,
            ActivationSkill1Id = 42,
            ActivationSkill2Id = 43,
        };
        return (player, new CombatHandler(player, config, new MovementHandler(player, config)));
    }

    private async ValueTask<(OfflinePlayer Player, CombatHandler Handler)> CreateDrainLifeSetupAsync(SkillType skillType, int manaCost)
    {
        var player = await this.CreateOfflinePlayerAsync().ConfigureAwait(false);
        player.Position = this._origin;
        player.Attributes![Stats.CurrentHealth] = 10;
        player.Attributes[Stats.MaximumHealth] = 100;
        player.Attributes[Stats.MaximumMana] = 100;

        var monster = await this.CreateMonsterAsync(new Point((byte)(this._origin.X + 1), this._origin.Y)).ConfigureAwait(false);
        await player.CurrentMap!.AddAsync(monster).ConfigureAwait(false);

        var config = new MuHelperSettings { UseDrainLife = true, HealThresholdPercent = 50, HuntingRange = 10 };
        var drainSkill = new TestSkill { Number = 214, SkillType = skillType };
        if (manaCost > 0)
        {
            drainSkill.ConsumeRequirements.Add(new AttributeRequirement { Attribute = Stats.CurrentMana, MinimumValue = manaCost });
        }

        await player.SkillList!.AddLearnedSkillAsync(drainSkill).ConfigureAwait(false);
        player.HuntingOrigin = this._origin;
        return (player, new CombatHandler(player, config, new MovementHandler(player, config)));
    }

    private async ValueTask<OfflinePlayer> CreateOfflinePlayerAsync()
    {
        return await PlayerTestHelper.CreateOfflineLevelingPlayerAsync(this._gameContext).ConfigureAwait(false);
    }

    private async ValueTask<Monster> CreateMonsterAsync(Point position, INpcIntelligence? intelligence = null)
    {
        return await this.CreateMonsterAsync(position, 6, minDamage: 2, maxDamage: 2, defense: 5, health: 300, attackRate: 28, intelligence).ConfigureAwait(false);
    }

    private async ValueTask<Monster> CreateMonsterAsync(Point position, int level, float minDamage, float maxDamage, float defense, float health, float attackRate, INpcIntelligence? intelligence = null)
    {
        var monsterDefinition = new MonsterDefinition
        {
            ObjectKind = NpcObjectKind.Monster,
        };
        monsterDefinition.Attributes.Add(new MonsterAttribute { AttributeDefinition = Stats.Level, Value = level });
        monsterDefinition.Attributes.Add(new MonsterAttribute { AttributeDefinition = Stats.MinimumPhysBaseDmg, Value = minDamage });
        monsterDefinition.Attributes.Add(new MonsterAttribute { AttributeDefinition = Stats.MaximumPhysBaseDmg, Value = maxDamage });
        monsterDefinition.Attributes.Add(new MonsterAttribute { AttributeDefinition = Stats.DefenseBase, Value = defense });
        monsterDefinition.Attributes.Add(new MonsterAttribute { AttributeDefinition = Stats.MaximumHealth, Value = health });
        monsterDefinition.Attributes.Add(new MonsterAttribute { AttributeDefinition = Stats.AttackRatePvm, Value = attackRate });

        var map = await this._gameContext.GetMapAsync(0).ConfigureAwait(false)!;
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

        var monster = new Monster(
            spawnArea,
            monsterDefinition,
            map,
            NullDropGenerator.Instance,
            intelligence ?? new Mock<INpcIntelligence>().Object,
            this._gameContext.PlugInManager,
            this._gameContext.PathFinderPool);

        monster.Initialize();
        monster.Attributes[Stats.CurrentHealth] = 100;

        return monster;
    }

    private class TestSkill : Skill
    {
        public TestSkill()
        {
            this.Requirements = new List<AttributeRequirement>();
            this.ConsumeRequirements = new List<AttributeRequirement>();
            this.AttributeRelationships = new List<AttributeRelationship>();
            this.Range = 1;
            this.SkillType = SkillType.DirectHit;
            this.DamageType = DamageType.Curse;
        }
    }
}
