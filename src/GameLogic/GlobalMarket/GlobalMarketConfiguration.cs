// <copyright file="GlobalMarketConfiguration.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.GlobalMarket;

/// <summary>
/// The configuration of the global market.
/// </summary>
public class GlobalMarketConfiguration
{
    /// <summary>
    /// The default price items: Jewel of Bless, Soul, Chaos, Life and Creation.
    /// </summary>
    public const string DefaultPriceItems = "14/13 14/14 12/15 14/16 14/22";

    /// <summary>
    /// Gets or sets the listing fee in percent of a zen price. It's paid when the item is listed and not refunded.
    /// </summary>
    public int ListingFeePercent { get; set; } = 1;

    /// <summary>
    /// Gets or sets the minimum listing fee in zen. Listings with a price in items pay this fee.
    /// </summary>
    public int MinimumListingFee { get; set; } = 10_000;

    /// <summary>
    /// Gets or sets the sales tax in percent, which is taken from the payment for the seller, rounded down.
    /// </summary>
    public int SalesTaxPercent { get; set; } = 5;

    /// <summary>
    /// Gets or sets a value indicating whether items can be sold for W Coin (the account's WCoin C).
    /// </summary>
    public bool IsWCoinAllowed { get; set; }

    /// <summary>
    /// Gets or sets the sales tax for W Coin prices in percent, which is taken from the payment for the seller, rounded down.
    /// The tax isn't paid to anyone, so it takes W Coin out of the game.
    /// </summary>
    public int WCoinSalesTaxPercent { get; set; } = 10;

    /// <summary>
    /// Gets or sets the minimum W Coin price.
    /// </summary>
    public int MinimumWCoinPrice { get; set; } = 10;

    /// <summary>
    /// Gets or sets the maximum W Coin price.
    /// </summary>
    public int MaximumWCoinPrice { get; set; } = 100_000;

    /// <summary>
    /// Gets or sets how long a listing lasts, in hours.
    /// </summary>
    public int ListingDurationHours { get; set; } = 72;

    /// <summary>
    /// Gets or sets the maximum number of active listings per account.
    /// </summary>
    public int MaximumActiveListingsPerAccount { get; set; } = 10;

    /// <summary>
    /// Gets or sets the minimum character level to list items.
    /// </summary>
    public int MinimumCharacterLevel { get; set; } = 6;

    /// <summary>
    /// Gets or sets a value indicating whether items can only be listed at the market clerk. When <c>false</c> (MU Volta
    /// default), players list from anywhere with the market key; collecting is always at the clerk.
    /// </summary>
    public bool ListOnlyAtClerk { get; set; }

    /// <summary>
    /// Gets or sets the minimum zen price.
    /// </summary>
    public int MinimumZenPrice { get; set; } = 1;

    /// <summary>
    /// Gets or sets the maximum price in pieces of a price item.
    /// </summary>
    public int MaximumItemPrice { get; set; } = 10_000;

    /// <summary>
    /// Gets or sets the number of the NPC which is the market clerk. Items are listed and collected at the clerk;
    /// the market can be browsed everywhere.
    /// </summary>
    public short ClerkNpcNumber { get; set; } = 547;

    /// <summary>
    /// Gets or sets the items with which prices can be paid besides zen, as group/number separated by spaces,
    /// e.g. "14/13 14/14". Empty for zen only.
    /// </summary>
    public string PriceItems { get; set; } = DefaultPriceItems;
}
