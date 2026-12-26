// <copyright file="GlobalMarketViewPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameServer.RemoteView;

using System.Runtime.InteropServices;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic.GlobalMarket;
using MUnique.OpenMU.GameLogic.Views.GlobalMarket;
using MUnique.OpenMU.GameServer.MessageHandler.MuVolta;
using MUnique.OpenMU.Network;
using MUnique.OpenMU.Network.PlugIns;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// MU Volta: sends the global market window and its pages to the client, see <see cref="GlobalMarketPackets"/>.
/// </summary>
[PlugIn]
[Display(Name = "MU Volta global market view", Description = "Sends the global market window, search pages, own listings, collection box and results to the MU Volta client.")]
[Guid("4F2D9C77-8E1B-4B0A-9C35-6D7A1E0B5F42")]
[MinimumClient(106, 3, ClientLanguage.Invariant)]
public class GlobalMarketViewPlugIn : IGlobalMarketViewPlugIn
{
    private readonly RemotePlayer _player;

    /// <summary>
    /// Initializes a new instance of the <see cref="GlobalMarketViewPlugIn"/> class.
    /// </summary>
    /// <param name="player">The player.</param>
    public GlobalMarketViewPlugIn(RemotePlayer player) => this._player = player;

    /// <inheritdoc />
    public ValueTask OpenAsync(bool atClerk, GlobalMarketConfiguration configuration)
        => this.SendAsync(GlobalMarketPackets.WriteOpen(atClerk, configuration));

    /// <inheritdoc />
    public ValueTask ShowPageAsync(IReadOnlyList<MarketListing> listings, int page, int totalCount)
        => this.SendAsync(GlobalMarketPackets.WritePage(listings, page, totalCount, DateTime.UtcNow, (this._player.Account as MUnique.OpenMU.Persistence.IIdentifiable)?.Id));

    /// <inheritdoc />
    public ValueTask ShowOwnListingsAsync(IReadOnlyList<MarketListing> listings)
        => this.SendAsync(GlobalMarketPackets.WriteOwnListings(listings, DateTime.UtcNow));

    /// <inheritdoc />
    public ValueTask ShowCollectionAsync(IReadOnlyList<(byte? Group, short? Number, long Amount)> credits, IReadOnlyList<MarketListing> returnedListings, IReadOnlyList<MarketSale> sales)
        => this.SendAsync(GlobalMarketPackets.WriteCollection(credits, returnedListings, sales));

    /// <inheritdoc />
    public ValueTask ShowResultAsync(MarketResult result)
        => this.SendAsync(GlobalMarketPackets.WriteResult(result));

    /// <inheritdoc />
    public ValueTask ShowSoldAsync(MarketListing listing, int payout, int secondPayout)
        => this.SendAsync(GlobalMarketPackets.WriteSold(listing, payout, secondPayout));

    private async ValueTask SendAsync(byte[] packet)
    {
        if (this._player.Connection is not { Connected: true } connection)
        {
            return;
        }

        int Write()
        {
            packet.CopyTo(connection.Output.GetSpan(packet.Length));
            return packet.Length;
        }

        await connection.SendAsync(Write).ConfigureAwait(false);
    }
}
