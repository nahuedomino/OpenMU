// <copyright file="GlobalMarketRequestHandlerPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameServer.MessageHandler.MuVolta;

using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.GlobalMarket;
using MUnique.OpenMU.GameServer.RemoteView;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// MU Volta: handles the requests of the global market window (C1 FB), see <see cref="GlobalMarketPackets"/>.
/// </summary>
[PlugIn]
[Display(Name = "MU Volta global market requests", Description = "Handles the requests of the global market window of the MU Volta client: search, list, buy, cancel and collect.")]
[Guid("8A3E61D2-5C4F-4E97-B1A8-0F2C7D9E3B16")]
public class GlobalMarketRequestHandlerPlugIn : IPacketHandlerPlugIn
{
    private static readonly TimeSpan MinimumRequestInterval = TimeSpan.FromMilliseconds(300);

    private static readonly ConditionalWeakTable<Player, StrongBox<DateTime>> LastRequests = new();

    private const byte ListFlagAnnounce = 0x01;

    private readonly GlobalMarketActions _actions = new();

    /// <inheritdoc />
    public bool IsEncryptionExpected => false;

    /// <inheritdoc />
    public byte Key => GlobalMarketPackets.RequestCode;

    /// <inheritdoc />
    public async ValueTask HandlePacketAsync(Player player, Memory<byte> packet)
    {
        if (packet.Length < 4 || player is not RemotePlayer remotePlayer)
        {
            return;
        }

        if (packet.Span[3] == GlobalMarketPackets.RequestClientLanguage)
        {
            // MU Volta: not a market request, so it neither waits for nor counts against the market's throttle.
            if (packet.Length >= 6)
            {
                player.TrySetClientLanguage(packet.Span[4..6]);
            }

            return;
        }

        if (!IsAllowedNow(player))
        {
            return;
        }

        var payload = packet[4..];
        switch (packet.Span[3])
        {
            case GlobalMarketPackets.RequestOpen:
                await this._actions.OpenAsync(player).ConfigureAwait(false);
                break;
            case GlobalMarketPackets.RequestBrowse:
                if (GlobalMarketPackets.TryParseBrowse(payload.Span, out var query, out var page))
                {
                    await this._actions.BrowseAsync(player, query, page).ConfigureAwait(false);
                }

                break;
            case GlobalMarketPackets.RequestList when payload.Length >= 8:
                await this.ListAsync(remotePlayer, payload).ConfigureAwait(false);
                break;
            case GlobalMarketPackets.RequestBuy when payload.Length >= 20:
                {
                    var id = new Guid(payload.Span[..16]);
                    var price = BinaryPrimitives.ReadInt32LittleEndian(payload.Span[16..]);
                    var secondPrice = payload.Length >= 24 ? BinaryPrimitives.ReadInt32LittleEndian(payload.Span[20..]) : 0;
                    await this._actions.BuyAsync(player, id, price, secondPrice).ConfigureAwait(false);
                    break;
                }

            case GlobalMarketPackets.RequestOwnListings:
                await this._actions.ShowOwnListingsAsync(player).ConfigureAwait(false);
                break;
            case GlobalMarketPackets.RequestCancel when payload.Length >= 16:
                await this._actions.CancelAsync(player, new Guid(payload.Span[..16])).ConfigureAwait(false);
                break;
            case GlobalMarketPackets.RequestCollection:
                await this._actions.ShowCollectionAsync(player).ConfigureAwait(false);
                break;
            case GlobalMarketPackets.RequestCollect:
                await this._actions.CollectAsync(player).ConfigureAwait(false);
                break;
            default:
                // Unknown or too short: ignore, like other handlers do.
                break;
        }
    }

    private static bool IsAllowedNow(Player player)
    {
        var now = DateTime.UtcNow;
        var last = LastRequests.GetOrCreateValue(player);
        lock (last)
        {
            if (now - last.Value < MinimumRequestInterval)
            {
                return false;
            }

            last.Value = now;
            return true;
        }
    }

    private async ValueTask ListAsync(RemotePlayer player, Memory<byte> payload)
    {
        var slot = payload.Span[0];
        var price = BinaryPrimitives.ReadInt32LittleEndian(payload.Span[1..]);
        var group = payload.Span[5];
        var number = (short)BinaryPrimitives.ReadUInt16LittleEndian(payload.Span[6..]);
        (byte Group, short Number)? priceItem = group == GlobalMarketPackets.Zen ? null : (group, number);
        var secondPrice = 0;
        (byte Group, short Number)? secondPriceItem = null;
        if (payload.Length >= 16)
        {
            secondPrice = BinaryPrimitives.ReadInt32LittleEndian(payload.Span[9..]);
            var secondGroup = payload.Span[13];
            var secondNumber = (short)BinaryPrimitives.ReadUInt16LittleEndian(payload.Span[14..]);
            secondPriceItem = secondGroup == GlobalMarketPackets.Zen ? null : (secondGroup, secondNumber);
        }

        byte[] itemData = [];
        if (player.Inventory?.GetItem(slot) is { } item)
        {
            var serializer = player.ItemSerializer;
            var buffer = new byte[serializer.NeededSpace];
            var length = serializer.SerializeItem(buffer, item);
            itemData = buffer[..length];
        }

        await this._actions.ListItemAsync(player, slot, price, priceItem, itemData, announce: payload.Length >= 9 && (payload.Span[8] & ListFlagAnnounce) != 0, secondPrice, secondPriceItem).ConfigureAwait(false);
    }
}
