// <copyright file="OfflineAreaHitsTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests.Offline;

using System.Runtime.InteropServices;
using Moq;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.Offline;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.GameServer.RemoteView.MuHelper;
using MUnique.OpenMU.Pathfinding;
using BasicModel = MUnique.OpenMU.Persistence.BasicModel;

/// <summary>
/// MU Volta: tests that a cast of an offline session hits a target as often as a cast of a connected player,
/// see <see cref="OfflineAreaHits"/>.
/// </summary>
[TestFixture]
public class OfflineAreaHitsTests
{
    private const int ManaCost = 10;
    private const int InitialMana = 100000;

    private readonly Point _origin = new(100, 100);

    /// <summary>
    /// Flame hits a target again after half a second, and only once more.
    /// </summary>
    [Test]
    public async ValueTask FlameHitsTwiceAsync()
    {
        var (player, handler, counter) = await this.CreateSetupAsync(CreateSkill(5, maximumHits: 2, delayMilliseconds: 500), 1).ConfigureAwait(false);

        Assert.That(await CountHitsPerTickAsync(handler, counter, 6).ConfigureAwait(false), Is.EqualTo(new[] { 1, 0, 1, 0, 0, 0, 0 }));
        Assert.That(player.Attributes![Stats.CurrentMana], Is.EqualTo(InitialMana - ManaCost));
    }

    /// <summary>
    /// The second hit of Evil Spirit gets less likely with the distance; without any chance it never hits.
    /// </summary>
    /// <param name="multiplier">The hit chance multiplier per distance.</param>
    /// <param name="expectedHits">The expected hits.</param>
    [TestCase(1f, 2)]
    [TestCase(0f, 1)]
    public async ValueTask SecondHitFollowsTheHitChanceAsync(float multiplier, int expectedHits)
    {
        var skill = CreateSkill(9, maximumHits: 2, delayMilliseconds: 0);
        skill.AreaSkillSettings!.HitChancePerDistanceMultiplier = multiplier;
        var (_, handler, counter) = await this.CreateSetupAsync(skill, 2).ConfigureAwait(false);

        Assert.That((await CountHitsPerTickAsync(handler, counter, 4).ConfigureAwait(false)).Sum(), Is.EqualTo(expectedHits));
    }

    /// <summary>
    /// All arrows of Triple Shot hit an adjacent target, but only the middle one a target further away.
    /// </summary>
    /// <param name="distance">The distance of the target.</param>
    /// <param name="expectedHits">The expected hits.</param>
    [TestCase((byte)1, 3)]
    [TestCase((byte)5, 1)]
    public async ValueTask TripleShotHitsWithEveryArrowInLaneAsync(byte distance, int expectedHits)
    {
        var skill = CreateSkill(24, maximumHits: 3, delayMilliseconds: 0);
        var settings = skill.AreaSkillSettings!;
        settings.UseFrustumFilter = true;
        settings.FrustumStartWidth = 1f;
        settings.FrustumEndWidth = 4.5f;
        settings.FrustumDistance = 7f;
        settings.ProjectileCount = 3;
        settings.MaximumNumberOfHitsPerAttack = 3;
        var (_, handler, counter) = await this.CreateSetupAsync(skill, distance).ConfigureAwait(false);

        Assert.That((await CountHitsPerTickAsync(handler, counter, 4).ConfigureAwait(false)).Sum(), Is.EqualTo(expectedHits));
    }

    /// <summary>
    /// The Lagul of Pollution hits once per second for five more seconds, for the costs of one cast.
    /// </summary>
    [Test]
    public async ValueTask PollutionHitsEverySecondAsync()
    {
        var (player, handler, counter) = await this.CreateSetupAsync(CreateSkill(225, maximumHits: 1, delayMilliseconds: 0), 1).ConfigureAwait(false);

        var hits = await CountHitsPerTickAsync(handler, counter, 24).ConfigureAwait(false);

        var ticksWithHit = hits.Select((count, tick) => (count, tick)).Where(entry => entry.count > 0).ToList();
        Assert.That(ticksWithHit.Select(entry => entry.tick), Is.EqualTo(new[] { 0, 4, 8, 12, 16, 20 }));
        Assert.That(ticksWithHit.Select(entry => entry.count), Is.All.EqualTo(1));
        Assert.That(player.Attributes![Stats.CurrentMana], Is.EqualTo(InitialMana - ManaCost));
    }

    /// <summary>
    /// A skill with one hit per target still hits once.
    /// </summary>
    [Test]
    public async ValueTask SingleHitSkillHitsOnceAsync()
    {
        var (_, handler, counter) = await this.CreateSetupAsync(CreateSkill(41, maximumHits: 1, delayMilliseconds: 0), 1).ConfigureAwait(false);

        Assert.That((await CountHitsPerTickAsync(handler, counter, 8).ConfigureAwait(false)).Sum(), Is.EqualTo(1));
    }

    /// <summary>
    /// Every strike of Dragon Roar hits the target.
    /// </summary>
    [Test]
    public async ValueTask EveryStrikeOfDragonRoarHitsAsync()
    {
        var skill = CreateSkill(264, maximumHits: 1, delayMilliseconds: 0);
        skill.NumberOfHitsPerAttack = 4;
        var (_, handler, counter) = await this.CreateSetupAsync(skill, 1).ConfigureAwait(false);

        Assert.That((await CountHitsPerTickAsync(handler, counter, 4).ConfigureAwait(false)).Sum(), Is.EqualTo(4));
    }

    /// <summary>
    /// Only monsters in the online area of the skill are hit, although all are in range of the target.
    /// The first one stands 2 tiles east of the player.
    /// </summary>
    /// <param name="number">The skill number.</param>
    /// <param name="offsetX">The x-offset of the second monster from the player.</param>
    /// <param name="offsetY">The y-offset of the second monster from the player.</param>
    /// <param name="expectedHits">The expected hits of both monsters.</param>
    [TestCase((short)5, 3, 0, 2)] // Flame: around the target
    [TestCase((short)5, 5, 0, 1)]
    [TestCase((short)8, 4, 0, 2)] // Twister: a line in front of the player
    [TestCase((short)8, 2, 4, 1)]
    [TestCase((short)10, -1, 0, 2)] // Hellfire: around the player
    [TestCase((short)10, 4, 0, 1)]
    [TestCase((short)38, 4, 0, 2)] // Decay: around the target
    [TestCase((short)38, -1, 0, 1)]
    [TestCase((short)41, -2, 0, 2)] // Twisting Slash: around the player
    [TestCase((short)41, 4, 0, 1)]
    public async ValueTask OnlyMonstersInOnlineAreaAreHitAsync(short number, int offsetX, int offsetY, int expectedHits)
    {
        var skill = CreateSkill(number, maximumHits: 1, delayMilliseconds: 0);
        var settings = skill.AreaSkillSettings!;
        switch (number)
        {
            case 5:
                settings.UseTargetAreaFilter = true;
                settings.TargetAreaDiameter = 3;
                break;
            case 8:
                settings.UseFrustumFilter = true;
                settings.FrustumStartWidth = 1.5f;
                settings.FrustumEndWidth = 1.5f;
                settings.FrustumDistance = 6;
                break;
            case 41:
                skill.AreaSkillSettings = null;
                skill.Range = 2;
                break;
            default:
                settings.EffectRange = 2;
                break;
        }

        var (player, handler, counter) = await this.CreateSetupAsync(skill, 2).ConfigureAwait(false);
        await this.AddMonsterAsync(player.GameContext, player, offsetX, offsetY).ConfigureAwait(false);

        // The nearest monster is targeted, which can be the second one. The number of hits is the same then.
        Assert.That((await CountHitsPerTickAsync(handler, counter, 4).ConfigureAwait(false)).Sum(), Is.EqualTo(expectedHits));
    }

    /// <summary>
    /// The hits of a cast are limited like online, e.g. 15 for Earthshake.
    /// </summary>
    [Test]
    public async ValueTask HitsPerCastAreLimitedAsync()
    {
        var skill = CreateSkill(62, maximumHits: 1, delayMilliseconds: 0);
        skill.AreaSkillSettings!.MaximumNumberOfHitsPerAttack = 2;
        var (player, handler, counter) = await this.CreateSetupAsync(skill, 1).ConfigureAwait(false);
        await this.AddMonsterAsync(player.GameContext, player, 2, 0).ConfigureAwait(false);
        await this.AddMonsterAsync(player.GameContext, player, 0, 2).ConfigureAwait(false);

        Assert.That((await CountHitsPerTickAsync(handler, counter, 4).ConfigureAwait(false)).Sum(), Is.EqualTo(2));
    }

    /// <summary>
    /// A skill with an explicit target gets its extra targets from its plugin: Dragon Roar hits the monsters
    /// around the target, but none which is further away.
    /// </summary>
    [Test]
    public async ValueTask DragonRoarHitsMonstersAroundTheTargetAsync()
    {
        var skill = CreateSkill(264, maximumHits: 1, delayMilliseconds: 0);
        skill.SkillType = SkillType.AreaSkillExplicitTarget;
        skill.AreaSkillSettings = null;
        skill.NumberOfHitsPerAttack = 4;
        var (player, handler, counter) = await this.CreateSetupAsync(skill, 1).ConfigureAwait(false);
        player.GameContext.PlugInManager.RegisterPlugIn<IAreaSkillPlugIn, MUnique.OpenMU.GameLogic.PlayerActions.Skills.DragonRoarSkillPlugIn>();
        await this.AddMonsterAsync(player.GameContext, player, 3, 0).ConfigureAwait(false);
        await this.AddMonsterAsync(player.GameContext, player, 6, 0).ConfigureAwait(false);

        Assert.That((await CountHitsPerTickAsync(handler, counter, 4).ConfigureAwait(false)).Sum(), Is.EqualTo(8));
    }

    /// <summary>
    /// An area skill puts its effect on the targets, e.g. the slowdown of Ice Storm; not when it's cast by a bot.
    /// </summary>
    /// <param name="isBot">Whether the caster is a bot.</param>
    [TestCase(false)]
    [TestCase(true)]
    public async ValueTask AreaSkillAppliesItsEffectAsync(bool isBot)
    {
        var skill = CreateSkill(39, maximumHits: 1, delayMilliseconds: 0);
        var duration = new BasicModel.PowerUpDefinitionValue();
        duration.ConstantValue.Value = 10;
        var effect = new BasicModel.MagicEffectDefinition { Number = 56, Duration = duration };
        var boost = new BasicModel.PowerUpDefinitionValue();
        boost.ConstantValue.Value = 1;
        effect.PowerUpDefinitions.Add(new BasicModel.PowerUpDefinition { TargetAttribute = Stats.IsIced, Boost = boost });
        skill.MagicEffectDef = effect;
        var (player, handler, _) = await this.CreateSetupAsync(skill, 1).ConfigureAwait(false);
        player.Account!.IsBot = isBot;
        var monster = player.CurrentMap!.GetAttackablesInRange(this._origin, 5).OfType<Monster>().Single();

        await handler.PerformAttackAsync().ConfigureAwait(false);
        if (isBot)
        {
            await Task.Delay(1000).ConfigureAwait(false);
            await handler.PerformAttackAsync().ConfigureAwait(false);
        }

        Assert.That(monster.Attributes[Stats.CurrentHealth], Is.LessThan(1_000_000));
        Assert.That(monster.MagicEffectList.ContainsEffect(56), Is.EqualTo(!isBot));
    }

    /// <summary>
    /// The plugin of an area skill is used, e.g. Earthshake pushes the targets away.
    /// </summary>
    [Test]
    public async ValueTask EarthshakePushesTheTargetAsync()
    {
        var (player, handler, _) = await this.CreateSetupAsync(CreateSkill(62, maximumHits: 1, delayMilliseconds: 0), 1).ConfigureAwait(false);
        player.GameContext.PlugInManager.RegisterPlugIn<IAreaSkillPlugIn, MUnique.OpenMU.GameLogic.PlayerActions.Skills.EarthShakeSkillPlugIn>();
        var monster = player.CurrentMap!.GetAttackablesInRange(this._origin, 5).OfType<Monster>().Single();
        var position = monster.Position;

        await handler.PerformAttackAsync().ConfigureAwait(false);

        Assert.That(monster.Position, Is.Not.EqualTo(position));
    }

    /// <summary>
    /// A stunned or sleeping player doesn't attack, and continues afterwards.
    /// </summary>
    /// <param name="isAsleep">Whether the player sleeps; otherwise it's stunned.</param>
    [TestCase(false)]
    [TestCase(true)]
    public async ValueTask NoAttackWhileStunnedOrAsleepAsync(bool isAsleep)
    {
        var (player, handler, counter) = await this.CreateSetupAsync(CreateSkill(41, maximumHits: 1, delayMilliseconds: 0), 1).ConfigureAwait(false);
        var element = new SimpleElement(1, AggregateType.AddRaw);
        var attribute = isAsleep ? Stats.IsAsleep : Stats.IsStunned;
        player.Attributes!.AddElement(element, attribute);

        await handler.PerformAttackAsync().ConfigureAwait(false);
        await handler.PerformAttackBetweenTicksAsync().ConfigureAwait(false);
        Assert.That(counter.Hits, Is.Zero);
        Assert.That(player.Attributes[Stats.CurrentMana], Is.EqualTo(InitialMana));

        player.Attributes.RemoveElement(element, attribute);
        await handler.PerformAttackAsync().ConfigureAwait(false);
        Assert.That(counter.Hits, Is.EqualTo(1));
    }

    /// <summary>
    /// Delayed hits are dropped when the player died in the meantime.
    /// </summary>
    [Test]
    public async ValueTask NoDelayedHitsAfterDeathAsync()
    {
        var (player, handler, counter) = await this.CreateSetupAsync(CreateSkill(5, maximumHits: 2, delayMilliseconds: 500), 1).ConfigureAwait(false);
        await handler.PerformAttackAsync().ConfigureAwait(false);
        await player.KillInstantlyAsync().ConfigureAwait(false);

        for (var tick = 0; tick < 4; tick++)
        {
            handler.AdvanceTick();
            await handler.PerformFollowUpHitsAsync().ConfigureAwait(false);
        }

        Assert.That(counter.Hits, Is.EqualTo(1));
    }

    /// <summary>
    /// Bots keep hitting once per cast.
    /// </summary>
    [Test]
    public async ValueTask BotsKeepOneHitPerCastAsync()
    {
        var (player, handler, counter) = await this.CreateSetupAsync(CreateSkill(5, maximumHits: 2, delayMilliseconds: 500), 1).ConfigureAwait(false);
        player.Account!.IsBot = true;

        // The first call only picks the target, a bot reacts with a delay of up to 900 ms.
        await handler.PerformAttackAsync().ConfigureAwait(false);
        await Task.Delay(1000).ConfigureAwait(false);

        Assert.That((await CountHitsPerTickAsync(handler, counter, 4).ConfigureAwait(false)).Sum(), Is.EqualTo(1));
    }

    /// <summary>
    /// Casts once and returns the hits of the cast itself, followed by those of each tick of 250 ms after it.
    /// </summary>
    private static async Task<int[]> CountHitsPerTickAsync(CombatHandler handler, HitCounter counter, int ticks)
    {
        var result = new int[ticks + 1];
        await handler.PerformAttackAsync().ConfigureAwait(false);
        result[0] = counter.Hits;
        for (var tick = 1; tick <= ticks; tick++)
        {
            var before = counter.Hits;
            handler.AdvanceTick();
            await handler.PerformFollowUpHitsAsync().ConfigureAwait(false);
            result[tick] = counter.Hits - before;
        }

        return result;
    }

    private static BasicModel.Skill CreateSkill(short number, int maximumHits, int delayMilliseconds)
    {
        var skill = new BasicModel.Skill
        {
            Number = number,
            Range = 6,
            AttackDamage = 10,
            NumberOfHitsPerAttack = 1,
            DamageType = DamageType.Physical,
            SkillType = SkillType.AreaSkillAutomaticHits,
            AreaSkillSettings = new BasicModel.AreaSkillSettings
            {
                MinimumNumberOfHitsPerTarget = 1,
                MaximumNumberOfHitsPerTarget = maximumHits,
                DelayBetweenHits = TimeSpan.FromMilliseconds(delayMilliseconds),
                HitChancePerDistanceMultiplier = 1f,
            },
        };
        skill.ConsumeRequirements.Add(new BasicModel.AttributeRequirement { Attribute = Stats.CurrentMana, MinimumValue = ManaCost });
        return skill;
    }

    private async ValueTask<(OfflinePlayer Player, CombatHandler Handler, HitCounter Counter)> CreateSetupAsync(BasicModel.Skill skill, byte monsterDistance)
    {
        var gameContext = GameContextTestHelper.CreateGameContext();
        var player = await PlayerTestHelper.CreateOfflineLevelingPlayerAsync(gameContext).ConfigureAwait(false);
        player.Position = this._origin;
        player.HuntingOrigin = this._origin;
        player.Attributes![Stats.CurrentMana] = InitialMana;
        player.Attributes.AddElement(new ConstValueAttribute(1_000_000, Stats.AttackRatePvm), Stats.AttackRatePvm);

        await this.AddMonsterAsync(gameContext, player, monsterDistance, 0).ConfigureAwait(false);

        await player.SkillList!.AddLearnedSkillAsync(skill).ConfigureAwait(false);
        var counter = new HitCounter();
        gameContext.PlugInManager.RegisterPlugInAtPlugInPoint<IAttackableGotHitPlugIn>(counter);
        var config = new MuHelperSettings { HuntingRange = 10, BasicSkillId = skill.Number };
        player.MuHelperSettings = config;
        return (player, new CombatHandler(player, config, new MovementHandler(player, config)), counter);
    }

    private async ValueTask AddMonsterAsync(IGameContext gameContext, OfflinePlayer player, int offsetX, int offsetY)
    {
        var definition = new BasicModel.MonsterDefinition { ObjectKind = NpcObjectKind.Monster };
        definition.Attributes.Add(new BasicModel.MonsterAttribute { AttributeDefinition = Stats.Level, Value = 6 });
        definition.Attributes.Add(new BasicModel.MonsterAttribute { AttributeDefinition = Stats.MaximumHealth, Value = 1_000_000 });
        definition.Attributes.Add(new BasicModel.MonsterAttribute { AttributeDefinition = Stats.DefenseBase, Value = 5 });
        definition.Attributes.Add(new BasicModel.MonsterAttribute { AttributeDefinition = Stats.DefenseRatePvm, Value = 1 });
        var map = player.CurrentMap!;
        var x = (byte)(this._origin.X + offsetX);
        var y = (byte)(this._origin.Y + offsetY);
        var area = new MonsterSpawnArea { MonsterDefinition = definition, GameMap = map.Definition, X1 = x, X2 = x, Y1 = y, Y2 = y, Quantity = 1 };
        var monster = new Monster(area, definition, map, NullDropGenerator.Instance, new Mock<INpcIntelligence>().Object, gameContext.PlugInManager, gameContext.PathFinderPool);
        monster.Initialize();
        await map.AddAsync(monster).ConfigureAwait(false);
    }

    [Guid("4C0F3A1B-7E52-4B0D-9B7C-2D64E1A8F935")]
    private sealed class HitCounter : IAttackableGotHitPlugIn
    {
        public int Hits { get; private set; }

        public void AttackableGotHit(IAttackable attackable, IAttacker attacker, HitInfo hitInfo) => this.Hits++;
    }
}
