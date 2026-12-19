// <copyright file="MarketRules.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.GlobalMarket;

using System.Globalization;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic.Attributes;

/// <summary>
/// The calculations of the global market: fee, tax, prices and the search data of items.
/// </summary>
public static class MarketRules
{
    /// <summary>
    /// The number of pieces of a bundle per bundle level, like the jewel mix.
    /// </summary>
    public const int PiecesPerBundleLevel = 10;

    /// <summary>
    /// The highest bundle level which the jewel mix creates (30 pieces).
    /// </summary>
    public const byte MaximumBundleLevel = 2;

    /// <summary>
    /// The number of listings per page of the market window.
    /// </summary>
    public const int PageSize = 20;

    /// <summary>
    /// Calculates the listing fee in zen.
    /// </summary>
    /// <param name="configuration">The configuration.</param>
    /// <param name="price">The price.</param>
    /// <param name="isZenPrice">If set to <c>true</c>, the price is in zen; otherwise in pieces of an item.</param>
    /// <returns>The fee.</returns>
    public static int CalculateListingFee(GlobalMarketConfiguration configuration, int price, bool isZenPrice)
    {
        var minimum = Math.Max(0, configuration.MinimumListingFee);
        if (!isZenPrice)
        {
            return minimum;
        }

        var percent = Math.Max(0, configuration.ListingFeePercent);
        var fee = (((long)price * percent) + 99) / 100;
        return (int)Math.Min(int.MaxValue, Math.Max(minimum, fee));
    }

    /// <summary>
    /// Calculates the sales tax, rounded down.
    /// </summary>
    /// <param name="configuration">The configuration.</param>
    /// <param name="price">The price, in zen or pieces.</param>
    /// <returns>The tax.</returns>
    public static int CalculateTax(GlobalMarketConfiguration configuration, int price)
    {
        var percent = Math.Clamp(configuration.SalesTaxPercent, 0, 100);
        return (int)((long)price * percent / 100);
    }

    /// <summary>
    /// Calculates what the seller receives.
    /// </summary>
    /// <param name="configuration">The configuration.</param>
    /// <param name="price">The price.</param>
    /// <returns>The price without the tax.</returns>
    public static int CalculatePayout(GlobalMarketConfiguration configuration, int price)
    {
        return price - CalculateTax(configuration, price);
    }

    /// <summary>
    /// Parses the configured price items.
    /// </summary>
    /// <param name="configuration">The configuration.</param>
    /// <returns>The group and number of each price item.</returns>
    public static IReadOnlyList<(byte Group, short Number)> ParsePriceItems(GlobalMarketConfiguration configuration)
    {
        var result = new List<(byte Group, short Number)>();
        foreach (var part in (configuration.PriceItems ?? string.Empty).Split([' ', ',', ';'], StringSplitOptions.RemoveEmptyEntries))
        {
            var pieces = part.Split('/');
            if (pieces.Length == 2
                && byte.TryParse(pieces[0], NumberStyles.None, CultureInfo.InvariantCulture, out var group)
                && short.TryParse(pieces[1], NumberStyles.None, CultureInfo.InvariantCulture, out var number))
            {
                result.Add((group, number));
            }
        }

        return result;
    }

    /// <summary>
    /// Determines whether the price is allowed, and returns the reason if not.
    /// </summary>
    /// <param name="configuration">The configuration.</param>
    /// <param name="price">The price.</param>
    /// <param name="priceItem">The group and number of the price item; <c>null</c> for zen.</param>
    /// <param name="maximumZen">The maximum zen, which a character can carry.</param>
    /// <returns><see cref="MarketResult.Success"/>, if the price is allowed.</returns>
    public static MarketResult CheckPrice(GlobalMarketConfiguration configuration, int price, (byte Group, short Number)? priceItem, int maximumZen)
    {
        if (priceItem is { } item)
        {
            if (!ParsePriceItems(configuration).Contains(item))
            {
                return MarketResult.CurrencyNotAllowed;
            }

            return price >= 1 && price <= configuration.MaximumItemPrice ? MarketResult.Success : MarketResult.InvalidPrice;
        }

        return price >= Math.Max(1, configuration.MinimumZenPrice) && price <= maximumZen ? MarketResult.Success : MarketResult.InvalidPrice;
    }

    /// <summary>
    /// Splits pieces of a jewel into bundles of 30, 20 and 10 pieces and single pieces, like the jewel mix creates them.
    /// </summary>
    /// <param name="pieces">The number of pieces.</param>
    /// <param name="hasBundles">If set to <c>true</c>, the jewel can be bundled.</param>
    /// <returns>The rows, the biggest first: the bundle level (<c>null</c> for a single piece) and the pieces of the row.</returns>
    public static IReadOnlyList<(byte? BundleLevel, int Pieces)> SplitIntoRows(int pieces, bool hasBundles)
    {
        var rows = new List<(byte? BundleLevel, int Pieces)>();
        var remaining = Math.Max(0, pieces);
        if (hasBundles)
        {
            for (int level = MaximumBundleLevel; level >= 0; level--)
            {
                var bundlePieces = (level + 1) * PiecesPerBundleLevel;
                while (remaining >= bundlePieces)
                {
                    rows.Add(((byte)level, bundlePieces));
                    remaining -= bundlePieces;
                }
            }
        }

        for (var i = 0; i < remaining; i++)
        {
            rows.Add((null, 1));
        }

        return rows;
    }

    /// <summary>
    /// Gets the bit of a character class for <see cref="MarketListing.ClassMask"/>.
    /// </summary>
    /// <param name="classNumber">The number of the character class.</param>
    /// <returns>The bit.</returns>
    public static long GetClassBit(byte classNumber) => classNumber < 64 ? 1L << classNumber : 0;

    /// <summary>
    /// Copies the search data of the item to the listing.
    /// </summary>
    /// <param name="listing">The listing.</param>
    /// <param name="item">The item.</param>
    /// <param name="gameConfiguration">The game configuration.</param>
    public static void Describe(MarketListing listing, Item item, GameConfiguration gameConfiguration)
    {
        var definition = item.Definition ?? throw new ArgumentException("The item has no definition.", nameof(item));
        listing.ItemGroup = definition.Group;
        listing.ItemNumber = definition.Number;
        listing.ItemLevel = item.Level;
        listing.RequiredLevel = item.GetRequirements(gameConfiguration).FirstOrDefault(r => r.Attr == Stats.Level).Value;
        listing.ClassMask = definition.QualifiedCharacters.Count == gameConfiguration.CharacterClasses.Count
            ? 0
            : definition.QualifiedCharacters.Aggregate(0L, (mask, characterClass) => mask | GetClassBit(characterClass.Number));
        listing.IsExcellent = item.IsExcellent();
        listing.IsAncient = item.IsAncient();
        listing.HasSockets = item.SocketCount > 0;
        listing.HasLuck = item.ItemOptions.Any(o => o.ItemOption?.OptionType == ItemOptionTypes.Luck);
        listing.HasSkill = item.HasSkill;
        var name = definition.Name.ValueInNeutralLanguage;
        listing.ItemName = name.Length > 64 ? name[..64] : name;
    }

    /// <summary>
    /// Determines whether the item can be listed on the market.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <returns><c>true</c>, if the item can be listed.</returns>
    public static bool IsSellable(Item item)
    {
        return item.Definition is { IsTradable: true, IsPersonalStoreSellable: true }
               && !item.ItemOptions.Any(o => o.ItemOption?.OptionType == ItemOptionTypes.HarmonyOption);
    }
}
