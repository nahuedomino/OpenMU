// <copyright file="MarketResult.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.GlobalMarket;

/// <summary>
/// The result of a request to the global market. The values are sent to the client, which shows the text.
/// </summary>
public enum MarketResult : byte
{
    /// <summary>
    /// The request succeeded.
    /// </summary>
    Success = 0,

    /// <summary>
    /// The market is deactivated.
    /// </summary>
    Disabled = 1,

    /// <summary>
    /// Listing and collecting is only possible at the market clerk.
    /// </summary>
    NotAtClerk = 2,

    /// <summary>
    /// The player is busy, e.g. trading, or has an open personal store.
    /// </summary>
    Busy = 3,

    /// <summary>
    /// The character level is too low to list items.
    /// </summary>
    CharacterLevelTooLow = 4,

    /// <summary>
    /// The item wasn't found.
    /// </summary>
    ItemNotFound = 5,

    /// <summary>
    /// The item can't be sold on the market.
    /// </summary>
    ItemNotSellable = 6,

    /// <summary>
    /// The price is out of range.
    /// </summary>
    InvalidPrice = 7,

    /// <summary>
    /// The currency of the price isn't allowed.
    /// </summary>
    CurrencyNotAllowed = 8,

    /// <summary>
    /// The account already has the maximum number of active listings.
    /// </summary>
    TooManyListings = 9,

    /// <summary>
    /// The player doesn't have enough zen, e.g. for the listing fee or the price.
    /// </summary>
    NotEnoughZen = 10,

    /// <summary>
    /// The listing isn't available anymore: sold, cancelled or expired.
    /// </summary>
    ListingNotAvailable = 11,

    /// <summary>
    /// Players can't buy their own listings.
    /// </summary>
    OwnListing = 12,

    /// <summary>
    /// The price differs from the one the client showed.
    /// </summary>
    PriceChanged = 13,

    /// <summary>
    /// The player doesn't have enough pieces of the price item.
    /// </summary>
    NotEnoughItems = 14,

    /// <summary>
    /// The pieces of the price item can't be combined to the exact price, because bundles aren't split.
    /// </summary>
    ExactAmountNotPayable = 15,

    /// <summary>
    /// The inventory has no space.
    /// </summary>
    InventoryFull = 16,

    /// <summary>
    /// There is nothing to collect.
    /// </summary>
    NothingToCollect = 17,

    /// <summary>
    /// Only a part could be collected, because the inventory is full or the zen limit was reached.
    /// </summary>
    PartiallyCollected = 18,

    /// <summary>
    /// The listing doesn't belong to the player.
    /// </summary>
    NotOwnListing = 19,

    /// <summary>
    /// An unexpected error, e.g. the database wasn't reachable.
    /// </summary>
    Failed = 20,

    /// <summary>
    /// The buyer doesn't have enough W Coin.
    /// </summary>
    NotEnoughWCoin = 21,
}
