// <copyright file="WhisperNotDeliveredTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Moq;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Offline;
using MUnique.OpenMU.GameLogic.PlayerActions.Chat;
using MUnique.OpenMU.GameLogic.Views;
using MUnique.OpenMU.GameServer.RemoteView;

/// <summary>
/// Tests that a player learns that a whispered message wasn't delivered.
/// </summary>
[TestFixture]
public class WhisperNotDeliveredTest
{
    private const string OfflineName = "Offline";

    /// <summary>
    /// Tests the answer for a character which isn't connected, also when its name is typed in another case.
    /// </summary>
    /// <param name="receiverName">The typed name of the receiver.</param>
    [TestCase(OfflineName)]
    [TestCase("oFFLINE")]
    public async Task ReceiverIsNotConnectedAsync(string receiverName)
    {
        var sender = await CreateSenderAsync().ConfigureAwait(false);

        await new ChatMessageAction().ChatMessageAsync(sender, receiverName, "Psst", true).ConfigureAwait(false);

        VerifyNotDelivered(sender, true, Times.Once());
        VerifyNotDelivered(sender, false, Times.Never());
    }

    /// <summary>
    /// Tests the answer for a name which no character has.
    /// </summary>
    [Test]
    public async Task ReceiverDoesNotExistAsync()
    {
        var sender = await CreateSenderAsync().ConfigureAwait(false);

        await new ChatMessageAction().ChatMessageAsync(sender, "Nobody", "Psst", true).ConfigureAwait(false);

        VerifyNotDelivered(sender, false, Times.Once());
        VerifyNotDelivered(sender, true, Times.Never());
    }

    /// <summary>
    /// Tests that a character which levels offline counts as not connected.
    /// </summary>
    [Test]
    public async Task ReceiverLevelsOfflineAsync()
    {
        var sender = await CreateSenderAsync().ConfigureAwait(false);
        await using var offlinePlayer = new OfflinePlayer(sender.GameContext);
        ((GameContext)sender.GameContext).PlayersByCharacterName.TryAdd("Leveler", offlinePlayer);

        await new ChatMessageAction().ChatMessageAsync(sender, "Leveler", "Psst", true).ConfigureAwait(false);

        VerifyNotDelivered(sender, true, Times.Once());
    }

    /// <summary>
    /// Tests that a delivered message has no such answer.
    /// </summary>
    [Test]
    public async Task ReceiverIsConnectedAsync()
    {
        var sender = await CreateSenderAsync().ConfigureAwait(false);
        var receiver = await PlayerTestHelper.CreatePlayerAsync(sender.GameContext).ConfigureAwait(false);
        ((GameContext)sender.GameContext).PlayersByCharacterName.TryAdd("Receiver", receiver);

        await new ChatMessageAction().ChatMessageAsync(sender, "Receiver", "Psst", true).ConfigureAwait(false);

        VerifyNotDelivered(sender, true, Times.Never());
        VerifyNotDelivered(sender, false, Times.Never());
        Mock.Get(receiver.ViewPlugIns.GetPlugIn<IChatViewPlugIn>()!)
            .Verify(v => v.ChatMessageAsync("Psst", It.IsAny<string>(), ChatMessageType.Whisper), Times.Once);
    }

    /// <summary>
    /// Tests the packet of the answer, with a send buffer which still has old data.
    /// </summary>
    /// <param name="receiverExists">If set to <c>true</c>, the receiver exists.</param>
    /// <param name="result">The expected result.</param>
    [TestCase(true, 0)]
    [TestCase(false, 2)]
    public async Task PacketAsync(bool receiverExists, byte result)
    {
        var (player, output) = CastleSiegeRemoteViewTestHelper.CreatePlayer();
        player.Connection!.Output.GetSpan(4).Fill(0xFF);

        await new ChatViewPlugIn(player).WhisperNotDeliveredAsync(receiverExists).ConfigureAwait(false);

        Assert.That(output.ToArray(), Is.EqualTo(new byte[] { 0xC1, 0x04, 0x0C, result }));
    }

    private static void VerifyNotDelivered(Player sender, bool receiverExists, Times times)
    {
        Mock.Get(sender.ViewPlugIns.GetPlugIn<IChatViewPlugIn>()!).Verify(v => v.WhisperNotDeliveredAsync(receiverExists), times);
    }

    private static async ValueTask<Player> CreateSenderAsync()
    {
        var sender = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        using var context = sender.GameContext.PersistenceContextProvider.CreateNewContext();
        var character = context.CreateNew<Character>();
        character.Name = OfflineName;
        await context.SaveChangesAsync().ConfigureAwait(false);
        return sender;
    }
}
