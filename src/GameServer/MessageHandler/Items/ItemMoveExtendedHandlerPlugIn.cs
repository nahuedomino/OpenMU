// <copyright file="ItemMoveExtendedHandlerPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameServer.MessageHandler.Items;

using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.PlayerActions.Items;
using MUnique.OpenMU.GameLogic.Views.Inventory;
using MUnique.OpenMU.GameServer.RemoteView.Inventory;
using MUnique.OpenMU.Network.Packets.ClientToServer;
using MUnique.OpenMU.Network.PlugIns;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Packet handler for extended item move packets.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.ItemMoveExtendedHandlerPlugIn_Name), Description = nameof(PlugInResources.ItemMoveExtendedHandlerPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("F68AFB2B-CEE0-420E-89F2-30694045ED46")]
[MinimumClient(106, 3, ClientLanguage.Invariant)]
internal class ItemMoveExtendedHandlerPlugIn : IPacketHandlerPlugIn
{
    private readonly MoveItemAction _moveAction = new();

    /// <inheritdoc/>
    public bool IsEncryptionExpected => false;

    /// <inheritdoc/>
    public byte Key => ItemMoveRequest.Code;

    /// <inheritdoc/>
    public async ValueTask HandlePacketAsync(Player player, Memory<byte> packet)
    {
        ItemMoveRequestExtended message = packet;

        // we don't transmit the item binary data anymore in this extended message.
        // MU Volta: an unknown storage (a client sends 255 for an item whose source it lost) is refused with an answer,
        // instead of an exception which leaves the client waiting for one.
        if (message.FromStorage.ConvertOrNull() is not { } fromStorage || message.ToStorage.ConvertOrNull() is not { } targetStorage)
        {
            player.Logger.LogWarning("Item move from storage {FromStorage} slot {FromSlot} to storage {ToStorage} slot {ToSlot} refused: unknown storage.", message.FromStorage, message.FromSlot, message.ToStorage, message.ToSlot);
            await player.InvokeViewPlugInAsync<IItemMoveFailedPlugIn>(p => p.ItemMoveFailedAsync(null)).ConfigureAwait(false);
            return;
        }

        await this._moveAction.MoveItemAsync(player, message.FromSlot, fromStorage, message.ToSlot, targetStorage).ConfigureAwait(false);
    }
}