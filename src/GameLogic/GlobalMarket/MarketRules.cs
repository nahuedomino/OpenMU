// <copyright file="MarketRules.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.GlobalMarket;

using System.Globalization;
using System.Text;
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
    /// The group of the price "item" which stands for W Coin, the account's WCoin C. Item groups are 0 to 15, and 0xFF is zen in the packets.
    /// </summary>
    public const byte WCoinGroup = Persistence.MarketListingQuery.WCoinPriceGroup;

    /// <summary>
    /// The name of W Coin in messages.
    /// </summary>
    public const string WCoinName = "W Coin";

    /// <summary>
    /// Gets the price "item" which stands for W Coin, the account's WCoin C.
    /// </summary>
    public static (byte Group, short Number) WCoin => (WCoinGroup, 0);

    /// <summary>
    /// Determines whether the currency is W Coin.
    /// </summary>
    /// <param name="currency">The group and number of the price item; <c>null</c> for zen.</param>
    /// <returns><c>true</c> for W Coin.</returns>
    public static bool IsWCoin((byte Group, short Number)? currency) => currency is { Group: WCoinGroup };

    /// <summary>
    /// Determines whether the currency is W Coin.
    /// </summary>
    /// <param name="group">The group of the price item; <c>null</c> for zen.</param>
    /// <returns><c>true</c> for W Coin.</returns>
    public static bool IsWCoin(byte? group) => group == WCoinGroup;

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
    /// Calculates the sales tax of a price in the currency, rounded down. W Coin prices have their own tax.
    /// </summary>
    /// <param name="configuration">The configuration.</param>
    /// <param name="price">The price.</param>
    /// <param name="currency">The group and number of the price item; <c>null</c> for zen.</param>
    /// <returns>The tax.</returns>
    public static int CalculateTax(GlobalMarketConfiguration configuration, int price, (byte Group, short Number)? currency)
    {
        if (!IsWCoin(currency))
        {
            return CalculateTax(configuration, price);
        }

        var percent = Math.Clamp(configuration.WCoinSalesTaxPercent, 0, 100);
        return (int)((long)price * percent / 100);
    }

    /// <summary>
    /// Calculates what the seller receives of a price in the currency.
    /// </summary>
    /// <param name="configuration">The configuration.</param>
    /// <param name="price">The price.</param>
    /// <param name="currency">The group and number of the price item; <c>null</c> for zen.</param>
    /// <returns>The price without the tax.</returns>
    public static int CalculatePayout(GlobalMarketConfiguration configuration, int price, (byte Group, short Number)? currency)
    {
        return price - CalculateTax(configuration, price, currency);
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
        if (IsWCoin(priceItem))
        {
            if (!configuration.IsWCoinAllowed)
            {
                return MarketResult.CurrencyNotAllowed;
            }

            return price >= Math.Max(1, configuration.MinimumWCoinPrice) && price <= configuration.MaximumWCoinPrice ? MarketResult.Success : MarketResult.InvalidPrice;
        }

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
    /// Determines whether a price of up to two parts is allowed, and returns the reason if not.
    /// The parts must be different currencies, e.g. 1 Jewel of Bless + 1 Jewel of Soul, or 1 Jewel of Chaos + 5,000,000 zen.
    /// </summary>
    /// <param name="configuration">The configuration.</param>
    /// <param name="price">The first part.</param>
    /// <param name="priceItem">The group and number of the price item of the first part; <c>null</c> for zen.</param>
    /// <param name="secondPrice">The second part; 0 if the price has one part.</param>
    /// <param name="secondPriceItem">The group and number of the price item of the second part; <c>null</c> for zen.</param>
    /// <param name="maximumZen">The maximum zen, which a character can carry.</param>
    /// <returns><see cref="MarketResult.Success"/>, if the price is allowed.</returns>
    public static MarketResult CheckPrice(GlobalMarketConfiguration configuration, int price, (byte Group, short Number)? priceItem, int secondPrice, (byte Group, short Number)? secondPriceItem, int maximumZen)
    {
        var first = CheckPrice(configuration, price, priceItem, maximumZen);
        if (first != MarketResult.Success || secondPrice == 0)
        {
            return first;
        }

        var second = CheckPrice(configuration, secondPrice, secondPriceItem, maximumZen);
        if (second != MarketResult.Success)
        {
            return second;
        }

        return priceItem == secondPriceItem ? MarketResult.InvalidPrice : MarketResult.Success;
    }

    /// <summary>
    /// Puts the parts of a price in the stored order: a price item part first, a zen part second.
    /// A second part with an amount of 0 is no part; its currency is dropped.
    /// </summary>
    /// <param name="price">The first part.</param>
    /// <param name="priceItem">The price item of the first part; <c>null</c> for zen.</param>
    /// <param name="secondPrice">The second part; 0 for none.</param>
    /// <param name="secondPriceItem">The price item of the second part; <c>null</c> for zen.</param>
    /// <returns>The parts in the stored order.</returns>
    public static (int Price, (byte Group, short Number)? PriceItem, int SecondPrice, (byte Group, short Number)? SecondPriceItem) NormalizePrice(
        int price, (byte Group, short Number)? priceItem, int secondPrice, (byte Group, short Number)? secondPriceItem)
    {
        if (secondPrice == 0)
        {
            return (price, priceItem, 0, null);
        }

        return priceItem is null && secondPriceItem is not null
            ? (secondPrice, secondPriceItem, price, null)
            : (price, priceItem, secondPrice, secondPriceItem);
    }

    /// <summary>
    /// Calculates the listing fee in zen of a price of up to two parts: a percentage of the zen part, at least the minimum fee.
    /// </summary>
    /// <param name="configuration">The configuration.</param>
    /// <param name="price">The first part.</param>
    /// <param name="priceItem">The price item of the first part; <c>null</c> for zen.</param>
    /// <param name="secondPrice">The second part; 0 for none.</param>
    /// <param name="secondPriceItem">The price item of the second part; <c>null</c> for zen.</param>
    /// <returns>The fee.</returns>
    public static int CalculateListingFee(GlobalMarketConfiguration configuration, int price, (byte Group, short Number)? priceItem, int secondPrice, (byte Group, short Number)? secondPriceItem)
    {
        if (priceItem is null)
        {
            return CalculateListingFee(configuration, price, true);
        }

        return secondPrice > 0 && secondPriceItem is null
            ? CalculateListingFee(configuration, secondPrice, true)
            : CalculateListingFee(configuration, price, false);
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
        => IsSellableCore(item);

    /// <summary>
    /// Gets the short item description of a market announcement, like players write it: "Exc Legendary Armor +13+S+L+16"
    /// (excellent or ancient, name, level, skill, luck and the additional option's value, 4 per option level).
    /// </summary>
    /// <param name="item">The item.</param>
    /// <returns>The description.</returns>
    public static string DescribeShort(Item item)
    {
        var text = new StringBuilder();
        if (item.IsAncient())
        {
            text.Append("Anc ");
        }
        else if (item.IsExcellent())
        {
            text.Append("Exc ");
        }

        text.Append(item.Definition?.Name.ValueInNeutralLanguage ?? "?");
        if (item.Level > 0)
        {
            text.Append(CultureInfo.InvariantCulture, $" +{item.Level}");
        }

        var separator = item.Level > 0 ? string.Empty : " ";
        if (item.HasSkill)
        {
            text.Append(separator).Append("+S");
            separator = string.Empty;
        }

        if (item.ItemOptions.Any(o => o.ItemOption?.OptionType == ItemOptionTypes.Luck))
        {
            text.Append(separator).Append("+L");
            separator = string.Empty;
        }

        var optionLevel = item.ItemOptions.Where(o => o.ItemOption?.OptionType == ItemOptionTypes.Option).Select(o => o.Level).DefaultIfEmpty(0).Max();
        if (optionLevel > 0)
        {
            text.Append(separator).Append(CultureInfo.InvariantCulture, $"+{optionLevel * 4}");
        }

        return text.ToString();
    }

    /// <summary>
    /// Gets the /post text which announces a new listing, in the seller's language (Spanish or English).
    /// </summary>
    /// <param name="item">The item.</param>
    /// <param name="price">The price.</param>
    /// <param name="priceItemName">The name of the price item; <c>null</c> for zen.</param>
    /// <param name="culture">The seller's language.</param>
    /// <returns>The text, without "/post".</returns>
    public static string GetAnnouncement(Item item, int price, string? priceItemName, CultureInfo culture)
        => GetAnnouncement(item, FormatPrice(price, priceItemName, culture), culture);

    /// <summary>
    /// Gets the /post text which announces a new listing, in the seller's language (Spanish or English).
    /// </summary>
    /// <param name="item">The item.</param>
    /// <param name="priceText">The price, see <see cref="FormatPrice(long, string?, CultureInfo)"/>.</param>
    /// <param name="culture">The seller's language.</param>
    /// <returns>The text, without "/post".</returns>
    public static string GetAnnouncement(Item item, string priceText, CultureInfo culture)
    {
        var spanish = IsSpanish(culture);
        return spanish
            ? $"{DescribeShort(item)} agregado al Mercado Global ({priceText})"
            : $"{DescribeShort(item)} added to the Global Market ({priceText})";
    }

    /// <summary>
    /// Gets the system message for the seller when a listing was sold, in the seller's language.
    /// </summary>
    /// <param name="itemName">The item name.</param>
    /// <param name="price">The price.</param>
    /// <param name="payout">The payout after the tax.</param>
    /// <param name="priceItemName">The name of the price item; <c>null</c> for zen.</param>
    /// <param name="culture">The seller's language.</param>
    /// <returns>The message.</returns>
    public static string GetSoldMessage(string itemName, int price, int payout, string? priceItemName, CultureInfo culture)
        => GetSoldMessage(itemName, FormatPrice(price, priceItemName, culture), FormatPrice(payout, priceItemName, culture), culture);

    /// <summary>
    /// Gets the system message for the seller when a listing was sold, in the seller's language.
    /// </summary>
    /// <param name="itemName">The item name.</param>
    /// <param name="priceText">The price, see <see cref="FormatPrice(long, string?, long, string?, CultureInfo)"/>.</param>
    /// <param name="payoutText">The payout after the tax, formatted the same way.</param>
    /// <param name="culture">The seller's language.</param>
    /// <returns>The message.</returns>
    public static string GetSoldMessage(string itemName, string priceText, string payoutText, CultureInfo culture)
    {
        return IsSpanish(culture)
            ? $"Mercado Global: se vendió tu {itemName} por {priceText}. Cobra {payoutText} con Julia, la encargada del mercado."
            : $"Global Market: your {itemName} was sold for {priceText}. Collect {payoutText} from Julia, the market clerk.";
    }

    /// <summary>
    /// Gets the system message after entering the game, when sales wait to be collected.
    /// </summary>
    /// <param name="sales">The number of sales which weren't collected.</param>
    /// <param name="culture">The player's language.</param>
    /// <returns>The message.</returns>
    public static string GetUncollectedSalesMessage(int sales, CultureInfo culture)
    {
        if (IsSpanish(culture))
        {
            return sales == 1
                ? "Mercado Global: vendiste 1 objeto. Cóbralo con Julia, la encargada del mercado."
                : $"Mercado Global: vendiste {sales} objetos. Cóbralos con Julia, la encargada del mercado.";
        }

        return sales == 1
            ? "Global Market: you sold 1 item. Collect the payment from Julia, the market clerk."
            : $"Global Market: you sold {sales} items. Collect the payments from Julia, the market clerk.";
    }

    /// <summary>
    /// Gets the system message after entering the game, when bought items wait to be collected.
    /// </summary>
    /// <param name="items">The number of bought items which weren't collected.</param>
    /// <param name="culture">The player's language.</param>
    /// <returns>The message.</returns>
    public static string GetWaitingPurchasesMessage(int items, CultureInfo culture)
    {
        if (IsSpanish(culture))
        {
            return items == 1
                ? "Mercado Global: tienes 1 objeto comprado para retirar con Julia, la encargada del mercado."
                : $"Mercado Global: tienes {items} objetos comprados para retirar con Julia, la encargada del mercado.";
        }

        return items == 1
            ? "Global Market: 1 bought item waits for you at Julia, the market clerk."
            : $"Global Market: {items} bought items wait for you at Julia, the market clerk.";
    }

    /// <summary>
    /// Formats a price of up to two parts, e.g. "1 Jewel of Bless + 1 Jewel of Soul" or "1 Jewel of Chaos + 5.000.000 zen".
    /// </summary>
    /// <param name="amount">The first part.</param>
    /// <param name="priceItemName">The name of the price item of the first part; <c>null</c> for zen.</param>
    /// <param name="secondAmount">The second part; 0 for none.</param>
    /// <param name="secondPriceItemName">The name of the price item of the second part; <c>null</c> for zen.</param>
    /// <param name="culture">The language.</param>
    /// <returns>The text.</returns>
    public static string FormatPrice(long amount, string? priceItemName, long secondAmount, string? secondPriceItemName, CultureInfo culture)
    {
        var text = FormatPrice(amount, priceItemName, culture);
        return secondAmount > 0 ? $"{text} + {FormatPrice(secondAmount, secondPriceItemName, culture)}" : text;
    }

    /// <summary>
    /// Formats a price, e.g. "1,000 Jewel of Bless" or "1.500.000 zen".
    /// </summary>
    /// <param name="amount">The amount.</param>
    /// <param name="priceItemName">The name of the price item; <c>null</c> for zen.</param>
    /// <param name="culture">The language.</param>
    /// <returns>The text.</returns>
    public static string FormatPrice(long amount, string? priceItemName, CultureInfo culture)
    {
        var text = amount.ToString("N0", IsSpanish(culture) ? CultureInfo.GetCultureInfo("es-AR") : CultureInfo.InvariantCulture);
        return $"{text} {priceItemName ?? "zen"}";
    }

    private static bool IsSpanish(CultureInfo culture) => culture.TwoLetterISOLanguageName == "es";

    private static bool IsSellableCore(Item item)
    {
        return item.Definition is { IsTradable: true, IsPersonalStoreSellable: true }
               && !item.ItemOptions.Any(o => o.ItemOption?.OptionType == ItemOptionTypes.HarmonyOption);
    }
}
