// <copyright file="MarketListing.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.DataModel.Entities;

/// <summary>
/// An item which is offered on the global market, with the data to find it.
/// </summary>
/// <remarks>
/// The item itself lies in the <see cref="Storage"/> of the listing while it's offered, and until the seller
/// collects it after a cancellation or the expiration. The search columns are copied from the item when it's
/// listed, so that the market can be searched without loading the items.
/// Sold listings are kept, they are the price history.
/// </remarks>
[AggregateRoot]
public class MarketListing
{
    /// <summary>
    /// Gets or sets the identifier.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Gets or sets the identifier of the account of the seller.
    /// </summary>
    public Guid SellerAccountId { get; set; }

    /// <summary>
    /// Gets or sets the name of the character which listed the item.
    /// </summary>
    public string SellerCharacterName { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the storage which holds the listed item.
    /// </summary>
    [MemberOfAggregate]
    public virtual ItemStorage? Storage { get; set; }

    /// <summary>
    /// Gets or sets the price, in zen or in pieces of the price item.
    /// </summary>
    public int Price { get; set; }

    /// <summary>
    /// Gets or sets the group of the item with which the price is paid, e.g. 14 for jewels; <c>null</c> for zen.
    /// </summary>
    public byte? PriceItemGroup { get; set; }

    /// <summary>
    /// Gets or sets the number of the item with which the price is paid, e.g. 13 for the Jewel of Bless.
    /// </summary>
    public short? PriceItemNumber { get; set; }

    /// <summary>
    /// Gets or sets the second part of the price, in zen or in pieces of the second price item; 0 when the price has one part.
    /// The buyer pays both parts. A price item part comes first, a zen part second.
    /// </summary>
    public int SecondPrice { get; set; }

    /// <summary>
    /// Gets or sets the group of the item with which the second part is paid; <c>null</c> for zen.
    /// </summary>
    public byte? SecondPriceItemGroup { get; set; }

    /// <summary>
    /// Gets or sets the number of the item with which the second part is paid.
    /// </summary>
    public short? SecondPriceItemNumber { get; set; }

    /// <summary>
    /// Gets or sets the zen which the seller paid to list the item.
    /// </summary>
    public int FeePaid { get; set; }

    /// <summary>
    /// Gets or sets the time at which the item was listed (UTC).
    /// </summary>
    public DateTime ListedAt { get; set; }

    /// <summary>
    /// Gets or sets the time at which the listing expires (UTC).
    /// </summary>
    public DateTime ExpiresAt { get; set; }

    /// <summary>
    /// Gets or sets the status.
    /// </summary>
    public MarketListingStatus Status { get; set; }

    /// <summary>
    /// Gets or sets the identifier of the account of the buyer.
    /// </summary>
    public Guid? BuyerAccountId { get; set; }

    /// <summary>
    /// Gets or sets the name of the character which bought the item.
    /// </summary>
    public string? BuyerCharacterName { get; set; }

    /// <summary>
    /// Gets or sets the time at which the listing was sold, cancelled or expired (UTC).
    /// </summary>
    public DateTime? ClosedAt { get; set; }

    /// <summary>
    /// Gets or sets the group of the listed item.
    /// </summary>
    public byte ItemGroup { get; set; }

    /// <summary>
    /// Gets or sets the number of the listed item.
    /// </summary>
    public short ItemNumber { get; set; }

    /// <summary>
    /// Gets or sets the level (+0 to +15) of the listed item.
    /// </summary>
    public byte ItemLevel { get; set; }

    /// <summary>
    /// Gets or sets the character level which is required to wear the listed item.
    /// </summary>
    public int RequiredLevel { get; set; }

    /// <summary>
    /// Gets or sets the character classes which can use the listed item, one bit per class number;
    /// 0 when it's not bound to classes, e.g. jewels.
    /// </summary>
    public long ClassMask { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the listed item has excellent options.
    /// </summary>
    public bool IsExcellent { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the listed item is an ancient item.
    /// </summary>
    public bool IsAncient { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the listed item has sockets.
    /// </summary>
    public bool HasSockets { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the listed item has luck.
    /// </summary>
    public bool HasLuck { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the listed item has a skill.
    /// </summary>
    public bool HasSkill { get; set; }

    /// <summary>
    /// Gets or sets the name of the listed item, for the text search.
    /// </summary>
    public string ItemName { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the listed item as the client receives it, so that pages can be sent without loading the items.
    /// </summary>
    public byte[] ItemData { get; set; } = [];
}
