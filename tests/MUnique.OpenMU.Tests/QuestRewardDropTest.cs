// <copyright file="QuestRewardDropTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Moq;
using MUnique.OpenMU.DataModel.Configuration.Quests;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.PlayerActions.Quests;
using BasicModel = MUnique.OpenMU.Persistence.BasicModel;

/// <summary>
/// Tests the item reward of a quest which doesn't fit into the inventory.
/// </summary>
[TestFixture]
public class QuestRewardDropTest
{
    /// <summary>
    /// A reward item which doesn't fit is dropped as a temporary item, like a monster drop, so it becomes persistent in
    /// the context of whoever picks it up. Before, the dropped item was the new entity of the player's context, which
    /// the pickup attached as an existing row: its save failed with "row is gone already" and the item was lost.
    /// </summary>
    [Test]
    public async Task RewardWhichDoesNotFitIsDroppedAsTemporaryItemAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);

        // Wider than the inventory, so it never fits.
        var definition = new BasicModel.ItemDefinition { Width = 9, Height = 1 };
        var rewardItem = new BasicModel.Item { Definition = definition, Level = 8 };
        var quest = new BasicModel.QuestDefinition { Group = 15, Number = 27 };
        quest.Rewards.Add(new BasicModel.QuestReward { RewardType = QuestRewardType.Item, ItemReward = rewardItem });
        var questState = new BasicModel.CharacterQuestState { Group = 15, ActiveQuest = quest };
        Mock.Get(player.SelectedCharacter!).Setup(c => c.QuestStates).Returns(new List<DataModel.Entities.CharacterQuestState> { questState });

        await new QuestCompletionAction().CompleteQuestAsync(player, 15, 27).ConfigureAwait(false);

        var dropped = player.CurrentMap!.GetDropsInRange(player.Position, 2).OfType<DroppedItem>().Single();
        Assert.That(dropped.Item, Is.TypeOf<TemporaryItem>());
        Assert.That(dropped.Item.Definition, Is.SameAs(definition));
        Assert.That(dropped.Item.Level, Is.EqualTo(8));
        Assert.That(questState.LastFinishedQuest, Is.SameAs(quest));
    }
}
