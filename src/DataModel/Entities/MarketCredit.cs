// <copyright file="MarketCredit.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.DataModel.Entities;

/// <summary>
/// The payment for a sold <see cref="MarketListing"/>, which waits in the collection box of the seller.
/// </summary>
/// <remarks>
/// It's created by the buyer and only changed by the seller when it's collected, so the two never change the same row.
/// </remarks>
[AggregateRoot]
public class MarketCredit
{
    /// <summary>
    /// Gets or sets the identifier.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Gets or sets the identifier of the account which receives the payment.
    /// </summary>
    public Guid AccountId { get; set; }

    /// <summary>
    /// Gets or sets the identifier of the sold listing.
    /// </summary>
    public Guid ListingId { get; set; }

    /// <summary>
    /// Gets or sets the amount: zen, or pieces of the currency item. Collecting part of it lowers it.
    /// </summary>
    public int Amount { get; set; }

    /// <summary>
    /// Gets or sets the group of the currency item, e.g. 14 for jewels; <c>null</c> for zen.
    /// </summary>
    public byte? CurrencyItemGroup { get; set; }

    /// <summary>
    /// Gets or sets the number of the currency item.
    /// </summary>
    public short? CurrencyItemNumber { get; set; }

    /// <summary>
    /// Gets or sets the time at which the item was sold (UTC).
    /// </summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>
    /// Gets or sets the time at which the whole amount was collected (UTC); <c>null</c> while something is left.
    /// </summary>
    public DateTime? CollectedAt { get; set; }
}
