// <copyright file="MarketListingStatus.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.DataModel.Entities;

/// <summary>
/// The status of a <see cref="MarketListing"/>.
/// </summary>
public enum MarketListingStatus
{
    /// <summary>
    /// The item can be bought.
    /// </summary>
    Active,

    /// <summary>
    /// The item was bought and is in the inventory of the buyer: collected by the buyer, or bought before
    /// bought items waited in the collection box (see <see cref="Bought"/>).
    /// </summary>
    Sold,

    /// <summary>
    /// The seller cancelled the listing; the item waits in the collection box of the seller.
    /// </summary>
    Cancelled,

    /// <summary>
    /// The listing expired; the item waits in the collection box of the seller.
    /// </summary>
    Expired,

    /// <summary>
    /// The item of a cancelled or expired listing was collected by the seller.
    /// </summary>
    Collected,

    /// <summary>
    /// The item was bought; it waits in the collection box of the buyer, who collects it at the clerk. Then it's <see cref="Sold"/>.
    /// </summary>
    Bought,
}
