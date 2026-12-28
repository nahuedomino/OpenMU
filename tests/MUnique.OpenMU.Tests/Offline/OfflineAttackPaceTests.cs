// <copyright file="OfflineAttackPaceTests.cs" company="MUnique">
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
using MonsterAttribute = MUnique.OpenMU.Persistence.BasicModel.MonsterAttribute;
using MonsterDefinition = MUnique.OpenMU.Persistence.BasicModel.MonsterDefinition;

/// <summary>
/// MU Volta: tests that an offline session attacks as often as the MU Helper of the connected client,
/// see <see cref="ClientSwingTime"/>.
/// </summary>
[TestFixture]
public class OfflineAttackPaceTests
{
    private const short TwistingSlash = 41;
    private const int ManaCost = 10;
    private const int InitialMana = 100000;

    private readonly Point _origin = new(100, 100);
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
    /// The interval of each skill is the duration of its animation in the client, rounded up to the 250 ms of the client's helper.
    /// </summary>
    /// <param name="skillNumber">The number of the skill.</param>
    /// <param name="damageType">The damage type of the skill.</param>
    /// <param name="speed">The attack and magic speed.</param>
    /// <param name="expectedMilliseconds">The expected interval.</param>
    [TestCase(TwistingSlash, DamageType.Physical, 40, 1500)]
    [TestCase(TwistingSlash, DamageType.Physical, 60, 1250)]
    [TestCase(TwistingSlash, DamageType.Physical, 80, 1000)]
    [TestCase(TwistingSlash, DamageType.Physical, 150, 750)]
    [TestCase(TwistingSlash, DamageType.Physical, 200, 500)]
    [TestCase(24, DamageType.Physical, 40, 750)] // Triple Shot
    [TestCase(24, DamageType.Physical, 80, 500)]
    [TestCase(5, DamageType.Wizardry, 28, 750)] // Flame
    [TestCase(5, DamageType.Wizardry, 100, 500)]
    [TestCase(9, DamageType.Wizardry, 40, 750)] // Evil Spirit
    [TestCase(10, DamageType.Wizardry, 40, 1250)] // Hellfire
    [TestCase(215, DamageType.Wizardry, 40, 750)] // Chain Lightning
    [TestCase(225, DamageType.Curse, 0, 2000)] // Pollution
    [TestCase(225, DamageType.Curse, 200, 2000)]
    [TestCase(42, DamageType.Physical, 0, 1250)] // Rageful Blow
    [TestCase(42, DamageType.Physical, 200, 1250)]
    [TestCase(260, DamageType.Physical, 60, 1000)] // Killing Blow
    [TestCase(61, DamageType.Physical, 40, 750)] // Fire Burst
    public async ValueTask IntervalPerSkillAndSpeedAsync(short skillNumber, DamageType damageType, int speed, int expectedMilliseconds)
    {
        var player = await this.CreatePlayerAsync(speed).ConfigureAwait(false);
        var skill = new TestSkill { Number = skillNumber, DamageType = damageType };

        Assert.That(ClientSwingTime.GetTicks(player, skill) * ClientSwingTime.TickMilliseconds, Is.EqualTo(expectedMilliseconds));
    }

    /// <summary>
    /// Elves and Summoners cast with a faster growing animation than the male classes.
    /// </summary>
    [Test]
    public async ValueTask SummonerCastsFasterThanWizardAsync()
    {
        var player = await this.CreatePlayerAsync(60).ConfigureAwait(false);
        var skill = new TestSkill { Number = 2, DamageType = DamageType.Wizardry };
        Assert.That(ClientSwingTime.GetTicks(player, skill), Is.EqualTo(3));

        player.SelectedCharacter!.CharacterClass!.Number = 20;
        Assert.That(ClientSwingTime.GetTicks(player, skill), Is.EqualTo(2));
    }

    /// <summary>
    /// A master skill is played with the animation of the skill which it replaces.
    /// </summary>
    [Test]
    public async ValueTask MasterSkillTakesAsLongAsItsBaseSkillAsync()
    {
        var player = await this.CreatePlayerAsync(60).ConfigureAwait(false);
        var skill = new TestSkill
        {
            Number = 330,
            MasterDefinition = new MasterSkillDefinition { ReplacedSkill = new TestSkill { Number = TwistingSlash } },
        };

        Assert.That(ClientSwingTime.GetTicks(player, skill), Is.EqualTo(5));
    }

    /// <summary>
    /// A cast starts the wait, and the next one follows exactly when it is over.
    /// </summary>
    [Test]
    public async ValueTask NextAttackWaitsForTheSwingAsync()
    {
        var (player, handler) = await this.CreateCombatSetupAsync(speed: 60).ConfigureAwait(false);

        await handler.PerformAttackAsync().ConfigureAwait(false);
        Assert.That(CastsOf(player), Is.EqualTo(1));

        for (var tick = 1; tick <= 4; tick++)
        {
            handler.AdvanceSwing();
            await handler.PerformAttackAsync().ConfigureAwait(false);
            await handler.PerformAttackBetweenTicksAsync().ConfigureAwait(false);
            Assert.That(CastsOf(player), Is.EqualTo(1), $"tick {tick}");
        }

        handler.AdvanceSwing();
        await handler.PerformAttackBetweenTicksAsync().ConfigureAwait(false);
        Assert.That(CastsOf(player), Is.EqualTo(2));
    }

    /// <summary>
    /// Between the regular ticks a player only attacks, but never walks towards a target.
    /// </summary>
    [Test]
    public async ValueTask DoesNotWalkBetweenTicksAsync()
    {
        var (player, handler) = await this.CreateCombatSetupAsync(speed: 60, monsterDistance: 5).ConfigureAwait(false);

        await handler.PerformAttackBetweenTicksAsync().ConfigureAwait(false);
        Assert.That(player.IsWalking, Is.False);
        Assert.That(CastsOf(player), Is.Zero);

        await handler.PerformAttackAsync().ConfigureAwait(false);
        Assert.That(player.IsWalking, Is.True);
    }

    /// <summary>
    /// Without the mana for a cast nothing is waited for, so the attack follows as soon as a potion was drunk.
    /// </summary>
    [Test]
    public async ValueTask NoSwingWithoutManaAsync()
    {
        var (player, handler) = await this.CreateCombatSetupAsync(speed: 60).ConfigureAwait(false);
        player.Attributes![Stats.CurrentMana] = ManaCost - 1;

        await handler.PerformAttackAsync().ConfigureAwait(false);

        Assert.That(handler.IsSwingInProgress, Is.False);
    }

    /// <summary>
    /// Server-side bots share the combat handler, but keep attacking at every regular tick.
    /// </summary>
    [Test]
    public async ValueTask BotsKeepTheirPaceAsync()
    {
        var (player, handler) = await this.CreateCombatSetupAsync(speed: 60).ConfigureAwait(false);
        player.Account!.IsBot = true;

        // The first call only picks the target, a bot reacts with a delay of up to 900 ms.
        await handler.PerformAttackAsync().ConfigureAwait(false);
        await Task.Delay(1000).ConfigureAwait(false);
        await handler.PerformAttackAsync().ConfigureAwait(false);
        await handler.PerformAttackAsync().ConfigureAwait(false);

        Assert.That(CastsOf(player), Is.EqualTo(2));
        Assert.That(handler.IsSwingInProgress, Is.False);
    }

    /// <summary>
    /// The running helper casts Twisting Slash every 1250 ms at speed 60 instead of every 500 ms. An interval which is
    /// not a multiple of the regular 500 ms tick is kept as well.
    /// </summary>
    [Test]
    public async ValueTask RunningHelperAttacksWithTheSpeedOfTheClientAsync()
    {
        var (player, _) = await this.CreateCombatSetupAsync(speed: 60).ConfigureAwait(false);
        await player.PlayerState.TryAdvanceToAsync(PlayerState.EnteredWorld).ConfigureAwait(false);

        var castTimes = await RunHelperAsync(player, () => CastsOf(player), TimeSpan.FromSeconds(9)).ConfigureAwait(false);

        Assert.That(castTimes, Has.Count.GreaterThanOrEqualTo(5));
        var averageInterval = (castTimes[^1] - castTimes[0]).TotalMilliseconds / (castTimes.Count - 1);
        Assert.That(averageInterval, Is.EqualTo(1250).Within(130));
    }

    /// <summary>
    /// Healing and mana potions keep the rhythm of 500 ms, also while the player waits for a slow attack.
    /// </summary>
    [Test]
    public async ValueTask PotionsKeepTheirRhythmAsync()
    {
        const int potions = 200;
        var (player, _) = await this.CreateCombatSetupAsync(speed: 0).ConfigureAwait(false);
        await player.PlayerState.TryAdvanceToAsync(PlayerState.EnteredWorld).ConfigureAwait(false);
        player.MuHelperSettings = new MuHelperSettings
        {
            HuntingRange = 10,
            BasicSkillId = TwistingSlash,
            UseHealPotion = true,
            PotionThresholdPercent = 90,
        };
        var potion = CreateHealthPotion(potions);
        await player.Inventory!.AddItemAsync(20, potion).ConfigureAwait(false);

        var drinkTimes = await RunHelperAsync(
            player,
            () =>
            {
                player.Attributes![Stats.CurrentHealth] = 1;

                // The potions have their own cooldown of 500 ms, which would skip a tick that comes a moment early.
                player.HealthPotionCooldownUntil = DateTime.MinValue;
                return potions - (int)potion.Durability;
            },
            TimeSpan.FromSeconds(6)).ConfigureAwait(false);

        Assert.That(drinkTimes, Has.Count.GreaterThanOrEqualTo(6));
        var averageInterval = (drinkTimes[^1] - drinkTimes[0]).TotalMilliseconds / (drinkTimes.Count - 1);
        Assert.That(averageInterval, Is.EqualTo(500).Within(80));
    }

    private static int CastsOf(OfflinePlayer player)
        => (int)Math.Round((InitialMana - player.Attributes![Stats.CurrentMana]) / ManaCost);

    private static async Task<List<DateTime>> RunHelperAsync(OfflinePlayer player, Func<int> getCount, TimeSpan duration)
    {
        var times = new List<DateTime>();
        var helper = new OfflinePlayerMuHelper(player);
        try
        {
            helper.Start();
            var end = DateTime.UtcNow + duration;
            while (DateTime.UtcNow < end)
            {
                while (getCount() > times.Count)
                {
                    times.Add(DateTime.UtcNow);
                }

                await Task.Delay(10).ConfigureAwait(false);
            }
        }
        finally
        {
            await helper.DisposeAsync().ConfigureAwait(false);
        }

        return times;
    }

    private static Item CreateHealthPotion(int durability)
    {
        var definition = new Mock<ItemDefinition>();
        definition.SetupAllProperties();
        definition.Setup(d => d.BasePowerUpAttributes).Returns(new List<ItemBasePowerUpDefinition>());
        definition.Setup(d => d.PossibleItemOptions).Returns(new List<ItemOptionDefinition>());
        definition.Object.Group = 14;
        definition.Object.Number = 3;
        definition.Object.Width = 1;
        definition.Object.Height = 1;
        definition.Object.Durability = (byte)durability;
        var item = new Mock<Item>();
        item.SetupAllProperties();
        item.Setup(i => i.Definition).Returns(definition.Object);
        item.Setup(i => i.ItemOptions).Returns(new List<ItemOptionLink>());
        item.Setup(i => i.ItemSetGroups).Returns(new List<ItemOfItemSet>());
        item.Object.Durability = durability;
        return item.Object;
    }

    private async ValueTask<OfflinePlayer> CreatePlayerAsync(int speed)
    {
        var player = await PlayerTestHelper.CreateOfflineLevelingPlayerAsync(this._gameContext).ConfigureAwait(false);
        player.Attributes!.AddElement(new SimpleElement(speed - player.Attributes[Stats.AttackSpeed], AggregateType.AddRaw), Stats.AttackSpeed);
        player.Attributes.AddElement(new SimpleElement(speed - player.Attributes[Stats.MagicSpeed], AggregateType.AddRaw), Stats.MagicSpeed);
        Assert.That(player.Attributes[Stats.AttackSpeed], Is.EqualTo(speed));
        Assert.That(player.Attributes[Stats.MagicSpeed], Is.EqualTo(speed));
        return player;
    }

    private async ValueTask<(OfflinePlayer Player, CombatHandler Handler)> CreateCombatSetupAsync(int speed, byte monsterDistance = 1)
    {
        var player = await this.CreatePlayerAsync(speed).ConfigureAwait(false);
        player.Position = this._origin;
        player.HuntingOrigin = this._origin;
        player.Attributes![Stats.CurrentMana] = InitialMana;

        await this.AddMonsterAsync(player, new Point((byte)(this._origin.X + monsterDistance), this._origin.Y)).ConfigureAwait(false);

        var skill = new TestSkill { Number = TwistingSlash, SkillType = SkillType.AreaSkillAutomaticHits, DamageType = DamageType.Physical, Range = 2 };
        skill.ConsumeRequirements.Add(new AttributeRequirement { Attribute = Stats.CurrentMana, MinimumValue = ManaCost });
        await player.SkillList!.AddLearnedSkillAsync(skill).ConfigureAwait(false);

        var config = new MuHelperSettings { HuntingRange = 10, BasicSkillId = TwistingSlash };
        player.MuHelperSettings = config;
        return (player, new CombatHandler(player, config, new MovementHandler(player, config)));
    }

    private async ValueTask AddMonsterAsync(OfflinePlayer player, Point position)
    {
        var definition = new MonsterDefinition { ObjectKind = NpcObjectKind.Monster };
        definition.Attributes.Add(new MonsterAttribute { AttributeDefinition = Stats.Level, Value = 6 });
        definition.Attributes.Add(new MonsterAttribute { AttributeDefinition = Stats.MaximumHealth, Value = 1_000_000 });
        definition.Attributes.Add(new MonsterAttribute { AttributeDefinition = Stats.DefenseBase, Value = 5 });
        var map = player.CurrentMap!;
        var area = new MonsterSpawnArea { MonsterDefinition = definition, GameMap = map.Definition, X1 = position.X, X2 = position.X, Y1 = position.Y, Y2 = position.Y, Quantity = 1 };
        var monster = new Monster(area, definition, map, NullDropGenerator.Instance, new Mock<INpcIntelligence>().Object, this._gameContext.PlugInManager, this._gameContext.PathFinderPool);
        monster.Initialize();
        await map.AddAsync(monster).ConfigureAwait(false);
    }

    private class TestSkill : Skill
    {
        public TestSkill()
        {
            this.Requirements = new List<AttributeRequirement>();
            this.ConsumeRequirements = new List<AttributeRequirement>();
            this.AttributeRelationships = new List<AttributeRelationship>();
            this.Range = 1;
        }
    }
}
