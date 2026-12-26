// <copyright file="MarketListingQuery.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence;

using MUnique.OpenMU.DataModel.Entities;

/// <summary>
/// The sort order of a <see cref="MarketListingQuery"/>.
/// </summary>
public enum MarketPriceKind
{
    /// <summary>
    /// Zen.
    /// </summary>
    Zen,

    /// <summary>
    /// Pieces of an item, e.g. jewels.
    /// </summary>
    Item,

    /// <summary>
    /// W Coin, the account's WCoin C.
    /// </summary>
    WCoin,
}

/// <summary>
/// The sort order of a search for market listings.
/// </summary>
public enum MarketListingSort
{
    /// <summary>
    /// The newest listings first.
    /// </summary>
    Newest,

    /// <summary>
    /// The lowest price first.
    /// </summary>
    PriceAscending,

    /// <summary>
    /// The highest price first.
    /// </summary>
    PriceDescending,
}

/// <summary>
/// A search for listings of the global market. Filters which are <c>null</c> aren't applied.
/// </summary>
/// <param name="Status">The status of the listings.</param>
/// <param name="Skip">The number of listings to skip, for paging.</param>
/// <param name="Take">The maximum number of listings.</param>
public sealed record MarketListingQuery(MarketListingStatus Status, int Skip = 0, int Take = 20)
{
    /// <summary>
    /// The <see cref="MarketListing.PriceItemGroup"/> of W Coin prices. Item groups are 0 to 15.
    /// </summary>
    public const byte WCoinPriceGroup = 0xFE;

    /// <summary>
    /// Gets the identifier of the seller's account.
    /// </summary>
    public Guid? SellerAccountId { get; init; }

    /// <summary>
    /// Gets the identifier of the buyer's account.
    /// </summary>
    public Guid? BuyerAccountId { get; init; }

    /// <summary>
    /// Gets the item groups; empty for all groups.
    /// </summary>
    public IReadOnlyCollection<byte> ItemGroups { get; init; } = [];

    /// <summary>
    /// Gets the item number, together with a single item group.
    /// </summary>
    public short? ItemNumber { get; init; }

    /// <summary>
    /// Gets the class bit, see <see cref="MarketListing.ClassMask"/>. Items which aren't bound to classes are included.
    /// </summary>
    public long? ClassBit { get; init; }

    /// <summary>
    /// Gets the minimum required level.
    /// </summary>
    public int? MinimumRequiredLevel { get; init; }

    /// <summary>
    /// Gets the maximum required level.
    /// </summary>
    public int? MaximumRequiredLevel { get; init; }

    /// <summary>
    /// Gets the minimum item level (+0 to +15).
    /// </summary>
    public byte? MinimumItemLevel { get; init; }

    /// <summary>
    /// Gets a value indicating whether only excellent items are searched.
    /// </summary>
    public bool OnlyExcellent { get; init; }

    /// <summary>
    /// Gets a value indicating whether only ancient items are searched.
    /// </summary>
    public bool OnlyAncient { get; init; }

    /// <summary>
    /// Gets a value indicating whether only items with sockets are searched.
    /// </summary>
    public bool OnlySockets { get; init; }

    /// <summary>
    /// Gets a value indicating whether only items with luck are searched.
    /// </summary>
    public bool OnlyLuck { get; init; }

    /// <summary>
    /// Gets a value indicating whether only items with a skill are searched.
    /// </summary>
    public bool OnlySkill { get; init; }

    /// <summary>
    /// Gets a part of the item name; case is ignored.
    /// </summary>
    public string? NameContains { get; init; }

    /// <summary>
    /// Gets the kind of the first part of the price; <c>null</c> for any.
    /// </summary>
    public MarketPriceKind? PriceKind { get; init; }

    /// <summary>
    /// Gets the sort order.
    /// </summary>
    public MarketListingSort Sort { get; init; }

    /// <summary>
    /// Gets the listings which expire before this time (UTC).
    /// </summary>
    public DateTime? ExpiresBefore { get; init; }

    /// <summary>
    /// Gets the kind of the first part of the price of the listing.
    /// </summary>
    /// <param name="listing">The listing.</param>
    /// <returns>The kind.</returns>
    public static MarketPriceKind GetPriceKind(MarketListing listing) => listing.PriceItemGroup switch
    {
        null => MarketPriceKind.Zen,
        WCoinPriceGroup => MarketPriceKind.WCoin,
        _ => MarketPriceKind.Item,
    };

    /// <summary>
    /// Determines whether the listing matches the filters of this query, without paging.
    /// It's the reference for the database queries, and used by the in-memory persistence.
    /// </summary>
    /// <param name="listing">The listing.</param>
    /// <returns><c>true</c>, if the listing matches.</returns>
    public bool Matches(MarketListing listing)
    {
        return listing.Status == this.Status
               && (this.SellerAccountId is not { } seller || listing.SellerAccountId == seller)
               && (this.BuyerAccountId is not { } buyer || listing.BuyerAccountId == buyer)
               && (this.ItemGroups.Count == 0 || this.ItemGroups.Contains(listing.ItemGroup))
               && (this.ItemNumber is not { } number || listing.ItemNumber == number)
               && (this.ClassBit is not { } classBit || listing.ClassMask == 0 || (listing.ClassMask & classBit) != 0)
               && (this.MinimumRequiredLevel is not { } minLevel || listing.RequiredLevel >= minLevel)
               && (this.MaximumRequiredLevel is not { } maxLevel || listing.RequiredLevel <= maxLevel)
               && (this.MinimumItemLevel is not { } minItemLevel || listing.ItemLevel >= minItemLevel)
               && (!this.OnlyExcellent || listing.IsExcellent)
               && (!this.OnlyAncient || listing.IsAncient)
               && (!this.OnlySockets || listing.HasSockets)
               && (!this.OnlyLuck || listing.HasLuck)
               && (!this.OnlySkill || listing.HasSkill)
               && (string.IsNullOrWhiteSpace(this.NameContains) || listing.ItemName.Contains(this.NameContains.Trim(), StringComparison.OrdinalIgnoreCase))
               && (this.PriceKind is not { } kind || GetPriceKind(listing) == kind)
               && (this.ExpiresBefore is not { } before || listing.ExpiresAt < before);
    }
}
