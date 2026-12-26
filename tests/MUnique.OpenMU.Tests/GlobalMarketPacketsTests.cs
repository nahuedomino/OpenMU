// <copyright file="GlobalMarketPacketsTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using System.Buffers.Binary;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic.GlobalMarket;
using MUnique.OpenMU.GameServer.MessageHandler.MuVolta;
using MUnique.OpenMU.Persistence;

/// <summary>
/// Tests the packets of the global market of MU Volta.
/// </summary>
[TestFixture]
public class GlobalMarketPacketsTests
{
    /// <summary>
    /// A search request with all filters.
    /// </summary>
    [Test]
    public void ParseBrowse()
    {
        byte[] payload = [3, 0, 1, 0b0000_0001, 0b0100_0000, 2, 10, 0, 200, 0, 9, 1 | 8, 1, 4, (byte)'k', (byte)'r', (byte)'i', (byte)'s'];

        Assert.That(GlobalMarketPackets.TryParseBrowse(payload, out var query, out var page), Is.True);
        Assert.That(page, Is.EqualTo(3));
        Assert.That(query.Sort, Is.EqualTo(MarketListingSort.PriceAscending));
        Assert.That(query.ItemGroups, Is.EquivalentTo(new byte[] { 0, 14 }));
        Assert.That(query.ClassBit, Is.EqualTo(4));
        Assert.That(query.MinimumRequiredLevel, Is.EqualTo(10));
        Assert.That(query.MaximumRequiredLevel, Is.EqualTo(200));
        Assert.That(query.MinimumItemLevel, Is.EqualTo(9));
        Assert.That(query.OnlyExcellent, Is.True);
        Assert.That(query.OnlyLuck, Is.True);
        Assert.That(query.OnlyAncient, Is.False);
        Assert.That(query.PriceKind, Is.EqualTo(MarketPriceKind.Zen));
        Assert.That(query.NameContains, Is.EqualTo("kris"));
        Assert.That(query.Status, Is.EqualTo(MarketListingStatus.Active));
    }

    /// <summary>
    /// An empty search request means "everything".
    /// </summary>
    [Test]
    public void ParseBrowseWithoutFilters()
    {
        byte[] payload = [0, 0, 0, 0, 0, 0xFF, 0, 0, 0, 0, 0, 0, 0, 0];

        Assert.That(GlobalMarketPackets.TryParseBrowse(payload, out var query, out _), Is.True);
        Assert.That(query.ItemGroups, Is.Empty);
        Assert.That(query.ClassBit, Is.Null);
        Assert.That(query.MinimumRequiredLevel, Is.Null);
        Assert.That(query.MaximumRequiredLevel, Is.Null);
        Assert.That(query.NameContains, Is.Null);
        Assert.That(query.PriceKind, Is.Null);
        Assert.That(GlobalMarketPackets.TryParseBrowse(payload.AsSpan(0, 13), out _, out _), Is.False, "too short");
    }

    /// <summary>
    /// The layout of a page.
    /// </summary>
    [Test]
    public void WritePage()
    {
        var now = new DateTime(2026, 12, 20, 12, 0, 0, DateTimeKind.Utc);
        var listing = new Persistence.BasicModel.MarketListing
        {
            Id = Guid.NewGuid(),
            Price = 23,
            PriceItemGroup = 14,
            PriceItemNumber = 13,
            ExpiresAt = now.AddMinutes(90),
            SellerCharacterName = "Seller",
            ItemData = [1, 2, 3, 4, 5],
        };

        var viewer = Guid.NewGuid();
        listing.SellerAccountId = viewer;
        var packet = GlobalMarketPackets.WritePage([listing], 2, 41, now, viewer);

        Assert.That(packet[0], Is.EqualTo(0xC2));
        Assert.That(BinaryPrimitives.ReadUInt16BigEndian(packet.AsSpan(1)), Is.EqualTo(packet.Length));
        Assert.That(packet[3], Is.EqualTo(0xFA));
        Assert.That(packet[4], Is.EqualTo(GlobalMarketPackets.ResponsePage));
        Assert.That(BinaryPrimitives.ReadUInt16LittleEndian(packet.AsSpan(5)), Is.EqualTo(2));
        Assert.That(BinaryPrimitives.ReadInt32LittleEndian(packet.AsSpan(7)), Is.EqualTo(41));
        Assert.That(packet[11], Is.EqualTo(1));
        var row = packet.AsSpan(12);
        Assert.That(new Guid(row[..16]), Is.EqualTo(listing.Id));
        Assert.That(BinaryPrimitives.ReadInt32LittleEndian(row[16..]), Is.EqualTo(23));
        Assert.That(row[20], Is.EqualTo(14));
        Assert.That(BinaryPrimitives.ReadUInt16LittleEndian(row[21..]), Is.EqualTo(13));
        Assert.That(BinaryPrimitives.ReadUInt32LittleEndian(row[23..]), Is.EqualTo(90));
        Assert.That(System.Text.Encoding.ASCII.GetString(row.Slice(27, 10)).TrimEnd('\0'), Is.EqualTo("Seller"));
        Assert.That(row[37], Is.EqualTo(5));
        Assert.That(row[38..43].ToArray(), Is.EqualTo(new byte[] { 1, 2, 3, 4, 5 }));
        Assert.That(packet.Length, Is.EqualTo(12 + 38 + 5 + 1 + 7));
        Assert.That(packet[^8], Is.EqualTo(1), "own listing");
        Assert.That(GlobalMarketPackets.WritePage([listing], 2, 41, now, Guid.NewGuid())[^8], Is.EqualTo(0), "another account's listing");
        Assert.That(packet[^7..].ToArray(), Is.EqualTo(new byte[] { 0, 0, 0, 0, 0xFF, 0, 0 }), "no second part");

        listing.SecondPrice = 5_000_000;
        packet = GlobalMarketPackets.WritePage([listing], 2, 41, now, viewer);
        Assert.That(BinaryPrimitives.ReadInt32LittleEndian(packet.AsSpan(packet.Length - 7)), Is.EqualTo(5_000_000));
        Assert.That(packet[^3], Is.EqualTo(GlobalMarketPackets.Zen), "zen second part");

        var sold = GlobalMarketPackets.WriteSold(listing, 22, 4_750_000);
        Assert.That(sold.Length, Is.EqualTo(5 + 4 + 1 + 2 + 4 + 1 + 5 + 7 + 4));
        Assert.That(BinaryPrimitives.ReadInt32LittleEndian(sold.AsSpan(sold.Length - 11)), Is.EqualTo(5_000_000));
        Assert.That(BinaryPrimitives.ReadInt32LittleEndian(sold.AsSpan(sold.Length - 4)), Is.EqualTo(4_750_000));
    }

    /// <summary>
    /// The window packet carries the rules and the price items.
    /// </summary>
    [Test]
    public void WriteOpen()
    {
        var packet = GlobalMarketPackets.WriteOpen(true, new GlobalMarketConfiguration());

        Assert.That(packet[4], Is.EqualTo(GlobalMarketPackets.ResponseOpen));
        Assert.That(packet[5], Is.EqualTo(GlobalMarketPackets.OpenFlagAtClerk | GlobalMarketPackets.OpenFlagCanList), "at clerk, can list");
        Assert.That(GlobalMarketPackets.WriteOpen(false, new GlobalMarketConfiguration())[5], Is.EqualTo(GlobalMarketPackets.OpenFlagCanList), "anywhere: can list");
        Assert.That(GlobalMarketPackets.WriteOpen(false, new GlobalMarketConfiguration { ListOnlyAtClerk = true })[5], Is.EqualTo(0), "list only at the clerk");
        Assert.That(packet[6], Is.EqualTo(1), "fee percent");
        Assert.That(BinaryPrimitives.ReadInt32LittleEndian(packet.AsSpan(7)), Is.EqualTo(10_000));
        Assert.That(packet[11], Is.EqualTo(5), "tax percent");
        Assert.That(BinaryPrimitives.ReadUInt16LittleEndian(packet.AsSpan(12)), Is.EqualTo(72));
        Assert.That(packet[14], Is.EqualTo(10));
        Assert.That(packet[15], Is.EqualTo(5), "price items");
        var wCoin = 16 + (5 * 3);
        Assert.That(packet[wCoin], Is.EqualTo(0), "W Coin not allowed by default");
        Assert.That(packet[wCoin + 1], Is.EqualTo(10), "W Coin tax percent");
        Assert.That(BinaryPrimitives.ReadInt32LittleEndian(packet.AsSpan(wCoin + 2)), Is.EqualTo(10));
        Assert.That(BinaryPrimitives.ReadInt32LittleEndian(packet.AsSpan(wCoin + 6)), Is.EqualTo(100_000));
        Assert.That(packet.Length, Is.EqualTo(wCoin + 10));
        Assert.That(GlobalMarketPackets.WriteOpen(true, new GlobalMarketConfiguration { IsWCoinAllowed = true })[wCoin], Is.EqualTo(1));
    }

    /// <summary>
    /// The currency filter 3 searches W Coin prices.
    /// </summary>
    [Test]
    public void ParseBrowseWCoin()
    {
        byte[] payload = [0, 0, 0, 0, 0, 0xFF, 0, 0, 0, 0, 0, 0, 3, 0];

        Assert.That(GlobalMarketPackets.TryParseBrowse(payload, out var query, out _), Is.True);
        Assert.That(query.PriceKind, Is.EqualTo(MarketPriceKind.WCoin));
    }

    /// <summary>
    /// MU Volta: the collection lists the sales after the returned items.
    /// </summary>
    [Test]
    public void WriteCollectionWithSales()
    {
        var sale = new MarketSale([1, 2, 3], "Guru", [(null, null, 4_750_000), (14, 13, 3)]);
        var packet = GlobalMarketPackets.WriteCollection([(null, null, 4_750_000)], [], [sale]);

        // Credits: count 1, zen (FF, 0000, int64); returned: count 0; then the sales.
        var sales = packet.AsSpan(5 + 1 + 11 + 1);
        Assert.That(sales[0], Is.EqualTo(1), "sale count");
        Assert.That(sales[1..5].ToArray(), Is.EqualTo(new byte[] { 3, 1, 2, 3 }), "item");
        Assert.That(System.Text.Encoding.ASCII.GetString(sales[5..15]).TrimEnd('\0'), Is.EqualTo("Guru"));
        Assert.That(sales[15], Is.EqualTo(2), "amount count");
        Assert.That(sales[16], Is.EqualTo(GlobalMarketPackets.Zen));
        Assert.That(BinaryPrimitives.ReadInt64LittleEndian(sales[19..]), Is.EqualTo(4_750_000));
        Assert.That(sales[27], Is.EqualTo(14));
        Assert.That(BinaryPrimitives.ReadUInt16LittleEndian(sales[28..]), Is.EqualTo(13));
        Assert.That(BinaryPrimitives.ReadInt64LittleEndian(sales[30..]), Is.EqualTo(3));
        Assert.That(packet.Length, Is.EqualTo(5 + 1 + 11 + 1 + 1 + 4 + 10 + 1 + 22));
    }

    /// <summary>
    /// The result packet.
    /// </summary>
    [Test]
    public void WriteResult()
    {
        Assert.That(GlobalMarketPackets.WriteResult(MarketResult.PriceChanged), Is.EqualTo(new byte[] { 0xC2, 0, 6, 0xFA, 0x0A, 13 }));
    }
}
