// <copyright file="QuestForwardOnlyTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Moq;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.PlayerActions.Quests;
using BasicModel = MUnique.OpenMU.Persistence.BasicModel;

/// <summary>
/// Tests that a character can't take a non-repeatable quest again, neither the last solved one nor an earlier one
/// of the same group (overlapping level ranges made A, B, A possible, with A's item reward twice).
/// </summary>
[TestFixture]
public class QuestForwardOnlyTest
{
    private const short Group = 15;

    /// <summary>
    /// Tests that the NPC offers only the quests after the last solved one.
    /// </summary>
    [Test]
    public async ValueTask NpcOffersOnlyLaterQuestsAsync()
    {
        var (player, _) = await CreatePlayerAsync(repeatable: false, lastFinished: 31).ConfigureAwait(false);

        var available = player.GetAvailableQuestsOfOpenedNpc().Select(q => q.Number);

        Assert.That(available, Is.EquivalentTo(new short[] { 37 }));
    }

    /// <summary>
    /// Tests that repeatable quests are still offered again.
    /// </summary>
    [Test]
    public async ValueTask RepeatableQuestsAreOfferedAgainAsync()
    {
        var (player, _) = await CreatePlayerAsync(repeatable: true, lastFinished: 31).ConfigureAwait(false);

        var available = player.GetAvailableQuestsOfOpenedNpc().Select(q => q.Number);

        Assert.That(available, Is.EquivalentTo(new short[] { 25, 31, 37 }));
    }

    /// <summary>
    /// Tests that starting the last solved quest or an earlier one is refused, even when the client asks for it.
    /// </summary>
    /// <param name="number">The quest number.</param>
    [TestCase((short)31)]
    [TestCase((short)25)]
    public async ValueTask StartingAnAlreadySolvedQuestIsRefusedAsync(short number)
    {
        var (player, state) = await CreatePlayerAsync(repeatable: false, lastFinished: 31).ConfigureAwait(false);

        await new QuestStartAction().StartQuestAsync(player, Group, number).ConfigureAwait(false);

        Assert.That(state.ActiveQuest, Is.Null);
    }

    /// <summary>
    /// Tests that the next quest can be started.
    /// </summary>
    [Test]
    public async ValueTask StartingALaterQuestWorksAsync()
    {
        var (player, state) = await CreatePlayerAsync(repeatable: false, lastFinished: 31).ConfigureAwait(false);

        await new QuestStartAction().StartQuestAsync(player, Group, 37).ConfigureAwait(false);

        Assert.That(state.ActiveQuest?.Number, Is.EqualTo(37));
    }

    /// <summary>
    /// Tests that a character which solved no quest of the group yet gets all of them.
    /// </summary>
    [Test]
    public async ValueTask NothingSolvedOffersAllAsync()
    {
        var (player, _) = await CreatePlayerAsync(repeatable: false, lastFinished: null).ConfigureAwait(false);

        var available = player.GetAvailableQuestsOfOpenedNpc().Select(q => q.Number);

        Assert.That(available, Is.EquivalentTo(new short[] { 25, 31, 37 }));
    }

    /// <summary>
    /// Tests that with a record of the solved quests, a quest skipped before the last solved one is offered and can be
    /// started, while the solved ones stay refused.
    /// </summary>
    [Test]
    public async ValueTask ASkippedEarlierQuestIsOfferedWithTheRecordAsync()
    {
        var (player, state) = await CreatePlayerAsync(repeatable: false, lastFinished: 31, solved: [31]).ConfigureAwait(false);

        Assert.That(player.GetAvailableQuestsOfOpenedNpc().Select(q => q.Number), Is.EquivalentTo(new short[] { 25, 37 }));

        await new QuestStartAction().StartQuestAsync(player, Group, 31).ConfigureAwait(false);
        Assert.That(state.ActiveQuest, Is.Null);

        await new QuestStartAction().StartQuestAsync(player, Group, 25).ConfigureAwait(false);
        Assert.That(state.ActiveQuest?.Number, Is.EqualTo(25));
    }

    /// <summary>
    /// Tests that every recorded quest stays refused, also one below the last solved quest.
    /// </summary>
    [Test]
    public async ValueTask RecordedQuestsStayRefusedAsync()
    {
        var (player, _) = await CreatePlayerAsync(repeatable: false, lastFinished: 25, solved: [25, 37]).ConfigureAwait(false);

        Assert.That(player.GetAvailableQuestsOfOpenedNpc().Select(q => q.Number), Is.EquivalentTo(new short[] { 31 }));
    }

    /// <summary>
    /// Tests that solving a quest records it once, in the marker group, and only for a non-repeatable quest.
    /// </summary>
    [Test]
    public async ValueTask SolvingRecordsTheQuestOnceAsync()
    {
        var (player, _) = await CreatePlayerAsync(repeatable: false, lastFinished: null).ConfigureAwait(false);
        var quest = player.OpenedNpc!.Definition.Quests.First(q => q.Number == 31);

        player.RecordSolvedQuest(quest);
        player.RecordSolvedQuest(quest);

        var markers = player.SelectedCharacter!.QuestStates.Where(q => q.Group == PlayerQuestExtensions.GetSolvedMarkerGroup(Group)).ToList();
        Assert.That(markers, Has.Count.EqualTo(1));
        Assert.That(markers[0].LastFinishedQuest?.Number, Is.EqualTo(31));
        Assert.That(markers[0].ActiveQuest, Is.Null);
        Assert.That(player.GetAvailableQuestsOfOpenedNpc().Select(q => q.Number), Is.EquivalentTo(new short[] { 25, 37 }));

        var (repeatablePlayer, _) = await CreatePlayerAsync(repeatable: true, lastFinished: null).ConfigureAwait(false);
        repeatablePlayer.RecordSolvedQuest(repeatablePlayer.OpenedNpc!.Definition.Quests.First());
        Assert.That(repeatablePlayer.SelectedCharacter!.QuestStates, Has.Count.EqualTo(1));
    }

    /// <summary>
    /// Tests that a started quest stays in the list of the NPC when the character got above its maximum level, while
    /// a quest which wasn't started isn't offered above it.
    /// </summary>
    /// <param name="isStarted">If set to <c>true</c>, the character started the quest before.</param>
    [TestCase(true)]
    [TestCase(false)]
    public async ValueTask OnlyAStartedQuestStaysAboveItsMaximumLevelAsync(bool isStarted)
    {
        var (player, state) = await CreatePlayerAsync(repeatable: false, lastFinished: 25).ConfigureAwait(false);
        var quest = player.OpenedNpc!.Definition.Quests.First(q => q.Number == 31);
        player.Attributes![Stats.Level] = 260;
        quest.MinimumCharacterLevel = 255;
        quest.MaximumCharacterLevel = 259;
        state.ActiveQuest = isStarted ? quest : null;

        Assert.That(player.GetAvailableQuestsOfOpenedNpc().Contains(quest), Is.EqualTo(isStarted));
    }

    private static async ValueTask<(Player Player, CharacterQuestState State)> CreatePlayerAsync(bool repeatable, short? lastFinished, short[]? solved = null)
    {
        var player = await PlayerTestHelper.CreatePlayerAsync(GameContextTestHelper.CreateGameContext()).ConfigureAwait(false);
        var npc = new BasicModel.MonsterDefinition();
        foreach (var number in new short[] { 25, 31, 37 })
        {
            npc.Quests.Add(new BasicModel.QuestDefinition { Group = Group, Number = number, StartingNumber = number, Repeatable = repeatable });
        }

        var state = new BasicModel.CharacterQuestState
        {
            Group = Group,
            LastFinishedQuest = lastFinished is { } n ? npc.Quests.First(q => q.Number == n) : null,
        };
        var states = new List<CharacterQuestState> { state };
        foreach (var number in solved ?? [])
        {
            states.Add(new BasicModel.CharacterQuestState
            {
                Group = PlayerQuestExtensions.GetSolvedMarkerGroup(Group),
                LastFinishedQuest = npc.Quests.First(q => q.Number == number),
            });
        }

        Mock.Get(player.SelectedCharacter!).Setup(c => c.QuestStates).Returns(states);
        player.OpenedNpc = new NonPlayerCharacter(null!, npc, null!);
        return (player, state);
    }
}
