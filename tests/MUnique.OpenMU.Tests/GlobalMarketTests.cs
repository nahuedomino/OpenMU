// <copyright file="GlobalMarketTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.GlobalMarket;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.Views;
using MUnique.OpenMU.GameLogic.Views.GlobalMarket;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.InMemory;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Tests the global market of MU Volta: listing, buying with zen and jewels, cancelling, collecting and expiring,
/// with the in-memory persistence.
/// </summary>
[TestFixture]
public class GlobalMarketTests
{
    private const short ClerkNumber = 547;

    private readonly GlobalMarketActions _actions = new();

    private GameContext _gameContext = null!;
    private GlobalMarketConfiguration _configuration = null!;
    private ItemDefinition _sword = null!;
    private ItemDefinition _bless = null!;
    private ItemDefinition _blessBundle = null!;

    /// <summary>
    /// Sets up a game context with the market enabled, a sword, Jewel of Bless and its bundle.
    /// </summary>
    [SetUp]
    public void SetUp()
    {
        var gameConfiguration = PlayerTestHelper.CreateGameConfiguration();
        gameConfiguration.MaximumInventoryMoney = 2_000_000_000;
        this._sword = CreateDefinition(0, 0, "Kris", 1, 2);
        this._bless = CreateDefinition(14, 13, "Jewel of Bless", 1, 1);
        this._blessBundle = CreateDefinition(12, 30, "Bless Bundle", 1, 1);
        gameConfiguration.Items.Add(this._sword);
        gameConfiguration.Items.Add(this._bless);
        gameConfiguration.Items.Add(this._blessBundle);
        var mix = new Persistence.BasicModel.JewelMix { SingleJewel = this._bless, MixedJewel = this._blessBundle };
        Mock.Get(gameConfiguration).Setup(c => c.JewelMixes).Returns(new List<JewelMix> { mix });

        var mapInitializer = new MapInitializer(gameConfiguration, new NullLogger<MapInitializer>(), NullDropGenerator.Instance, null);
        this._gameContext = new GameContext(gameConfiguration, new InMemoryPersistenceContextProvider(), mapInitializer, new NullLoggerFactory(), new PlugInManager(null, new NullLoggerFactory(), null, null), NullDropGenerator.Instance, new ConfigurationChangeMediator());
        mapInitializer.PlugInManager = this._gameContext.PlugInManager;
        mapInitializer.PathFinderPool = this._gameContext.PathFinderPool;
        this._configuration = new GlobalMarketConfiguration { ClerkNpcNumber = ClerkNumber };
        this._gameContext.FeaturePlugIns.AddPlugIn(new GlobalMarketFeaturePlugIn { Configuration = this._configuration }, true);
    }

    /// <summary>
    /// Fees, tax and payout.
    /// </summary>
    [Test]
    public void FeesAndTax()
    {
        var configuration = new GlobalMarketConfiguration();
        Assert.That(MarketRules.CalculateListingFee(configuration, 100_000, true), Is.EqualTo(10_000), "minimum fee");
        Assert.That(MarketRules.CalculateListingFee(configuration, 5_000_001, true), Is.EqualTo(50_001), "1 %, rounded up");
        Assert.That(MarketRules.CalculateListingFee(configuration, 20, false), Is.EqualTo(10_000), "item prices pay the minimum");
        Assert.That(MarketRules.CalculateTax(configuration, 1_000_019), Is.EqualTo(50_000), "5 %, rounded down");
        Assert.That(MarketRules.CalculatePayout(configuration, 1_000_019), Is.EqualTo(950_019));
        Assert.That(MarketRules.CalculatePayout(configuration, 19), Is.EqualTo(19), "the tax of 19 jewels rounds down to 0");
    }

    /// <summary>
    /// Price checks.
    /// </summary>
    [Test]
    public void PriceChecks()
    {
        var configuration = new GlobalMarketConfiguration();
        Assert.That(MarketRules.CheckPrice(configuration, 0, null, 2_000_000_000), Is.EqualTo(MarketResult.InvalidPrice));
        Assert.That(MarketRules.CheckPrice(configuration, 1_000, null, 2_000_000_000), Is.EqualTo(MarketResult.Success));
        Assert.That(MarketRules.CheckPrice(configuration, 2_000_000_001, null, 2_000_000_000), Is.EqualTo(MarketResult.InvalidPrice));
        Assert.That(MarketRules.CheckPrice(configuration, 10, (14, 13), 2_000_000_000), Is.EqualTo(MarketResult.Success));
        Assert.That(MarketRules.CheckPrice(configuration, 10_001, (14, 13), 2_000_000_000), Is.EqualTo(MarketResult.InvalidPrice));
        Assert.That(MarketRules.CheckPrice(configuration, 10, (14, 15), 2_000_000_000), Is.EqualTo(MarketResult.CurrencyNotAllowed), "Jewel of Chaos is 12/15");

        // Two parts: any two different currencies.
        Assert.That(MarketRules.CheckPrice(configuration, 1, (14, 13), 1, (14, 14), 2_000_000_000), Is.EqualTo(MarketResult.Success), "1 Bless + 1 Soul");
        Assert.That(MarketRules.CheckPrice(configuration, 1, (12, 15), 5_000_000, null, 2_000_000_000), Is.EqualTo(MarketResult.Success), "1 Chaos + zen");
        Assert.That(MarketRules.CheckPrice(configuration, 1, (14, 13), 2, (14, 13), 2_000_000_000), Is.EqualTo(MarketResult.InvalidPrice), "the same jewel twice");
        Assert.That(MarketRules.CheckPrice(configuration, 1_000, null, 2_000, null, 2_000_000_000), Is.EqualTo(MarketResult.InvalidPrice), "zen twice");
        Assert.That(MarketRules.CheckPrice(configuration, 1, (14, 13), 1, (14, 15), 2_000_000_000), Is.EqualTo(MarketResult.CurrencyNotAllowed), "second part not allowed");
        Assert.That(MarketRules.CheckPrice(configuration, 1, (14, 13), 0, (14, 13), 2_000_000_000), Is.EqualTo(MarketResult.Success), "no second part");
        Assert.That(MarketRules.NormalizePrice(5_000_000, null, 3, (14, 13)), Is.EqualTo((3, ((byte, short)?)(14, 13), 5_000_000, ((byte, short)?)null)), "jewel first, zen second");
        Assert.That(MarketRules.NormalizePrice(3, (14, 13), 0, (14, 14)), Is.EqualTo((3, ((byte, short)?)(14, 13), 0, ((byte, short)?)null)));
        Assert.That(MarketRules.CalculateListingFee(configuration, 3, (14, 13), 5_000_000, null), Is.EqualTo(50_000), "1 % of the zen part");
        Assert.That(MarketRules.CalculateListingFee(configuration, 3, (14, 13), 1, (14, 14)), Is.EqualTo(10_000), "no zen part: the minimum");
        Assert.That(MarketRules.FormatPrice(1, "Jewel of Chaos", 5_000_000, null, System.Globalization.CultureInfo.GetCultureInfo("es")), Is.EqualTo("1 Jewel of Chaos + 5.000.000 zen"));
    }

    /// <summary>
    /// W Coin prices: only when allowed, within their limits, with their own tax.
    /// </summary>
    [Test]
    public void WCoinPriceChecks()
    {
        var configuration = new GlobalMarketConfiguration();
        Assert.That(MarketRules.CheckPrice(configuration, 100, MarketRules.WCoin, 2_000_000_000), Is.EqualTo(MarketResult.CurrencyNotAllowed), "off by default");
        configuration.IsWCoinAllowed = true;
        Assert.That(MarketRules.CheckPrice(configuration, 100, MarketRules.WCoin, 2_000_000_000), Is.EqualTo(MarketResult.Success));
        Assert.That(MarketRules.CheckPrice(configuration, 9, MarketRules.WCoin, 2_000_000_000), Is.EqualTo(MarketResult.InvalidPrice), "below the minimum of 10");
        Assert.That(MarketRules.CheckPrice(configuration, 100_001, MarketRules.WCoin, 2_000_000_000), Is.EqualTo(MarketResult.InvalidPrice), "above the maximum");
        Assert.That(MarketRules.CheckPrice(configuration, 100, MarketRules.WCoin, 1_000_000, null, 2_000_000_000), Is.EqualTo(MarketResult.Success), "W Coin + zen");
        Assert.That(MarketRules.CalculateListingFee(configuration, 100, MarketRules.WCoin, 0, null), Is.EqualTo(10_000), "the minimum fee in zen");
        Assert.That(MarketRules.CalculatePayout(configuration, 1_009, MarketRules.WCoin), Is.EqualTo(909), "10 %, rounded down");
        Assert.That(MarketRules.CalculatePayout(configuration, 1_009, null), Is.EqualTo(959), "zen keeps 5 %");
    }

    /// <summary>
    /// Jewels are paid out in bundles of 30, 20 and 10 first.
    /// </summary>
    [Test]
    public void SplitIntoRows()
    {
        Assert.That(MarketRules.SplitIntoRows(67, true), Is.EqualTo(new (byte?, int)[] { (2, 30), (2, 30), (null, 1), (null, 1), (null, 1), (null, 1), (null, 1), (null, 1), (null, 1) }));
        Assert.That(MarketRules.SplitIntoRows(42, true), Is.EqualTo(new (byte?, int)[] { (2, 30), (0, 10), (null, 1), (null, 1) }));
        Assert.That(MarketRules.SplitIntoRows(3, false), Is.EqualTo(new (byte?, int)[] { (null, 1), (null, 1), (null, 1) }));
    }

    /// <summary>
    /// The configured price items.
    /// </summary>
    [Test]
    public void ParsePriceItems()
    {
        Assert.That(MarketRules.ParsePriceItems(new GlobalMarketConfiguration()), Is.EqualTo(new (byte, short)[] { (14, 13), (14, 14), (12, 15), (14, 16), (14, 22) }));
    }

    /// <summary>
    /// With <see cref="GlobalMarketConfiguration.ListOnlyAtClerk"/>, a listing needs the clerk.
    /// </summary>
    [Test]
    public async Task ListingNeedsTheClerkIfConfiguredAsync()
    {
        this._configuration.ListOnlyAtClerk = true;
        var seller = await this.CreatePlayerAsync("Seller", 1_000_000, atClerk: false).ConfigureAwait(false);
        var slot = await this.AddItemAsync(seller, this._sword).ConfigureAwait(false);

        var result = await this._actions.ListItemAsync(seller, slot, 500_000, null, [1, 2, 3]).ConfigureAwait(false);

        Assert.That(result, Is.EqualTo(MarketResult.NotAtClerk));
        Assert.That(seller.Inventory!.GetItem(slot), Is.Not.Null);
        Assert.That(seller.Money, Is.EqualTo(1_000_000));
    }

    /// <summary>
    /// By default, items are listed from anywhere; collecting still needs the clerk.
    /// </summary>
    [Test]
    public async Task ListingWorksAnywhereByDefaultAsync()
    {
        var seller = await this.CreatePlayerAsync("Seller", 1_000_000, atClerk: false).ConfigureAwait(false);
        var slot = await this.AddItemAsync(seller, this._sword).ConfigureAwait(false);

        var result = await this._actions.ListItemAsync(seller, slot, 500_000, null, [1, 2, 3]).ConfigureAwait(false);

        Assert.That(result, Is.EqualTo(MarketResult.Success));
        Assert.That(seller.Inventory!.GetItem(slot), Is.Null);
        Assert.That(await this._actions.CollectAsync(seller).ConfigureAwait(false), Is.EqualTo(MarketResult.NotAtClerk));
    }

    /// <summary>
    /// Listing takes the item and the fee; another player buys it with zen; the seller collects the payout.
    /// </summary>
    [Test]
    public async Task ListBuyAndCollectZenAsync()
    {
        var seller = await this.CreatePlayerAsync("Seller", 1_000_000).ConfigureAwait(false);
        var buyer = await this.CreatePlayerAsync("Buyer", 3_000_000).ConfigureAwait(false);
        var slot = await this.AddItemAsync(seller, this._sword).ConfigureAwait(false);
        var sword = seller.Inventory!.GetItem(slot)!;

        Assert.That(await this._actions.ListItemAsync(seller, slot, 2_000_000, null, [1, 2, 3]).ConfigureAwait(false), Is.EqualTo(MarketResult.Success));
        Assert.That(seller.Inventory.GetItem(slot), Is.Null);
        Assert.That(seller.Money, Is.EqualTo(1_000_000 - 20_000));

        var listing = (await this.SearchActiveAsync(buyer).ConfigureAwait(false)).Single();
        Assert.That(listing.SellerCharacterName, Is.EqualTo("Seller"));
        Assert.That(listing.ItemName, Is.EqualTo("Kris"));
        Assert.That(listing.ItemData, Is.EqualTo(new byte[] { 1, 2, 3 }));

        Assert.That(await this._actions.BuyAsync(buyer, listing.Id, 1_999_999).ConfigureAwait(false), Is.EqualTo(MarketResult.PriceChanged));
        Assert.That(await this._actions.BuyAsync(seller, listing.Id, 2_000_000).ConfigureAwait(false), Is.EqualTo(MarketResult.OwnListing));
        Assert.That(await this._actions.BuyAsync(buyer, listing.Id, 2_000_000).ConfigureAwait(false), Is.EqualTo(MarketResult.Success));
        Mock.Get(seller.ViewPlugIns.GetPlugIn<IShowMessagePlugIn>()!)
            .Verify(p => p.ShowMessageAsync("Global Market: your Kris was sold for 2,000,000 zen. Collect 1,900,000 zen from Julia, the market clerk.", MessageType.BlueNormal), Times.Once);
        GlobalMarketSalesNoticePlugIn.Delay = TimeSpan.Zero;
        await new GlobalMarketSalesNoticePlugIn().NotifyAsync(seller, seller.Account!.GetId()).ConfigureAwait(false);
        Mock.Get(seller.ViewPlugIns.GetPlugIn<IShowMessagePlugIn>()!)
            .Verify(p => p.ShowMessageAsync("Global Market: you sold 1 item. Collect the payment from Julia, the market clerk.", MessageType.BlueNormal), Times.Once);
        Assert.That(buyer.Money, Is.EqualTo(1_000_000));
        Assert.That(buyer.Inventory!.Items, Does.Not.Contain(sword), "the item waits in the collection box of the buyer");
        Assert.That(await this.SearchActiveAsync(buyer).ConfigureAwait(false), Is.Empty);
        Assert.That(await this._actions.BuyAsync(buyer, listing.Id, 2_000_000).ConfigureAwait(false), Is.EqualTo(MarketResult.ListingNotAvailable));
        await new GlobalMarketSalesNoticePlugIn().NotifyAsync(buyer, buyer.Account!.GetId()).ConfigureAwait(false);
        Mock.Get(buyer.ViewPlugIns.GetPlugIn<IShowMessagePlugIn>()!)
            .Verify(p => p.ShowMessageAsync("Global Market: 1 bought item waits for you at Julia, the market clerk.", MessageType.BlueNormal), Times.Once);

        var notAtClerk = await this.CreatePlayerAsync("Away", 0, atClerk: false).ConfigureAwait(false);
        Assert.That(await this._actions.CollectAsync(notAtClerk).ConfigureAwait(false), Is.EqualTo(MarketResult.NotAtClerk));
        Assert.That(await this._actions.CollectAsync(buyer).ConfigureAwait(false), Is.EqualTo(MarketResult.Success));
        Assert.That(buyer.Inventory.Items, Does.Contain(sword));
        Assert.That(await this._actions.CollectAsync(buyer).ConfigureAwait(false), Is.EqualTo(MarketResult.NothingToCollect));
        Assert.That(await buyer.PersistenceContext.CountMarketListingsAsync(new MarketListingQuery(MarketListingStatus.Sold) { BuyerAccountId = buyer.Account!.GetId() }).ConfigureAwait(false), Is.EqualTo(1));

        Assert.That(await this._actions.CollectAsync(seller).ConfigureAwait(false), Is.EqualTo(MarketResult.Success));
        Assert.That(seller.Money, Is.EqualTo(980_000 + 1_900_000));
        Assert.That(await this._actions.CollectAsync(seller).ConfigureAwait(false), Is.EqualTo(MarketResult.NothingToCollect));
        await new GlobalMarketSalesNoticePlugIn().NotifyAsync(seller, seller.Account!.GetId()).ConfigureAwait(false);
        Mock.Get(seller.ViewPlugIns.GetPlugIn<IShowMessagePlugIn>()!)
            .Verify(p => p.ShowMessageAsync(It.Is<string>(m => m.Contains("you sold")), MessageType.BlueNormal), Times.Once, "no notice once collected");
    }

    /// <summary>
    /// A purchase without enough zen changes nothing.
    /// </summary>
    [Test]
    public async Task NotEnoughZenAsync()
    {
        var seller = await this.CreatePlayerAsync("Seller", 1_000_000).ConfigureAwait(false);
        var buyer = await this.CreatePlayerAsync("Buyer", 100).ConfigureAwait(false);
        var slot = await this.AddItemAsync(seller, this._sword).ConfigureAwait(false);
        await this._actions.ListItemAsync(seller, slot, 2_000_000, null, []).ConfigureAwait(false);
        var listing = (await this.SearchActiveAsync(buyer).ConfigureAwait(false)).Single();

        Assert.That(await this._actions.BuyAsync(buyer, listing.Id, 2_000_000).ConfigureAwait(false), Is.EqualTo(MarketResult.NotEnoughZen));
        Assert.That(buyer.Money, Is.EqualTo(100));
        Assert.That(buyer.Inventory!.Items, Is.Empty);
        Assert.That(await this.SearchActiveAsync(buyer).ConfigureAwait(false), Has.Count.EqualTo(1));
    }

    /// <summary>
    /// A jewel price takes the jewels of the buyer; the seller collects bundles and singles.
    /// </summary>
    [Test]
    public async Task BuyWithJewelsAsync()
    {
        var seller = await this.CreatePlayerAsync("Seller", 1_000_000).ConfigureAwait(false);
        var buyer = await this.CreatePlayerAsync("Buyer", 0).ConfigureAwait(false);
        var slot = await this.AddItemAsync(seller, this._sword).ConfigureAwait(false);
        Assert.That(await this._actions.ListItemAsync(seller, slot, 23, (14, 13), []).ConfigureAwait(false), Is.EqualTo(MarketResult.Success));
        Assert.That(seller.Money, Is.EqualTo(1_000_000 - 10_000));
        for (var i = 0; i < 25; i++)
        {
            await this.AddItemAsync(buyer, this._bless).ConfigureAwait(false);
        }

        var listing = (await this.SearchActiveAsync(buyer).ConfigureAwait(false)).Single();
        Assert.That(await this._actions.BuyAsync(buyer, listing.Id, 23).ConfigureAwait(false), Is.EqualTo(MarketResult.Success));
        Assert.That(buyer.Inventory!.Items.Count(i => i.Definition == this._bless), Is.EqualTo(2));
        Assert.That(buyer.Inventory.Items.Count(i => i.Definition == this._sword), Is.EqualTo(0));
        Assert.That(await this._actions.CollectAsync(buyer).ConfigureAwait(false), Is.EqualTo(MarketResult.Success));
        Assert.That(buyer.Inventory.Items.Count(i => i.Definition == this._sword), Is.EqualTo(1));

        // 23 - 5 % (1.15, rounded down to 1) = 22 = one bundle of 20 and 2 singles.
        Assert.That(await this._actions.CollectAsync(seller).ConfigureAwait(false), Is.EqualTo(MarketResult.Success));
        Assert.That(seller.Inventory!.Items.Where(i => i.Definition == this._blessBundle).Select(i => i.Level), Is.EqualTo(new byte[] { 1 }));
        Assert.That(seller.Inventory.Items.Count(i => i.Definition == this._bless), Is.EqualTo(2));
    }

    /// <summary>
    /// Two buyers at the same time: one gets the item, the other one pays nothing.
    /// </summary>
    [Test]
    public async Task ConcurrentBuyersAsync()
    {
        var seller = await this.CreatePlayerAsync("Seller", 1_000_000).ConfigureAwait(false);
        var buyers = new List<Player>();
        for (var i = 0; i < 4; i++)
        {
            buyers.Add(await this.CreatePlayerAsync($"Buyer{i}", 5_000_000).ConfigureAwait(false));
        }

        var slot = await this.AddItemAsync(seller, this._sword).ConfigureAwait(false);
        await this._actions.ListItemAsync(seller, slot, 2_000_000, null, []).ConfigureAwait(false);
        var listing = (await this.SearchActiveAsync(seller).ConfigureAwait(false)).Single();

        var results = await Task.WhenAll(buyers.Select(b => Task.Run(() => this._actions.BuyAsync(b, listing.Id, 2_000_000).AsTask()))).ConfigureAwait(false);

        Assert.That(results.Count(r => r == MarketResult.Success), Is.EqualTo(1));
        Assert.That(results.Count(r => r == MarketResult.ListingNotAvailable), Is.EqualTo(3));
        Assert.That(buyers.Sum(b => (long)b.Money), Is.EqualTo((4 * 5_000_000L) - 2_000_000));
        Assert.That(buyers.Sum(b => b.Inventory!.Items.Count()), Is.EqualTo(0), "the item waits in a collection box");
        var collected = new List<MarketResult>();
        foreach (var b in buyers)
        {
            collected.Add(await this._actions.CollectAsync(b).ConfigureAwait(false));
        }

        Assert.That(collected.Count(r => r == MarketResult.Success), Is.EqualTo(1));
        Assert.That(buyers.Sum(b => b.Inventory!.Items.Count()), Is.EqualTo(1));
    }

    /// <summary>
    /// A price of two parts: the buyer pays both, or nothing; the seller collects both payouts.
    /// </summary>
    [Test]
    public async Task TwoCurrencyPriceAsync()
    {
        var seller = await this.CreatePlayerAsync("Seller", 1_000_000).ConfigureAwait(false);
        var buyer = await this.CreatePlayerAsync("Buyer", 4_000_000).ConfigureAwait(false);
        var slot = await this.AddItemAsync(seller, this._sword).ConfigureAwait(false);
        for (var i = 0; i < 5; i++)
        {
            await this.AddItemAsync(buyer, this._bless).ConfigureAwait(false);
        }

        // Zen first and the jewel second is stored as the jewel first and zen second.
        Assert.That(await this._actions.ListItemAsync(seller, slot, 5_000_000, null, [], secondPrice: 3, secondPriceItem: (14, 13)).ConfigureAwait(false), Is.EqualTo(MarketResult.Success));
        Assert.That(seller.Money, Is.EqualTo(1_000_000 - 50_000), "1 % of the zen part");
        var listing = (await this.SearchActiveAsync(buyer).ConfigureAwait(false)).Single();
        Assert.That((listing.Price, listing.PriceItemGroup, listing.SecondPrice, listing.SecondPriceItemGroup), Is.EqualTo((3, (byte?)14, 5_000_000, (byte?)null)));
        Assert.That(await this.SearchActiveAsync(buyer, onlyZen: false).ConfigureAwait(false), Has.Count.EqualTo(1), "found with the jewel prices");
        Assert.That(await this.SearchActiveAsync(buyer, onlyZen: true).ConfigureAwait(false), Is.Empty, "not a zen-only price");

        Assert.That(await this._actions.BuyAsync(buyer, listing.Id, 3).ConfigureAwait(false), Is.EqualTo(MarketResult.PriceChanged), "the client must show both parts");
        Assert.That(await this._actions.BuyAsync(buyer, listing.Id, 3, 5_000_000).ConfigureAwait(false), Is.EqualTo(MarketResult.NotEnoughZen));
        Assert.That(buyer.Inventory!.Items.Count(i => i.Definition == this._bless), Is.EqualTo(5), "no jewel taken when the zen is missing");
        Assert.That(buyer.Money, Is.EqualTo(4_000_000));

        buyer.Money = 6_000_000;
        Assert.That(await this._actions.BuyAsync(buyer, listing.Id, 3, 5_000_000).ConfigureAwait(false), Is.EqualTo(MarketResult.Success));
        Assert.That(buyer.Inventory.Items.Count(i => i.Definition == this._bless), Is.EqualTo(2));
        Assert.That(buyer.Money, Is.EqualTo(1_000_000));
        Mock.Get(seller.ViewPlugIns.GetPlugIn<IShowMessagePlugIn>()!)
            .Verify(p => p.ShowMessageAsync("Global Market: your Kris was sold for 3 Jewel of Bless + 5,000,000 zen. Collect 3 Jewel of Bless + 4,750,000 zen from Julia, the market clerk.", MessageType.BlueNormal), Times.Once);

        // MU Volta: the collection lists the sale with its buyer and both parts of the payment.
        IReadOnlyList<MarketSale>? sales = null;
        Mock.Get(seller.ViewPlugIns.GetPlugIn<IGlobalMarketViewPlugIn>()!)
            .Setup(p => p.ShowCollectionAsync(It.IsAny<IReadOnlyList<(byte? Group, short? Number, long Amount)>>(), It.IsAny<IReadOnlyList<MarketListing>>(), It.IsAny<IReadOnlyList<MarketSale>>()))
            .Callback<IReadOnlyList<(byte? Group, short? Number, long Amount)>, IReadOnlyList<MarketListing>, IReadOnlyList<MarketSale>>((_, _, s) => sales = s)
            .Returns(ValueTask.CompletedTask);
        await this._actions.ShowCollectionAsync(seller).ConfigureAwait(false);
        Assert.That(sales, Has.Count.EqualTo(1));
        Assert.That(sales![0].BuyerCharacterName, Is.EqualTo(buyer.SelectedCharacter!.Name));
        Assert.That(sales[0].ItemData, Is.EqualTo(listing.ItemData));
        Assert.That(sales[0].Amounts, Is.EquivalentTo(new (byte?, short?, long)[] { (null, null, 4_750_000), (this._bless.Group, this._bless.Number, 3) }));

        Assert.That(await this._actions.CollectAsync(seller).ConfigureAwait(false), Is.EqualTo(MarketResult.Success));
        Assert.That(seller.Money, Is.EqualTo(950_000 + 4_750_000));
        Assert.That(seller.Inventory!.Items.Count(i => i.Definition == this._bless), Is.EqualTo(3));
        Assert.That(await this._actions.CollectAsync(buyer).ConfigureAwait(false), Is.EqualTo(MarketResult.Success));
        Assert.That(buyer.Inventory.Items.Count(i => i.Definition == this._sword), Is.EqualTo(1));
    }

    /// <summary>
    /// A W Coin price takes the W Coin of the buyer's account; the seller collects 90 % into the account.
    /// </summary>
    [Test]
    public async Task BuyWithWCoinAsync()
    {
        var seller = await this.CreatePlayerAsync("Seller", 1_000_000).ConfigureAwait(false);
        var buyer = await this.CreatePlayerAsync("Buyer", 0).ConfigureAwait(false);
        var slot = await this.AddItemAsync(seller, this._sword).ConfigureAwait(false);
        Assert.That(await this._actions.ListItemAsync(seller, slot, 500, MarketRules.WCoin, []).ConfigureAwait(false), Is.EqualTo(MarketResult.CurrencyNotAllowed), "off by default");

        this._configuration.IsWCoinAllowed = true;
        Assert.That(await this._actions.ListItemAsync(seller, slot, 500, MarketRules.WCoin, []).ConfigureAwait(false), Is.EqualTo(MarketResult.Success));
        Assert.That(seller.Money, Is.EqualTo(1_000_000 - 10_000));
        var listing = (await this.SearchActiveAsync(buyer).ConfigureAwait(false)).Single();
        Assert.That(listing.PriceItemGroup, Is.EqualTo(MarketRules.WCoinGroup));
        var context = buyer.PersistenceContext;
        Assert.That(await context.CountMarketListingsAsync(new MarketListingQuery(MarketListingStatus.Active) { PriceKind = MarketPriceKind.WCoin }).ConfigureAwait(false), Is.EqualTo(1));
        Assert.That(await context.CountMarketListingsAsync(new MarketListingQuery(MarketListingStatus.Active) { PriceKind = MarketPriceKind.Item }).ConfigureAwait(false), Is.EqualTo(0), "W Coin isn't an item price");
        Assert.That(await context.CountMarketListingsAsync(new MarketListingQuery(MarketListingStatus.Active) { PriceKind = MarketPriceKind.Zen }).ConfigureAwait(false), Is.EqualTo(0));

        buyer.Account!.WCoinC = 499;
        Assert.That(await this._actions.BuyAsync(buyer, listing.Id, 500).ConfigureAwait(false), Is.EqualTo(MarketResult.NotEnoughWCoin));
        Assert.That(buyer.Account.WCoinC, Is.EqualTo(499));

        buyer.Account.WCoinC = 700;
        Assert.That(await this._actions.BuyAsync(buyer, listing.Id, 500).ConfigureAwait(false), Is.EqualTo(MarketResult.Success));
        Assert.That(buyer.Account.WCoinC, Is.EqualTo(200));
        Mock.Get(seller.ViewPlugIns.GetPlugIn<IShowMessagePlugIn>()!)
            .Verify(p => p.ShowMessageAsync("Global Market: your Kris was sold for 500 W Coin. Collect 450 W Coin from Julia, the market clerk.", MessageType.BlueNormal), Times.Once);

        seller.Account!.WCoinC = 30;
        Assert.That(await this._actions.CollectAsync(seller).ConfigureAwait(false), Is.EqualTo(MarketResult.Success));
        Assert.That(seller.Account.WCoinC, Is.EqualTo(480));
        Assert.That(seller.Money, Is.EqualTo(990_000), "no zen");
        Assert.That(seller.Inventory!.Items, Is.Empty, "no items");
        Assert.That(await this._actions.CollectAsync(seller).ConfigureAwait(false), Is.EqualTo(MarketResult.NothingToCollect));

        // Switched off later: open W Coin listings can't be bought anymore.
        var slot2 = await this.AddItemAsync(seller, this._sword).ConfigureAwait(false);
        Assert.That(await this._actions.ListItemAsync(seller, slot2, 100, MarketRules.WCoin, []).ConfigureAwait(false), Is.EqualTo(MarketResult.Success));
        this._configuration.IsWCoinAllowed = false;
        var second = (await this.SearchActiveAsync(buyer).ConfigureAwait(false)).Single();
        Assert.That(await this._actions.BuyAsync(buyer, second.Id, 100).ConfigureAwait(false), Is.EqualTo(MarketResult.CurrencyNotAllowed));
        Assert.That(buyer.Account.WCoinC, Is.EqualTo(200));
    }

    /// <summary>
    /// A cancelled listing returns the item to the collection box; only the seller can cancel it.
    /// </summary>
    [Test]
    public async Task CancelAndCollectAsync()
    {
        var seller = await this.CreatePlayerAsync("Seller", 1_000_000).ConfigureAwait(false);
        var other = await this.CreatePlayerAsync("Other", 1_000_000).ConfigureAwait(false);
        var slot = await this.AddItemAsync(seller, this._sword).ConfigureAwait(false);
        var sword = seller.Inventory!.GetItem(slot)!;
        await this._actions.ListItemAsync(seller, slot, 2_000_000, null, []).ConfigureAwait(false);
        var listing = (await this.SearchActiveAsync(seller).ConfigureAwait(false)).Single();

        Assert.That(await this._actions.CancelAsync(other, listing.Id).ConfigureAwait(false), Is.EqualTo(MarketResult.NotOwnListing));
        Assert.That(await this._actions.CancelAsync(seller, listing.Id).ConfigureAwait(false), Is.EqualTo(MarketResult.Success));
        Assert.That(await this._actions.BuyAsync(other, listing.Id, 2_000_000).ConfigureAwait(false), Is.EqualTo(MarketResult.ListingNotAvailable));

        await this._actions.ShowCollectionAsync(seller).ConfigureAwait(false);
        Mock.Get(seller.ViewPlugIns.GetPlugIn<IGlobalMarketViewPlugIn>()!)
            .Verify(p => p.ShowCollectionAsync(It.Is<IReadOnlyList<(byte? Group, short? Number, long Amount)>>(c => c.Count == 0), It.Is<IReadOnlyList<MarketListing>>(l => l.Count == 1), It.Is<IReadOnlyList<MarketSale>>(s => s.Count == 0)), Times.Once);

        Assert.That(await this._actions.CollectAsync(seller).ConfigureAwait(false), Is.EqualTo(MarketResult.Success));
        Assert.That(seller.Inventory.Items, Does.Contain(sword));
        Assert.That(seller.Money, Is.EqualTo(980_000), "the fee isn't returned");
        Assert.That(await this._actions.CollectAsync(seller).ConfigureAwait(false), Is.EqualTo(MarketResult.NothingToCollect));
    }

    /// <summary>
    /// Listings expire after their time and can't be bought anymore.
    /// </summary>
    [Test]
    public async Task ExpireAsync()
    {
        var seller = await this.CreatePlayerAsync("Seller", 1_000_000).ConfigureAwait(false);
        var buyer = await this.CreatePlayerAsync("Buyer", 5_000_000).ConfigureAwait(false);
        var slot = await this.AddItemAsync(seller, this._sword).ConfigureAwait(false);
        await this._actions.ListItemAsync(seller, slot, 2_000_000, null, []).ConfigureAwait(false);
        var listing = (await this.SearchActiveAsync(seller).ConfigureAwait(false)).Single();

        Assert.That(await this._actions.ExpireListingsAsync(this._gameContext, DateTime.UtcNow.AddHours(71)).ConfigureAwait(false), Is.EqualTo(0));
        Assert.That(await this._actions.ExpireListingsAsync(this._gameContext, DateTime.UtcNow.AddHours(73)).ConfigureAwait(false), Is.EqualTo(1));
        Assert.That(await this._actions.BuyAsync(buyer, listing.Id, 2_000_000).ConfigureAwait(false), Is.EqualTo(MarketResult.ListingNotAvailable));
        Assert.That(await this._actions.CollectAsync(seller).ConfigureAwait(false), Is.EqualTo(MarketResult.Success));
        Assert.That(seller.Inventory!.Items.Count(), Is.EqualTo(1));
    }

    /// <summary>
    /// At most the configured number of active listings per account.
    /// </summary>
    [Test]
    public async Task TooManyListingsAsync()
    {
        this._configuration.MaximumActiveListingsPerAccount = 2;
        var seller = await this.CreatePlayerAsync("Seller", 1_000_000).ConfigureAwait(false);
        for (var i = 0; i < 2; i++)
        {
            var s = await this.AddItemAsync(seller, this._sword).ConfigureAwait(false);
            Assert.That(await this._actions.ListItemAsync(seller, s, 1_000, null, []).ConfigureAwait(false), Is.EqualTo(MarketResult.Success));
        }

        var slot = await this.AddItemAsync(seller, this._sword).ConfigureAwait(false);
        Assert.That(await this._actions.ListItemAsync(seller, slot, 1_000, null, []).ConfigureAwait(false), Is.EqualTo(MarketResult.TooManyListings));
    }

    /// <summary>
    /// Items which can't be traded can't be listed.
    /// </summary>
    [Test]
    public async Task NotSellableAsync()
    {
        var seller = await this.CreatePlayerAsync("Seller", 1_000_000).ConfigureAwait(false);
        this._sword.IsTradable = false;
        var slot = await this.AddItemAsync(seller, this._sword).ConfigureAwait(false);
        Assert.That(await this._actions.ListItemAsync(seller, slot, 1_000, null, []).ConfigureAwait(false), Is.EqualTo(MarketResult.ItemNotSellable));
    }

    /// <summary>
    /// The search filter of the in-memory persistence: name, group and currency.
    /// </summary>
    [Test]
    public async Task SearchFilterAsync()
    {
        var seller = await this.CreatePlayerAsync("Seller", 1_000_000).ConfigureAwait(false);
        var s1 = await this.AddItemAsync(seller, this._sword).ConfigureAwait(false);
        await this._actions.ListItemAsync(seller, s1, 3_000, null, []).ConfigureAwait(false);
        var s2 = await this.AddItemAsync(seller, this._bless).ConfigureAwait(false);
        Assert.That(await this._actions.ListItemAsync(seller, s2, 5, (14, 13), []).ConfigureAwait(false), Is.EqualTo(MarketResult.Success));

        var context = seller.PersistenceContext;
        Assert.That(await context.CountMarketListingsAsync(new MarketListingQuery(MarketListingStatus.Active) { NameContains = "kri" }).ConfigureAwait(false), Is.EqualTo(1));
        Assert.That(await context.CountMarketListingsAsync(new MarketListingQuery(MarketListingStatus.Active) { ItemGroups = [14] }).ConfigureAwait(false), Is.EqualTo(1));
        Assert.That(await context.CountMarketListingsAsync(new MarketListingQuery(MarketListingStatus.Active) { PriceKind = MarketPriceKind.Item }).ConfigureAwait(false), Is.EqualTo(1));
        var sorted = await context.SearchMarketListingsAsync(new MarketListingQuery(MarketListingStatus.Active) { Sort = MarketListingSort.PriceAscending }).ConfigureAwait(false);
        Assert.That(sorted.Select(l => l.ItemName), Is.EqualTo(new[] { "Kris", "Jewel of Bless" }), "zen prices first");
    }

    private static ItemDefinition CreateDefinition(byte group, short number, string name, byte width, byte height)
    {
        return new Persistence.BasicModel.ItemDefinition
        {
            Group = group,
            Number = number,
            Name = name,
            Width = width,
            Height = height,
            Durability = 1,
            IsTradable = true,
            IsPersonalStoreSellable = true,
        };
    }

    private async ValueTask<IReadOnlyList<MarketListing>> SearchActiveAsync(Player player, bool? onlyZen = null)
    {
        return await player.PersistenceContext.SearchMarketListingsAsync(new MarketListingQuery(MarketListingStatus.Active) { PriceKind = onlyZen switch { true => MarketPriceKind.Zen, false => MarketPriceKind.Item, null => null } }).ConfigureAwait(false);
    }

    private async ValueTask<Player> CreatePlayerAsync(string name, int money, bool atClerk = true)
    {
        var player = await PlayerTestHelper.CreatePlayerAsync(this._gameContext).ConfigureAwait(false);
        var account = new Persistence.BasicModel.Account { Id = Guid.NewGuid(), LoginName = name };
        player.Account = account;
        player.SelectedCharacter!.Name = name;
        player.Attributes![Stats.Level] = 100;
        player.Money = money;
        if (atClerk)
        {
            player.OpenedNpc = new NonPlayerCharacter(null!, new MonsterDefinition { Number = ClerkNumber }, null!);
            await player.PlayerState.TryAdvanceToAsync(PlayerState.NpcDialogOpened).ConfigureAwait(false);
        }

        await this._gameContext.AddPlayerAsync(player).ConfigureAwait(false);
        return player;
    }

    /// <summary>
    /// The plugins (e.g. an audit log) get both payouts of a sale, and the collected W Coin.
    /// </summary>
    [Test]
    public async Task PlugInsGetWCoinAndSecondPayoutAsync()
    {
        var recorder = new RecordingMarketPlugIn();
        this._gameContext.PlugInManager.RegisterPlugInAtPlugInPoint<IGlobalMarketPlugIn>(recorder);
        this._configuration.IsWCoinAllowed = true;
        var seller = await this.CreatePlayerAsync("Seller", 1_000_000).ConfigureAwait(false);
        var buyer = await this.CreatePlayerAsync("Buyer", 0).ConfigureAwait(false);
        buyer.Account!.WCoinC = 1_000;
        await this.AddItemAsync(buyer, this._bless).ConfigureAwait(false);
        var slot = await this.AddItemAsync(seller, this._sword).ConfigureAwait(false);
        Assert.That(await this._actions.ListItemAsync(seller, slot, 1_000, MarketRules.WCoin, [], secondPrice: 1, secondPriceItem: (14, 13)).ConfigureAwait(false), Is.EqualTo(MarketResult.Success));
        var listing = (await this.SearchActiveAsync(buyer).ConfigureAwait(false)).Single();

        Assert.That(await this._actions.BuyAsync(buyer, listing.Id, 1_000, 1).ConfigureAwait(false), Is.EqualTo(MarketResult.Success));
        Assert.That(recorder.Payouts, Is.EqualTo(new[] { (900, 1) }));

        Assert.That(await this._actions.CollectAsync(seller).ConfigureAwait(false), Is.EqualTo(MarketResult.Success));
        Assert.That(recorder.Collections, Is.EqualTo(new[] { (0L, 900L, 1) }));
    }

    /// <summary>
    /// The sale messages in Spanish.
    /// </summary>
    [Test]
    public void SoldMessagesInSpanish()
    {
        var spanish = System.Globalization.CultureInfo.GetCultureInfo("es");
        Assert.That(
            MarketRules.GetSoldMessage("Kris", 1_000, 950, "Jewel of Bless", spanish),
            Is.EqualTo("Mercado Global: se vendió tu Kris por 1.000 Jewel of Bless. Cobra 950 Jewel of Bless con Julia, la encargada del mercado."));
        Assert.That(MarketRules.GetUncollectedSalesMessage(3, spanish), Is.EqualTo("Mercado Global: vendiste 3 objetos. Cóbralos con Julia, la encargada del mercado."));
    }

    /// <summary>
    /// The /post text of an announced listing, like players write items.
    /// </summary>
    [Test]
    public void AnnouncementText()
    {
        var item = new Persistence.BasicModel.Item { Definition = this._sword, Level = 13, HasSkill = true };
        Assert.That(MarketRules.DescribeShort(item), Is.EqualTo("Kris +13+S"));
        Assert.That(
            MarketRules.GetAnnouncement(item, 1_000, "Jewel of Bless", System.Globalization.CultureInfo.GetCultureInfo("en")),
            Is.EqualTo("Kris +13+S added to the Global Market (1,000 Jewel of Bless)"));
        Assert.That(
            MarketRules.GetAnnouncement(item, 1_500_000, null, System.Globalization.CultureInfo.GetCultureInfo("es")),
            Is.EqualTo("Kris +13+S agregado al Mercado Global (1.500.000 zen)"));
        Assert.That(MarketRules.DescribeShort(new Persistence.BasicModel.Item { Definition = this._sword }), Is.EqualTo("Kris"));
    }

    private async ValueTask<byte> AddItemAsync(Player player, ItemDefinition definition)
    {
        var item = player.PersistenceContext.CreateNew<Item>();
        item.Definition = definition;
        item.Durability = 1;
        var slot = player.Inventory!.CheckInvSpace(item) ?? throw new InvalidOperationException("inventory full");
        item.ItemSlot = slot;
        await player.Inventory.AddItemAsync(slot, item).ConfigureAwait(false);
        return slot;
    }

    [System.Runtime.InteropServices.Guid("0C9B5E17-3D42-4F6A-A8E1-7B2D94C60F35")]
    private sealed class RecordingMarketPlugIn : IGlobalMarketPlugIn
    {
        public List<(int First, int Second)> Payouts { get; } = [];

        public List<(long Zen, long WCoin, int Items)> Collections { get; } = [];

        public void ItemListed(Player seller, MarketListing listing, Item item)
        {
        }

        public void ItemBought(Player buyer, MarketListing listing, Item item, IReadOnlyList<Item> paymentItems, int payout, int secondPayout)
            => this.Payouts.Add((payout, secondPayout));

        public void ListingCancelled(Player seller, MarketListing listing)
        {
        }

        public void ListingExpired(MarketListing listing)
        {
        }

        public void Collected(Player player, long zen, long wCoin, IReadOnlyList<Item> items)
            => this.Collections.Add((zen, wCoin, items.Count));
    }
}
