// <copyright file="MarketExtensions.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.EntityFramework.Extensions.ModelBuilder;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MUnique.OpenMU.Persistence.EntityFramework.Model;

/// <summary>
/// Extensions for the model builder of the entities of the global market.
/// </summary>
internal static class MarketExtensions
{
    /// <summary>
    /// Applies the settings for the <see cref="MarketListing"/> entity.
    /// </summary>
    /// <param name="builder">The builder.</param>
    public static void Apply(this EntityTypeBuilder<MarketListing> builder)
    {
        builder.Property(listing => listing.SellerCharacterName).HasMaxLength(10);
        builder.Property(listing => listing.BuyerCharacterName).HasMaxLength(10);
        builder.Property(listing => listing.ItemName).HasMaxLength(64);
        builder.HasIndex(listing => new { listing.Status, listing.ItemGroup, listing.ListedAt });
        builder.HasIndex(listing => new { listing.SellerAccountId, listing.Status });
        builder.HasIndex(listing => new { listing.Status, listing.ExpiresAt });
        builder.HasIndex(listing => new { listing.ItemGroup, listing.ItemNumber, listing.ClosedAt });
        builder.HasOne<Account>()
            .WithMany()
            .HasForeignKey(listing => listing.SellerAccountId)
            .OnDelete(DeleteBehavior.Cascade);
    }

    /// <summary>
    /// Applies the settings for the <see cref="MarketCredit"/> entity.
    /// </summary>
    /// <param name="builder">The builder.</param>
    public static void Apply(this EntityTypeBuilder<MarketCredit> builder)
    {
        builder.HasIndex(credit => new { credit.AccountId, credit.CollectedAt });
        builder.HasIndex(credit => credit.ListingId);
        builder.HasOne<Account>()
            .WithMany()
            .HasForeignKey(credit => credit.AccountId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
