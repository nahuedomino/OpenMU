// <copyright file="GlobalMarketPackets.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameServer.MessageHandler.MuVolta;

using System.Buffers.Binary;
using System.Text;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic.GlobalMarket;
using MUnique.OpenMU.Persistence;

/// <summary>
/// The packets of the global market of MU Volta. All numbers are little endian.
/// </summary>
/// <remarks>
/// Client to server: C1 FB, sub codes <see cref="RequestOpen"/> to <see cref="RequestCollect"/>.
/// Server to client: C2 FA (the MU Volta code), sub codes <see cref="ResponseOpen"/> to <see cref="ResponseSold"/>.
/// A listing row: id (16), price (4), price item group (1, 0xFF = zen), price item number (2), minutes left (4),
/// seller name (10, zero padded), item length (1), item (as the client receives items).
/// A price has up to two parts: the second part of each row (price 4, group 1, number 2; price 0 = none) follows the
/// rows of a page or of the own listings, see <see cref="AddSecondPrices"/>.
/// </remarks>
public static class GlobalMarketPackets
{
    /// <summary>The code of the requests.</summary>
    public const byte RequestCode = 0xFB;

    /// <summary>The code of the responses.</summary>
    public const byte ResponseCode = 0xFA;

    /// <summary>Opens the market window from anywhere (browse and buy). No payload.</summary>
    public const byte RequestOpen = 0x01;

    /// <summary>Searches: page (2), sort (1), group mask (2), class (1, 0xFF = any), min required level (2), max required level (2, 0 = none), min item level (1), flags (1), currency (1: 0 any, 1 zen, 2 items, 3 W Coin), name length (1), name (ASCII).</summary>
    public const byte RequestBrowse = 0x02;

    /// <summary>Lists an item: inventory slot (1), price (4), price item group (1, 0xFF = zen), price item number (2),
    /// optional flags (1; 0x01 = announce it with /post), optional second part of the price: price (4, 0 = none),
    /// group (1, 0xFF = zen), number (2).</summary>
    public const byte RequestList = 0x03;

    /// <summary>Buys a listing: listing id (16), price (4), optional second part of the price (4). The item waits in the
    /// collection box of the buyer.</summary>
    public const byte RequestBuy = 0x04;

    /// <summary>Requests the own active listings. No payload.</summary>
    public const byte RequestOwnListings = 0x05;

    /// <summary>Cancels an own listing: listing id (16).</summary>
    public const byte RequestCancel = 0x06;

    /// <summary>Requests the collection box. No payload.</summary>
    public const byte RequestCollection = 0x07;

    /// <summary>Collects everything that fits. No payload.</summary>
    public const byte RequestCollect = 0x08;

    /// <summary>The language of the game client: two lowercase ASCII letters (ISO 639-1), e.g. "es". Not throttled.</summary>
    public const byte RequestClientLanguage = 0x10;

    /// <summary>Flag of the open response: the player talks to the clerk and can collect.</summary>
    public const byte OpenFlagAtClerk = 0x01;

    /// <summary>Flag of the open response: the player can list items here.</summary>
    public const byte OpenFlagCanList = 0x02;

    /// <summary>The window opens: at clerk (1), fee percent (1), minimum fee (4), tax percent (1), duration hours (2), maximum listings (1), price item count (1), price items (group 1, number 2), W Coin allowed (1), W Coin tax percent (1), minimum W Coin price (4), maximum W Coin price (4).</summary>
    public const byte ResponseOpen = 0x06;

    /// <summary>A page: page (2), total count (4), row count (1), rows, own marks (1 per row), second prices (7 per row).</summary>
    public const byte ResponsePage = 0x07;

    /// <summary>The own listings: row count (1), rows, second prices (7 per row).</summary>
    public const byte ResponseOwnListings = 0x08;

    /// <summary>The collection box: credit count (1), credits (group 1 (0xFF = zen), number 2, amount 8), returned count (1), returned (id 16, status 1 (cancelled, expired, or bought: an item which the player bought), item length 1, item).</summary>
    public const byte ResponseCollection = 0x09;

    /// <summary>The result of a request: result (1), see <see cref="MarketResult"/>.</summary>
    public const byte ResponseResult = 0x0A;

    /// <summary>An item of the player was sold: price (4), price item group (1), number (2), payout (4), item length (1), item,
    /// second part: price (4, 0 = none), group (1), number (2), payout (4).</summary>
    public const byte ResponseSold = 0x0B;

    /// <summary>The value of a group byte for zen.</summary>
    public const byte Zen = 0xFF;

    /// <summary>The maximum length of the name filter.</summary>
    public const int MaximumNameLength = 20;

    /// <summary>The length of the name fields.</summary>
    public const int NameLength = 10;

    private const int RowHeaderSize = 16 + 4 + 1 + 2 + 4 + NameLength + 1;

    /// <summary>
    /// The filter flags of a search.
    /// </summary>
    [Flags]
    public enum SearchFlags : byte
    {
        /// <summary>No flag.</summary>
        None = 0,

        /// <summary>Only excellent items.</summary>
        Excellent = 1,

        /// <summary>Only ancient items.</summary>
        Ancient = 2,

        /// <summary>Only items with sockets.</summary>
        Sockets = 4,

        /// <summary>Only items with luck.</summary>
        Luck = 8,

        /// <summary>Only items with a skill.</summary>
        Skill = 16,
    }

    /// <summary>
    /// Parses a search request (without header and sub code).
    /// </summary>
    /// <param name="payload">The payload.</param>
    /// <param name="query">The query, without status and paging.</param>
    /// <param name="page">The requested page.</param>
    /// <returns><c>true</c>, if the payload is valid.</returns>
    public static bool TryParseBrowse(ReadOnlySpan<byte> payload, out MarketListingQuery query, out int page)
    {
        query = new MarketListingQuery(MarketListingStatus.Active);
        page = 0;
        if (payload.Length < 14)
        {
            return false;
        }

        page = BinaryPrimitives.ReadUInt16LittleEndian(payload);
        var sort = payload[2];
        var groupMask = BinaryPrimitives.ReadUInt16LittleEndian(payload[3..]);
        var classNumber = payload[5];
        var minimumLevel = BinaryPrimitives.ReadUInt16LittleEndian(payload[6..]);
        var maximumLevel = BinaryPrimitives.ReadUInt16LittleEndian(payload[8..]);
        var minimumItemLevel = payload[10];
        var flags = (SearchFlags)payload[11];
        var currency = payload[12];
        var nameLength = Math.Min(payload[13], (byte)MaximumNameLength);
        if (payload.Length < 14 + nameLength)
        {
            return false;
        }

        var name = Encoding.ASCII.GetString(payload.Slice(14, nameLength)).Trim('\0').Trim();
        var groups = Enumerable.Range(0, 16).Where(g => (groupMask & (1 << g)) != 0).Select(g => (byte)g).ToList();
        query = query with
        {
            Sort = sort switch
            {
                1 => MarketListingSort.PriceAscending,
                2 => MarketListingSort.PriceDescending,
                _ => MarketListingSort.Newest,
            },
            ItemGroups = groupMask == 0 ? [] : groups,
            ClassBit = classNumber == 0xFF ? null : MarketRules.GetClassBit(classNumber),
            MinimumRequiredLevel = minimumLevel == 0 ? null : minimumLevel,
            MaximumRequiredLevel = maximumLevel == 0 ? null : maximumLevel,
            MinimumItemLevel = minimumItemLevel == 0 ? null : minimumItemLevel,
            OnlyExcellent = flags.HasFlag(SearchFlags.Excellent),
            OnlyAncient = flags.HasFlag(SearchFlags.Ancient),
            OnlySockets = flags.HasFlag(SearchFlags.Sockets),
            OnlyLuck = flags.HasFlag(SearchFlags.Luck),
            OnlySkill = flags.HasFlag(SearchFlags.Skill),
            NameContains = name.Length == 0 ? null : name,
            PriceKind = currency switch
            {
                1 => MarketPriceKind.Zen,
                2 => MarketPriceKind.Item,
                3 => MarketPriceKind.WCoin,
                _ => null,
            },
        };
        return true;
    }

    /// <summary>
    /// Writes the packet which opens the window.
    /// </summary>
    /// <param name="atClerk">If set to <c>true</c>, the player is at the clerk.</param>
    /// <param name="configuration">The configuration.</param>
    /// <returns>The packet.</returns>
    public static byte[] WriteOpen(bool atClerk, GlobalMarketConfiguration configuration)
    {
        var priceItems = MarketRules.ParsePriceItems(configuration).Take(byte.MaxValue).ToList();
        var body = new List<byte>
        {
            (byte)((atClerk ? OpenFlagAtClerk : 0) | (atClerk || !configuration.ListOnlyAtClerk ? OpenFlagCanList : 0)),
            (byte)Math.Clamp(configuration.ListingFeePercent, 0, 100),
        };
        AddInt32(body, configuration.MinimumListingFee);
        body.Add((byte)Math.Clamp(configuration.SalesTaxPercent, 0, 100));
        AddUInt16(body, (ushort)Math.Clamp(configuration.ListingDurationHours, 0, ushort.MaxValue));
        body.Add((byte)Math.Clamp(configuration.MaximumActiveListingsPerAccount, 0, byte.MaxValue));
        body.Add((byte)priceItems.Count);
        foreach (var (group, number) in priceItems)
        {
            body.Add(group);
            AddUInt16(body, (ushort)number);
        }

        // W Coin, after the price items, so that older clients don't read it.
        body.Add((byte)(configuration.IsWCoinAllowed ? 1 : 0));
        body.Add((byte)Math.Clamp(configuration.WCoinSalesTaxPercent, 0, 100));
        AddInt32(body, configuration.MinimumWCoinPrice);
        AddInt32(body, configuration.MaximumWCoinPrice);

        return Finish(ResponseOpen, body);
    }

    /// <summary>
    /// Writes a page of the search result.
    /// </summary>
    /// <param name="listings">The listings.</param>
    /// <param name="page">The page.</param>
    /// <param name="totalCount">The total count.</param>
    /// <param name="now">The current time (UTC).</param>
    /// <param name="viewerAccountId">The account of the player who sees the page: after the rows, one byte per row tells
    /// whether it's a listing of this account (1), which the player can't buy.</param>
    /// <returns>The packet.</returns>
    public static byte[] WritePage(IReadOnlyList<MarketListing> listings, int page, int totalCount, DateTime now, Guid? viewerAccountId = null)
    {
        var body = new List<byte>();
        AddUInt16(body, (ushort)Math.Clamp(page, 0, ushort.MaxValue));
        AddInt32(body, totalCount);
        AddRows(body, listings, now);
        foreach (var listing in listings.Take(byte.MaxValue))
        {
            body.Add((byte)(viewerAccountId is { } viewer && listing.SellerAccountId == viewer ? 1 : 0));
        }

        AddSecondPrices(body, listings);

        return Finish(ResponsePage, body);
    }

    /// <summary>
    /// Writes the own listings.
    /// </summary>
    /// <param name="listings">The listings.</param>
    /// <param name="now">The current time (UTC).</param>
    /// <returns>The packet.</returns>
    public static byte[] WriteOwnListings(IReadOnlyList<MarketListing> listings, DateTime now)
    {
        var body = new List<byte>();
        AddRows(body, listings, now);
        AddSecondPrices(body, listings);
        return Finish(ResponseOwnListings, body);
    }

    /// <summary>
    /// Writes the collection box.
    /// </summary>
    /// <param name="credits">The credits per currency.</param>
    /// <param name="returned">The returned listings.</param>
    /// <returns>The packet.</returns>
    public static byte[] WriteCollection(IReadOnlyList<(byte? Group, short? Number, long Amount)> credits, IReadOnlyList<MarketListing> returned, IReadOnlyList<MarketSale>? sales = null)
    {
        var body = new List<byte>();
        var creditRows = credits.Take(byte.MaxValue).ToList();
        body.Add((byte)creditRows.Count);
        foreach (var (group, number, amount) in creditRows)
        {
            body.Add(group ?? Zen);
            AddUInt16(body, (ushort)(number ?? 0));
            var buffer = new byte[8];
            BinaryPrimitives.WriteInt64LittleEndian(buffer, amount);
            body.AddRange(buffer);
        }

        // A C2 packet holds at most 65535 bytes; 100 items are far below.
        var returnedRows = returned.Take(100).ToList();
        body.Add((byte)returnedRows.Count);
        foreach (var listing in returnedRows)
        {
            body.AddRange(listing.Id.ToByteArray());
            body.Add((byte)listing.Status);
            AddItem(body, listing.ItemData);
        }

        // MU Volta: what was sold to whom, after the returned items (older clients stop reading before): a count,
        // then per sale the item, the buyer's name (10 bytes) and what is left to collect, per currency.
        var saleRows = (sales ?? []).Take(byte.MaxValue).ToList();
        body.Add((byte)saleRows.Count);
        foreach (var sale in saleRows)
        {
            AddItem(body, sale.ItemData);
            var name = new byte[NameLength];
            Encoding.ASCII.GetBytes(sale.BuyerCharacterName.AsSpan(0, Math.Min(NameLength, sale.BuyerCharacterName.Length)), name);
            body.AddRange(name);
            var amounts = sale.Amounts.Take(byte.MaxValue).ToList();
            body.Add((byte)amounts.Count);
            foreach (var (group, number, amount) in amounts)
            {
                body.Add(group ?? Zen);
                AddUInt16(body, (ushort)(number ?? 0));
                var buffer = new byte[8];
                BinaryPrimitives.WriteInt64LittleEndian(buffer, amount);
                body.AddRange(buffer);
            }
        }

        return Finish(ResponseCollection, body);
    }

    /// <summary>
    /// Writes the result of a request.
    /// </summary>
    /// <param name="result">The result.</param>
    /// <returns>The packet.</returns>
    public static byte[] WriteResult(MarketResult result)
    {
        return Finish(ResponseResult, [(byte)result]);
    }

    /// <summary>
    /// Writes the notice to a seller that an item was sold.
    /// </summary>
    /// <param name="listing">The listing.</param>
    /// <param name="payout">The payout.</param>
    /// <param name="secondPayout">The payout of the second part of the price.</param>
    /// <returns>The packet.</returns>
    public static byte[] WriteSold(MarketListing listing, int payout, int secondPayout = 0)
    {
        var body = new List<byte>();
        AddInt32(body, listing.Price);
        body.Add(listing.PriceItemGroup ?? Zen);
        AddUInt16(body, (ushort)(listing.PriceItemNumber ?? 0));
        AddInt32(body, payout);
        AddItem(body, listing.ItemData);
        AddSecondPrice(body, listing);
        AddInt32(body, listing.SecondPrice > 0 ? secondPayout : 0);
        return Finish(ResponseSold, body);
    }

    private static void AddRows(List<byte> body, IReadOnlyList<MarketListing> listings, DateTime now)
    {
        var rows = listings.Take(byte.MaxValue).ToList();
        body.Add((byte)rows.Count);
        foreach (var listing in rows)
        {
            var header = new byte[RowHeaderSize];
            var span = header.AsSpan();
            listing.Id.TryWriteBytes(span);
            BinaryPrimitives.WriteInt32LittleEndian(span[16..], listing.Price);
            span[20] = listing.PriceItemGroup ?? Zen;
            BinaryPrimitives.WriteUInt16LittleEndian(span[21..], (ushort)(listing.PriceItemNumber ?? 0));
            var minutesLeft = Math.Max(0, (long)Math.Ceiling((listing.ExpiresAt - now).TotalMinutes));
            BinaryPrimitives.WriteUInt32LittleEndian(span[23..], (uint)Math.Min(uint.MaxValue, minutesLeft));
            Encoding.ASCII.GetBytes(listing.SellerCharacterName.AsSpan(0, Math.Min(NameLength, listing.SellerCharacterName.Length)), span.Slice(27, NameLength));
            body.AddRange(header[..^1]);
            AddItem(body, listing.ItemData);
        }
    }

    /// <summary>
    /// Adds the second part of the price of each row (7 bytes per row), after the rows and their marks.
    /// </summary>
    private static void AddSecondPrices(List<byte> body, IReadOnlyList<MarketListing> listings)
    {
        foreach (var listing in listings.Take(byte.MaxValue))
        {
            AddSecondPrice(body, listing);
        }
    }

    private static void AddSecondPrice(List<byte> body, MarketListing listing)
    {
        var hasSecond = listing.SecondPrice > 0;
        AddInt32(body, hasSecond ? listing.SecondPrice : 0);
        body.Add(hasSecond ? listing.SecondPriceItemGroup ?? Zen : Zen);
        AddUInt16(body, (ushort)(hasSecond ? listing.SecondPriceItemNumber ?? 0 : 0));
    }

    private static void AddItem(List<byte> body, byte[] itemData)
    {
        var length = Math.Min(itemData.Length, byte.MaxValue);
        body.Add((byte)length);
        body.AddRange(itemData.AsSpan(0, length).ToArray());
    }

    private static void AddInt32(List<byte> body, int value)
    {
        var buffer = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(buffer, value);
        body.AddRange(buffer);
    }

    private static void AddUInt16(List<byte> body, ushort value)
    {
        var buffer = new byte[2];
        BinaryPrimitives.WriteUInt16LittleEndian(buffer, value);
        body.AddRange(buffer);
    }

    private static byte[] Finish(byte subCode, IReadOnlyList<byte> body)
    {
        var length = 5 + body.Count;
        var packet = new byte[length];
        packet[0] = 0xC2;
        BinaryPrimitives.WriteUInt16BigEndian(packet.AsSpan(1), (ushort)length);
        packet[3] = ResponseCode;
        packet[4] = subCode;
        for (var i = 0; i < body.Count; i++)
        {
            packet[5 + i] = body[i];
        }

        return packet;
    }
}
