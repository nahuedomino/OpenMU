// <copyright file="KalimaLevelRequirementTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.PlayerActions.Items;
using MUnique.OpenMU.GameLogic.PlayerActions.Skills;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.Pathfinding;

/// <summary>
/// Tests that every entrance to Kalima requires the minimum character level of the level of Kalima.
/// </summary>
[TestFixture]
public class KalimaLevelRequirementTest
{
    private const short FirstGateNpcNumber = 152;

    private const short IllusionOfKalimaOne = 161;

    private static readonly short[] KalimaMapNumbers = [24, 25, 26, 27, 28, 29, 36];

    /// <summary>
    /// Tests the minimum levels, which are lower for the special characters.
    /// </summary>
    /// <param name="kalimaLevel">The level of Kalima.</param>
    /// <param name="minimumLevel">The expected minimum character level.</param>
    /// <param name="isSpecialCharacter">If set to <c>true</c>, the character is a Magic Gladiator, Dark Lord or Rage Fighter.</param>
    [TestCase(1, 40, false)]
    [TestCase(2, 131, false)]
    [TestCase(6, 331, false)]
    [TestCase(7, 350, false)]
    [TestCase(1, 20, true)]
    [TestCase(2, 111, true)]
    [TestCase(6, 311, true)]
    [TestCase(7, 350, true)]
    public async Task MinimumLevelAsync(int kalimaLevel, int minimumLevel, bool isSpecialCharacter)
    {
        var player = await CreatePlayerAsync(CreateGameContext(), KalimaMapNumbers[0], minimumLevel).ConfigureAwait(false);
        player.SelectedCharacter!.CharacterClass!.LevelWarpRequirementReductionPercent = isSpecialCharacter ? 34 : 0;

        Assert.That(KalimaGate.IsLevelSufficient(player, kalimaLevel), Is.True);
        player.Attributes![Stats.Level] = minimumLevel - 1;
        Assert.That(KalimaGate.IsLevelSufficient(player, kalimaLevel), Is.False);
    }

    /// <summary>
    /// Tests that a lost map opens the gate only from the minimum level on, and is kept otherwise.
    /// </summary>
    /// <param name="characterLevel">The character level.</param>
    /// <param name="isOpened">If set to <c>true</c>, the gate is expected to open.</param>
    [TestCase(130, false)]
    [TestCase(131, true)]
    public async Task LostMapRequiresMinimumLevelAsync(int characterLevel, bool isOpened)
    {
        var player = await CreatePlayerAsync(CreateGameContext(), 0, characterLevel).ConfigureAwait(false);
        var lostMap = new Item { Definition = new ItemDefinition { Group = 14, Number = 28 }, Level = 2 };
        var arguments = new IItemDropPlugIn.ItemDropArguments();

        await new LostMapDroppedPlugIn().HandleItemDropAsync(player, lostMap, player.Position, arguments).ConfigureAwait(false);

        Assert.That(arguments.WasHandled, Is.True);
        Assert.That(arguments.Success, Is.EqualTo(isOpened));
        Assert.That(player.CurrentMap!.GetNpcsInRange(player.Position, 2).OfType<GateNpc>().Any(), Is.EqualTo(isOpened));
    }

    /// <summary>
    /// Tests that killing the Illusion of Kundun alone opens the gate to the next level only from its minimum level on.
    /// </summary>
    /// <param name="characterLevel">The character level.</param>
    /// <param name="isOpened">If set to <c>true</c>, the gate is expected to open.</param>
    [TestCase(100, false)]
    [TestCase(130, false)]
    [TestCase(131, true)]
    public async Task GateOfIllusionRequiresMinimumLevelAsync(int characterLevel, bool isOpened)
    {
        var player = await CreatePlayerAsync(CreateGameContext(), KalimaMapNumbers[0], characterLevel).ConfigureAwait(false);

        await KillIllusionAsync(player).ConfigureAwait(false);

        Assert.That(player.CurrentMap!.GetNpcsInRange(player.Position, 2).OfType<GateNpc>().Any(), Is.EqualTo(isOpened));
    }

    /// <summary>
    /// Tests that the gate takes only the party members who reached the minimum level, no matter who made the kill.
    /// </summary>
    /// <param name="killerLevel">The level of the killer.</param>
    /// <param name="memberLevel">The level of the other party member.</param>
    [TestCase(150, 100)]
    [TestCase(100, 150)]
    public async Task GateLeavesPartyMembersBelowMinimumLevelAsync(int killerLevel, int memberLevel)
    {
        var gameContext = CreateGameContext();
        var killer = await CreatePlayerAsync(gameContext, KalimaMapNumbers[0], killerLevel).ConfigureAwait(false);
        var member = await CreatePlayerAsync(gameContext, KalimaMapNumbers[0], memberLevel).ConfigureAwait(false);
        await CreatePartyAsync(killer, member).ConfigureAwait(false);
        member.Position = killer.Position;

        await KillIllusionAsync(killer).ConfigureAwait(false);

        var (passing, staying) = killerLevel > memberLevel ? (killer, member) : (member, killer);
        for (var i = 0; i < 50 && GetMapNumber(passing) != KalimaMapNumbers[1]; i++)
        {
            await Task.Delay(100).ConfigureAwait(false);
        }

        Assert.That(GetMapNumber(passing), Is.EqualTo(KalimaMapNumbers[1]));

        // The gate checks once per second.
        await Task.Delay(TimeSpan.FromSeconds(1.5)).ConfigureAwait(false);
        Assert.That(GetMapNumber(staying), Is.EqualTo(KalimaMapNumbers[0]));
    }

    /// <summary>
    /// Tests that a Dark Lord can't summon party members to a level of Kalima which they can't enter.
    /// </summary>
    /// <param name="memberLevel">The level of the party member.</param>
    /// <param name="canBeSummoned">If set to <c>true</c>, the member can be summoned.</param>
    [TestCase(130, false)]
    [TestCase(131, true)]
    public async Task SummonPartyRequiresMinimumLevelAsync(int memberLevel, bool canBeSummoned)
    {
        var gameContext = CreateGameContext();
        var summoner = await CreatePlayerAsync(gameContext, KalimaMapNumbers[1], 400).ConfigureAwait(false);
        var member = await CreatePlayerAsync(gameContext, 0, memberLevel).ConfigureAwait(false);
        await CreatePartyAsync(summoner, member).ConfigureAwait(false);

        Assert.That(SummonPartySkillPlugin.CanPlayerSummonTarget(summoner, member), Is.EqualTo(canBeSummoned));
    }

    private static short GetMapNumber(Player player) => player.SelectedCharacter!.CurrentMap!.Number;

    private static async ValueTask CreatePartyAsync(params Player[] members)
    {
        var party = new Party(new PartyManager(5, new NullLogger<Party>()), 5, new NullLogger<Party>());
        foreach (var member in members)
        {
            await party.AddAsync(member).ConfigureAwait(false);
        }
    }

    private static async ValueTask KillIllusionAsync(Player killer)
    {
        var map = killer.CurrentMap!;
        var definition = new MUnique.OpenMU.Persistence.BasicModel.MonsterDefinition { Id = Guid.NewGuid(), Number = IllusionOfKalimaOne, ObjectKind = NpcObjectKind.Monster };
        var spawnArea = new MUnique.OpenMU.Persistence.BasicModel.MonsterSpawnArea
        {
            MonsterDefinition = definition,
            GameMap = map.Definition,
            X1 = killer.Position.X,
            Y1 = killer.Position.Y,
            X2 = killer.Position.X,
            Y2 = killer.Position.Y,
            Quantity = 1,
        };
        var monster = new Monster(spawnArea, definition, map, NullDropGenerator.Instance, new Mock<INpcIntelligence>().Object, killer.GameContext.PlugInManager, killer.GameContext.PathFinderPool);
        monster.Initialize();
        var plugIn = new KalimaGateOnKundunKilledPlugIn
        {
            Configuration = new KalimaGateOnKundunKilledPlugInConfiguration { WarpDelay = TimeSpan.Zero },
        };
        await plugIn.AttackableGotKilledAsync(monster, killer).ConfigureAwait(false);
    }

    private static IGameContext CreateGameContext()
    {
        var gameContext = GameContextTestHelper.CreateGameContext();
        for (var i = 0; i < KalimaMapNumbers.Length; i++)
        {
            gameContext.Configuration.Monsters.Add(new MUnique.OpenMU.Persistence.BasicModel.MonsterDefinition
            {
                Number = (short)(FirstGateNpcNumber + i),
                ObjectKind = NpcObjectKind.Gate,
            });

            var map = new MUnique.OpenMU.Persistence.BasicModel.GameMapDefinition
            {
                Number = KalimaMapNumbers[i],
                TerrainData = new byte[ushort.MaxValue + 3],
            };
            map.ExitGates.Add(new MUnique.OpenMU.Persistence.BasicModel.ExitGate { Id = Guid.NewGuid(), Map = map, X1 = 10, Y1 = 10, X2 = 12, Y2 = 12 });
            gameContext.Configuration.Maps.Add(map);
        }

        return gameContext;
    }

    private static async ValueTask<Player> CreatePlayerAsync(IGameContext gameContext, short mapNumber, int characterLevel)
    {
        var player = await PlayerTestHelper.CreatePlayerAsync(gameContext).ConfigureAwait(false);
        await player.ClientReadyAfterMapChangeAsync().ConfigureAwait(false);
        player.Attributes![Stats.Level] = characterLevel;
        if (KalimaMapNumbers.Contains(mapNumber))
        {
            await player.WarpToAsync(gameContext.Configuration.Maps.First(m => m.Number == mapNumber).ExitGates.First()).ConfigureAwait(false);
            await player.ClientReadyAfterMapChangeAsync().ConfigureAwait(false);
        }

        return player;
    }
}
