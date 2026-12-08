// <copyright file="RageSkillDashTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Moq;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.PlayerActions.Skills;
using MUnique.OpenMU.GameLogic.Views.World;
using MUnique.OpenMU.GameServer.MessageHandler;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Network.Packets.ClientToServer;
using MUnique.OpenMU.Pathfinding;
using MonsterAttribute = MUnique.OpenMU.Persistence.BasicModel.MonsterAttribute;
using MonsterDefinition = MUnique.OpenMU.Persistence.BasicModel.MonsterDefinition;

/// <summary>
/// Tests the Chain Drive dash of the <see cref="RageSkillAttackAction"/>.
/// </summary>
[TestFixture]
internal class RageSkillDashTest
{
    /// <summary>
    /// Tests that the dash lands on the tile in front of the target, on the fighter's side.
    /// </summary>
    [Test]
    public void LandsInFrontOfTheTarget()
    {
        Assert.That(RageSkillAttackAction.GetDashLanding(new Point(100, 100), new Point(104, 100), _ => true), Is.EqualTo(new Point(103, 100)));
        Assert.That(RageSkillAttackAction.GetDashLanding(new Point(100, 100), new Point(103, 103), _ => true), Is.EqualTo(new Point(102, 102)));
        Assert.That(RageSkillAttackAction.GetDashLanding(new Point(100, 100), new Point(100, 96), _ => true), Is.EqualTo(new Point(100, 97)));
    }

    /// <summary>
    /// Tests that a fighter next to the target doesn't dash.
    /// </summary>
    [Test]
    public void NoDashNextToTheTarget()
    {
        Assert.That(RageSkillAttackAction.GetDashLanding(new Point(100, 100), new Point(101, 101), _ => true), Is.Null);
        Assert.That(RageSkillAttackAction.GetDashLanding(new Point(100, 100), new Point(100, 100), _ => true), Is.Null);
    }

    /// <summary>
    /// Tests that a blocked front tile makes the dash land on the next nearest tile around the target.
    /// </summary>
    [Test]
    public void BlockedFrontTileTakesTheNextNearest()
    {
        var front = new Point(103, 100);
        Assert.That(RageSkillAttackAction.GetDashLanding(new Point(100, 100), new Point(104, 100), p => p != front), Is.EqualTo(new Point(103, 99)));
        Assert.That(RageSkillAttackAction.GetDashLanding(new Point(100, 100), new Point(104, 100), _ => false), Is.Null);
    }

    /// <summary>
    /// Tests that the dash stays inside the map at its border.
    /// </summary>
    [Test]
    public void StaysInsideTheMap()
    {
        Assert.That(RageSkillAttackAction.GetDashLanding(new Point(3, 0), new Point(0, 0), _ => true), Is.EqualTo(new Point(1, 0)));
    }

    /// <summary>
    /// Tests that Chain Drive and its strengthener dash, the other rage skills don't.
    /// </summary>
    [Test]
    public void OnlyChainDriveDashes()
    {
        Assert.That(RageSkillAttackAction.DashesToTarget(262), Is.True);
        Assert.That(RageSkillAttackAction.DashesToTarget(558), Is.True);
        Assert.That(RageSkillAttackAction.DashesToTarget(261), Is.False); // Beast Uppercut
        Assert.That(RageSkillAttackAction.DashesToTarget(263), Is.False); // Dark Side
        Assert.That(RageSkillAttackAction.DashesToTarget(559), Is.False); // Dark Side Strengthener
    }

    /// <summary>
    /// Tests that Chain Drive moves the fighter next to its target on the server.
    /// </summary>
    [Test]
    public async ValueTask ChainDriveMovesThePlayerNextToTheTargetAsync()
    {
        var (player, monster, skill) = await CreateAsync(262, new Point(104, 100)).ConfigureAwait(false);

        var dashed = await RageSkillAttackAction.TryDashToTargetAsync(player, monster, skill).ConfigureAwait(false);

        Assert.That(dashed, Is.True);
        Assert.That(player.Position, Is.EqualTo(new Point(103, 100)));
    }

    /// <summary>
    /// Tests that other rage skills (Dark Side) keep the fighter where it stands.
    /// </summary>
    [Test]
    public async ValueTask DarkSideDoesNotMoveThePlayerAsync()
    {
        var (player, monster, skill) = await CreateAsync(263, new Point(104, 100)).ConfigureAwait(false);

        var dashed = await RageSkillAttackAction.TryDashToTargetAsync(player, monster, skill).ConfigureAwait(false);

        Assert.That(dashed, Is.False);
        Assert.That(player.Position, Is.EqualTo(new Point(100, 100)));
    }

    /// <summary>
    /// Tests that a target out of the skill range doesn't pull the fighter to it.
    /// </summary>
    [Test]
    public async ValueTask TargetOutOfRangeDoesNotMoveThePlayerAsync()
    {
        var (player, monster, skill) = await CreateAsync(262, new Point(110, 100)).ConfigureAwait(false);

        var dashed = await RageSkillAttackAction.TryDashToTargetAsync(player, monster, skill).ConfigureAwait(false);

        Assert.That(dashed, Is.False);
        Assert.That(player.Position, Is.EqualTo(new Point(100, 100)));
    }

    /// <summary>
    /// Tests that a second dash right after the first is refused, so repeated cast requests can't move a player around.
    /// </summary>
    [Test]
    public async ValueTask SecondDashRightAfterIsRefusedAsync()
    {
        var (player, monster, skill) = await CreateAsync(262, new Point(104, 100)).ConfigureAwait(false);
        await RageSkillAttackAction.TryDashToTargetAsync(player, monster, skill).ConfigureAwait(false);
        await player.MoveAsync(new Point(100, 100)).ConfigureAwait(false);

        var dashed = await RageSkillAttackAction.TryDashToTargetAsync(player, monster, skill).ConfigureAwait(false);

        Assert.That(dashed, Is.False);
        Assert.That(player.Position, Is.EqualTo(new Point(100, 100)));
    }

    /// <summary>
    /// Tests that the dash itself doesn't consume mana and AG; the hits of the skill do.
    /// </summary>
    [Test]
    public async ValueTask DashConsumesNothingAsync()
    {
        var (player, monster, skill) = await CreateAsync(262, new Point(104, 100)).ConfigureAwait(false);

        await RageSkillAttackAction.TryDashToTargetAsync(player, monster, skill).ConfigureAwait(false);

        Assert.That(player.Attributes![Stats.CurrentMana], Is.EqualTo(100));
        Assert.That(player.Attributes[Stats.CurrentAbility], Is.EqualTo(100));
    }

    /// <summary>
    /// Tests that a fighter without the mana for Chain Drive doesn't dash.
    /// </summary>
    [Test]
    public async ValueTask NoDashWithoutManaAsync()
    {
        var (player, monster, skill) = await CreateAsync(262, new Point(104, 100), mana: 14).ConfigureAwait(false);

        var dashed = await RageSkillAttackAction.TryDashToTargetAsync(player, monster, skill).ConfigureAwait(false);

        Assert.That(dashed, Is.False);
        Assert.That(player.Position, Is.EqualTo(new Point(100, 100)));
    }

    /// <summary>
    /// Tests that a fighter without the AG for Chain Drive doesn't dash.
    /// </summary>
    [Test]
    public async ValueTask NoDashWithoutAbilityAsync()
    {
        var (player, monster, skill) = await CreateAsync(262, new Point(104, 100), ability: 19).ConfigureAwait(false);

        var dashed = await RageSkillAttackAction.TryDashToTargetAsync(player, monster, skill).ConfigureAwait(false);

        Assert.That(dashed, Is.False);
        Assert.That(player.Position, Is.EqualTo(new Point(100, 100)));
    }

    /// <summary>
    /// Tests that the observers get the Chain Drive swing before the dash's move, so their clients show the move as
    /// the quick dash during the swing.
    /// </summary>
    [Test]
    public async ValueTask SwingIsShownBeforeTheDashAsync()
    {
        var (player, monster, _) = await CreateAsync(262, new Point(104, 100)).ConfigureAwait(false);
        var calls = new List<string>();
        Mock.Get(player.ViewPlugIns.GetPlugIn<IShowRageAttackPlugIn>()!)
            .Setup(p => p.ShowAttackAsync(It.IsAny<IIdentifiable>(), It.IsAny<IIdentifiable?>(), It.IsAny<ushort>()))
            .Callback(() => calls.Add("swing"))
            .Returns(ValueTask.CompletedTask);
        Mock.Get(player.ViewPlugIns.GetPlugIn<IObjectMovedPlugIn>()!)
            .Setup(p => p.ObjectMovedAsync(player, MoveType.Instant))
            .Callback(() => calls.Add("move"))
            .Returns(ValueTask.CompletedTask);

        var packet = new byte[RageAttackRequest.Length];
        _ = new RageAttackRequest(packet) { SkillId = 262, TargetId = monster.Id };
        await new RageSkillAttackHandlerPlugIn().HandlePacketAsync(player, packet).ConfigureAwait(false);

        Assert.That(player.Position, Is.EqualTo(new Point(103, 100)));
        Assert.That(calls, Is.EqualTo(new[] { "swing", "move" }));
    }

    /// <summary>
    /// Tests that the fighter doesn't dash into a safezone tile.
    /// </summary>
    [Test]
    public async ValueTask DoesNotLandInSafezoneAsync()
    {
        var (player, monster, skill) = await CreateAsync(262, new Point(104, 100)).ConfigureAwait(false);
        var terrain = player.CurrentMap!.Terrain;
        for (byte x = 103; x <= 105; x++)
        {
            for (byte y = 99; y <= 101; y++)
            {
                terrain.SafezoneMap[x, y] = true;
            }
        }

        var dashed = await RageSkillAttackAction.TryDashToTargetAsync(player, monster, skill).ConfigureAwait(false);

        Assert.That(dashed, Is.False);
        Assert.That(player.Position, Is.EqualTo(new Point(100, 100)));
    }

    private static async ValueTask<(Player Player, Monster Monster, SkillEntry Skill)> CreateAsync(short skillNumber, Point monsterPosition, float mana = 100, float ability = 100)
    {
        var gameContext = GameContextTestHelper.CreateGameContext();
        var player = await PlayerTestHelper.CreatePlayerAsync(gameContext).ConfigureAwait(false);
        var skill = new Persistence.BasicModel.Skill { Number = skillNumber, Range = 4, DamageType = DamageType.Physical };
        skill.ConsumeRequirements.Add(new Persistence.BasicModel.AttributeRequirement { Attribute = Stats.CurrentMana, MinimumValue = 15 });
        skill.ConsumeRequirements.Add(new Persistence.BasicModel.AttributeRequirement { Attribute = Stats.CurrentAbility, MinimumValue = 20 });
        await player.SkillList!.AddLearnedSkillAsync(skill).ConfigureAwait(false);

        var monsterDefinition = new MonsterDefinition { Id = Guid.NewGuid(), ObjectKind = NpcObjectKind.Monster };
        monsterDefinition.Attributes.Add(new MonsterAttribute { AttributeDefinition = Stats.MaximumHealth, Value = 1_000_000 });
        var map = await gameContext.GetMapAsync(0).ConfigureAwait(false);
        var spawnArea = new MonsterSpawnArea
        {
            MonsterDefinition = monsterDefinition,
            GameMap = map!.Definition,
            SpawnTrigger = SpawnTrigger.Automatic,
            X1 = monsterPosition.X,
            Y1 = monsterPosition.Y,
            X2 = monsterPosition.X,
            Y2 = monsterPosition.Y,
            Quantity = 1,
        };
        var monster = new Monster(spawnArea, monsterDefinition, map, NullDropGenerator.Instance, new Mock<INpcIntelligence>().Object, gameContext.PlugInManager, gameContext.PathFinderPool);
        monster.Initialize();
        await map.AddAsync(monster).ConfigureAwait(false);
        await player.MoveAsync(new Point(100, 100)).ConfigureAwait(false);
        player.Attributes![Stats.MaximumMana] = 1000;
        player.Attributes[Stats.CurrentMana] = mana;
        player.Attributes.AddElement(new SimpleElement(1000, AggregateType.AddRaw), Stats.MaximumAbility);
        player.Attributes[Stats.CurrentAbility] = ability;
        return (player, monster, player.SkillList.GetSkill((ushort)skillNumber)!);
    }
}
