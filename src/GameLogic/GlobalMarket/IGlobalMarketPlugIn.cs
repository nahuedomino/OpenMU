// <copyright file="IGlobalMarketPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.GlobalMarket;

using System.Runtime.InteropServices;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Is called after a change of the global market was saved, e.g. for an audit log.
/// </summary>
[PlugInPoint("Global market", "Is called after a listing, purchase, cancellation, expiration or collection of the global market was saved.")]
[Guid("A6C07E2B-5D0F-4E5B-8A51-3F0E6C9B7D12")]
public interface IGlobalMarketPlugIn
{
    /// <summary>
    /// An item was listed.
    /// </summary>
    /// <param name="seller">The seller.</param>
    /// <param name="listing">The listing.</param>
    /// <param name="item">The listed item.</param>
    void ItemListed(Player seller, MarketListing listing, Item item);

    /// <summary>
    /// An item was bought.
    /// </summary>
    /// <param name="buyer">The buyer.</param>
    /// <param name="listing">The listing.</param>
    /// <param name="item">The item, now in the inventory of the buyer.</param>
    /// <param name="paymentItems">The items with which the price was paid; empty for zen.</param>
    /// <param name="payout">What the seller receives of the first part of the price.</param>
    /// <param name="secondPayout">What the seller receives of the second part of the price; 0 without one.</param>
    void ItemBought(Player buyer, MarketListing listing, Item item, IReadOnlyList<Item> paymentItems, int payout, int secondPayout);

    /// <summary>
    /// A listing was cancelled by the seller.
    /// </summary>
    /// <param name="seller">The seller.</param>
    /// <param name="listing">The listing.</param>
    void ListingCancelled(Player seller, MarketListing listing);

    /// <summary>
    /// A listing expired.
    /// </summary>
    /// <param name="listing">The listing.</param>
    void ListingExpired(MarketListing listing);

    /// <summary>
    /// The player collected payments and items.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="zen">The collected zen.</param>
    /// <param name="wCoin">The collected W Coin (the account's WCoin C).</param>
    /// <param name="items">The items which were put into the inventory: jewels of payments and returned items.</param>
    void Collected(Player player, long zen, long wCoin, IReadOnlyList<Item> items);
}
