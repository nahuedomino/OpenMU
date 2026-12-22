// <copyright file="QuestForwardOnlyTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Moq;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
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

    private static async ValueTask<(Player Player, CharacterQuestState State)> CreatePlayerAsync(bool repeatable, short? lastFinished)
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
        Mock.Get(player.SelectedCharacter!).Setup(c => c.QuestStates).Returns(new List<CharacterQuestState> { state });
        player.OpenedNpc = new NonPlayerCharacter(null!, npc, null!);
        return (player, state);
    }
}
