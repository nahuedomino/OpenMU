// <copyright file="IGlobalMarketViewPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Views.GlobalMarket;

using MUnique.OpenMU.GameLogic.GlobalMarket;

/// <summary>
/// The view of the global market window.
/// </summary>
public interface IGlobalMarketViewPlugIn : IViewPlugIn
{
    /// <summary>
    /// Opens the market window.
    /// </summary>
    /// <param name="atClerk">If set to <c>true</c>, the player talks to the clerk and can list and collect items.</param>
    /// <param name="configuration">The configuration, to show fee, tax and duration.</param>
    /// <returns>The task.</returns>
    ValueTask OpenAsync(bool atClerk, GlobalMarketConfiguration configuration);

    /// <summary>
    /// Shows a page of the search result.
    /// </summary>
    /// <param name="listings">The listings of the page.</param>
    /// <param name="page">The zero-based page number.</param>
    /// <param name="totalCount">The total number of matching listings.</param>
    /// <returns>The task.</returns>
    ValueTask ShowPageAsync(IReadOnlyList<MarketListing> listings, int page, int totalCount);

    /// <summary>
    /// Shows the active listings of the account of the player.
    /// </summary>
    /// <param name="listings">The listings.</param>
    /// <returns>The task.</returns>
    ValueTask ShowOwnListingsAsync(IReadOnlyList<MarketListing> listings);

    /// <summary>
    /// Shows the collection box: payments and items which wait for the player.
    /// </summary>
    /// <param name="credits">The payments, summed up per currency; zen has no item.</param>
    /// <param name="returnedListings">The cancelled and expired listings, whose items wait.</param>
    /// <param name="sales">MU Volta: the sales whose payments wait, oldest first.</param>
    /// <returns>The task.</returns>
    ValueTask ShowCollectionAsync(IReadOnlyList<(byte? Group, short? Number, long Amount)> credits, IReadOnlyList<MarketListing> returnedListings, IReadOnlyList<MarketSale> sales);

    /// <summary>
    /// Shows the result of a request.
    /// </summary>
    /// <param name="result">The result.</param>
    /// <returns>The task.</returns>
    ValueTask ShowResultAsync(MarketResult result);

    /// <summary>
    /// Tells an online seller that a listing was sold.
    /// </summary>
    /// <param name="listing">The sold listing.</param>
    /// <param name="payout">What the seller receives after the tax.</param>
    /// <param name="secondPayout">The payout of the second part of the price; 0 if the price has one part.</param>
    /// <returns>The task.</returns>
    ValueTask ShowSoldAsync(MarketListing listing, int payout, int secondPayout);
}
