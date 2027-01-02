// <copyright file="OfflineRageAttackTests.cs" company="MUnique">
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
using MUnique.OpenMU.GameLogic.Views.World;
using MUnique.OpenMU.GameServer.RemoteView.MuHelper;
using MUnique.OpenMU.Pathfinding;
using BasicModel = MUnique.OpenMU.Persistence.BasicModel;

/// <summary>
/// MU Volta: tests that the rage attacks of an offline session hit like the ones of a connected player and are
/// shown to the other players, see <see cref="OfflineRageAttack"/>.
/// </summary>
[TestFixture]
public class OfflineRageAttackTests
{
    private const int ManaCost = 10;
    private const int InitialMana = 100000;

    private readonly Point _origin = new(100, 100);

    /// <summary>
    /// The client sends two skill requests for Beast Uppercut and Chain Drive, and one for the others.
    /// Every request costs the mana of the skill.
    /// </summary>
    /// <param name="number">The skill number.</param>
    /// <param name="hitsPerRequest">The hits per request.</param>
    /// <param name="expectedHits">The expected hits.</param>
    /// <param name="expectedRequests">The expected number of requests.</param>
    [TestCase((short)260, 4, 4, 1)]
    [TestCase((short)261, 2, 4, 2)]
    [TestCase((short)262, 4, 8, 2)]
    [TestCase((short)265, 1, 1, 1)]
    public async ValueTask HitsAsOftenAsOnlineAsync(short number, int hitsPerRequest, int expectedHits, int expectedRequests)
    {
        var (player, handler, counter) = await this.CreateSetupAsync(CreateSkill(number, hitsPerRequest), 1).ConfigureAwait(false);

        var hits = await CountHitsPerTickAsync(handler, counter, 12).ConfigureAwait(false);

        Assert.That(hits[0], Is.EqualTo(hitsPerRequest), "hits of the first request");
        Assert.That(hits.Sum(), Is.EqualTo(expectedHits));
        Assert.That(hits.Count(h => h > 0), Is.EqualTo(expectedRequests));
        Assert.That(player.Attributes![Stats.CurrentMana], Is.EqualTo(InitialMana - (expectedRequests * ManaCost)));
    }

    /// <summary>
    /// The second hits come before the swing is over, so that the next attack doesn't overlap with them.
    /// </summary>
    /// <param name="number">The skill number.</param>
    /// <param name="attackSpeed">The attack speed.</param>
    [TestCase((short)261, 0)]
    [TestCase((short)261, 200)]
    [TestCase((short)262, 0)]
    [TestCase((short)262, 200)]
    public async ValueTask SecondHitsComeDuringTheSwingAsync(short number, int attackSpeed)
    {
        var skill = CreateSkill(number, 1);
        var (player, handler, counter) = await this.CreateSetupAsync(skill, 1).ConfigureAwait(false);
        player.Attributes!.AddElement(new SimpleElement(attackSpeed, AggregateType.AddRaw), Stats.AttackSpeed);
        var swingTicks = ClientSwingTime.GetTicks(player, skill);

        var hits = await CountHitsPerTickAsync(handler, counter, 12).ConfigureAwait(false);

        var secondHitTick = Array.FindIndex(hits, 1, h => h > 0);
        Assert.That(secondHitTick, Is.InRange(1, swingTicks));
    }

    /// <summary>
    /// Other players only see the swing by the rage attack message, which is sent once per attack.
    /// </summary>
    /// <param name="number">The skill number.</param>
    /// <param name="expectedMessages">The expected number of messages.</param>
    [TestCase((short)260, 0)]
    [TestCase((short)261, 1)]
    [TestCase((short)262, 1)]
    [TestCase((short)263, 1)]
    [TestCase((short)265, 1)]
    public async ValueTask OtherPlayersSeeTheSwingAsync(short number, int expectedMessages)
    {
        var (player, handler, counter) = await this.CreateSetupAsync(CreateSkill(number, 1), 1).ConfigureAwait(false);
        var observer = await PlayerTestHelper.CreatePlayerAsync(player.GameContext).ConfigureAwait(false);
        await player.AddObserverAsync(observer).ConfigureAwait(false);

        await CountHitsPerTickAsync(handler, counter, 12).ConfigureAwait(false);

        Mock.Get(observer.ViewPlugIns.GetPlugIn<IShowRageAttackPlugIn>()!)
            .Verify(v => v.ShowAttackAsync(player, It.IsAny<IIdentifiable>(), (ushort)number), Times.Exactly(expectedMessages));
    }

    /// <summary>
    /// Dark Side hits up to 5 monsters 4 times each, for the costs of one cast.
    /// </summary>
    [Test]
    public async ValueTask DarkSideHitsSeveralMonstersAsync()
    {
        var (player, handler, counter) = await this.CreateSetupAsync(CreateSkill(263, 1), 1).ConfigureAwait(false);
        for (var i = 0; i < 5; i++)
        {
            await this.AddMonsterAsync(player.GameContext, player, 2, i - 2).ConfigureAwait(false);
        }

        await handler.PerformAttackAsync().ConfigureAwait(false);
        for (var wait = 0; wait < 50 && counter.Hits < 20; wait++)
        {
            await Task.Delay(100).ConfigureAwait(false);
        }

        await Task.Delay(400).ConfigureAwait(false);
        Assert.That(counter.Hits, Is.EqualTo(20));
        Assert.That(player.Attributes![Stats.CurrentMana], Is.EqualTo(InitialMana - ManaCost));
    }

    /// <summary>
    /// Chain Drive dashes next to the target.
    /// </summary>
    [Test]
    public async ValueTask ChainDriveDashesToTheTargetAsync()
    {
        var (player, handler, counter) = await this.CreateSetupAsync(CreateSkill(262, 4), 4).ConfigureAwait(false);

        var hits = await CountHitsPerTickAsync(handler, counter, 12).ConfigureAwait(false);

        Assert.That(player.Position, Is.EqualTo(new Point(103, 100)));
        Assert.That(hits.Sum(), Is.EqualTo(8));
    }

    /// <summary>
    /// The second hits are dropped without costs when the target died by the first ones, and when the player died.
    /// </summary>
    /// <param name="playerDies">Whether the player dies; otherwise, the monster.</param>
    [TestCase(false)]
    [TestCase(true)]
    public async ValueTask NoSecondHitsAfterDeathAsync(bool playerDies)
    {
        var (player, handler, counter) = await this.CreateSetupAsync(CreateSkill(261, 2), 1).ConfigureAwait(false);
        var monster = player.CurrentMap!.GetAttackablesInRange(this._origin, 5).OfType<Monster>().Single();
        if (!playerDies)
        {
            monster.Health = 0; // the next hit kills it, also without any damage
        }

        await handler.PerformAttackAsync().ConfigureAwait(false);
        if (playerDies)
        {
            await player.KillInstantlyAsync().ConfigureAwait(false);
        }

        Assert.That(monster.IsAlive, Is.EqualTo(playerDies));
        var hits = counter.Hits;
        var mana = player.Attributes![Stats.CurrentMana];

        for (var tick = 0; tick < 12; tick++)
        {
            handler.AdvanceTick();
            await handler.PerformFollowUpHitsAsync().ConfigureAwait(false);
        }

        Assert.That(counter.Hits, Is.EqualTo(hits));
        Assert.That(player.Attributes![Stats.CurrentMana], Is.EqualTo(mana));
    }

    /// <summary>
    /// Bots keep their single skill request per attack.
    /// </summary>
    [Test]
    public async ValueTask BotsKeepOneRequestAsync()
    {
        var (player, handler, counter) = await this.CreateSetupAsync(CreateSkill(262, 4), 1).ConfigureAwait(false);
        player.Account!.IsBot = true;

        // The first call only picks the target, a bot reacts with a delay of up to 900 ms.
        await handler.PerformAttackAsync().ConfigureAwait(false);
        await Task.Delay(1000).ConfigureAwait(false);

        Assert.That((await CountHitsPerTickAsync(handler, counter, 12).ConfigureAwait(false)).Sum(), Is.EqualTo(4));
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

    private static BasicModel.Skill CreateSkill(short number, int hitsPerRequest)
    {
        var skill = new BasicModel.Skill
        {
            Number = number,
            Range = 4,
            AttackDamage = 10,
            NumberOfHitsPerAttack = (short)hitsPerRequest,
            DamageType = DamageType.Physical,
            SkillType = SkillType.DirectHit,
            Target = SkillTarget.Explicit,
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
        var definition = new BasicModel.MonsterDefinition { ObjectKind = NpcObjectKind.Monster, RespawnDelay = TimeSpan.FromMinutes(1) };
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

    [Guid("A2E6B7D4-13C9-4F58-8E0A-6B9D27C4F1E3")]
    private sealed class HitCounter : IAttackableGotHitPlugIn
    {
        public int Hits { get; private set; }

        public void AttackableGotHit(IAttackable attackable, IAttacker attacker, HitInfo hitInfo) => this.Hits++;
    }
}
