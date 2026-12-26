// <copyright file="GlobalMarketActions.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.GlobalMarket;

using MUnique.OpenMU.GameLogic.PlugIns.ChatCommands;

using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic.CashShop;
using MUnique.OpenMU.GameLogic.PlayerShopCurrencies;
using MUnique.OpenMU.GameLogic.Views.GlobalMarket;
using MUnique.OpenMU.GameLogic.Views.Inventory;
using MUnique.OpenMU.Persistence;

/// <summary>
/// The actions of the global market.
/// </summary>
/// <remarks>
/// Each change runs on the persistence context of the acting player and is saved with one call, so the zen, the items and
/// the market rows of a change are saved together or not at all. A player never changes the inventory, vault or zen of
/// another player: the seller gets a <see cref="MarketCredit"/> per part of the price, which only the seller changes when
/// collecting it, and the bought item waits in the listing (<see cref="MarketListingStatus.Bought"/>) until the buyer collects it.
/// </remarks>
public class GlobalMarketActions
{
    /// <summary>
    /// MU Volta: the most sales listed in the collection.
    /// </summary>
    public const int MaximumCollectionSales = 50;

    private const string PostCommand = "/post";

    /// <summary>
    /// Opens the market window. Players at the clerk can also list and collect items.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <returns>The task.</returns>
    public async ValueTask OpenAsync(Player player)
    {
        if (GlobalMarketFeaturePlugIn.GetActiveConfiguration(player.GameContext) is not { } configuration)
        {
            await ShowResultAsync(player, MarketResult.Disabled).ConfigureAwait(false);
            return;
        }

        await player.InvokeViewPlugInAsync<IGlobalMarketViewPlugIn>(p => p.OpenAsync(IsAtClerk(player, configuration), configuration)).ConfigureAwait(false);
    }

    /// <summary>
    /// Shows a page of the listings which match the filter.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="filter">The filter; status and paging are set here.</param>
    /// <param name="page">The zero-based page.</param>
    /// <returns>The task.</returns>
    public async ValueTask BrowseAsync(Player player, MarketListingQuery filter, int page)
    {
        if (GlobalMarketFeaturePlugIn.GetActiveConfiguration(player.GameContext) is null)
        {
            await ShowResultAsync(player, MarketResult.Disabled).ConfigureAwait(false);
            return;
        }

        page = Math.Max(0, page);
        var query = filter with
        {
            Status = MarketListingStatus.Active,
            Skip = page * MarketRules.PageSize,
            Take = MarketRules.PageSize,
            SellerAccountId = null,
            ExpiresBefore = null,
        };
        var listings = (await player.PersistenceContext.SearchMarketListingsAsync(query).ConfigureAwait(false))
            .Where(listing => !MarketListingLocks.IsClaimed(listing.Id))
            .ToList();
        var count = await player.PersistenceContext.CountMarketListingsAsync(query).ConfigureAwait(false);
        await player.InvokeViewPlugInAsync<IGlobalMarketViewPlugIn>(p => p.ShowPageAsync(listings, page, count)).ConfigureAwait(false);
    }

    /// <summary>
    /// Shows the active listings of the account of the player.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <returns>The task.</returns>
    public async ValueTask ShowOwnListingsAsync(Player player)
    {
        if (GlobalMarketFeaturePlugIn.GetActiveConfiguration(player.GameContext) is not { } configuration || player.Account is not { } account)
        {
            await ShowResultAsync(player, MarketResult.Disabled).ConfigureAwait(false);
            return;
        }

        var listings = await player.PersistenceContext.SearchMarketListingsAsync(
            new MarketListingQuery(MarketListingStatus.Active, 0, Math.Max(1, configuration.MaximumActiveListingsPerAccount) * 2) { SellerAccountId = account.GetId() })
            .ConfigureAwait(false);
        await player.InvokeViewPlugInAsync<IGlobalMarketViewPlugIn>(p => p.ShowOwnListingsAsync(listings)).ConfigureAwait(false);
    }

    /// <summary>
    /// Lists an item of the inventory.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="inventorySlot">The inventory slot of the item.</param>
    /// <param name="price">The price.</param>
    /// <param name="priceItem">The group and number of the price item; <c>null</c> for zen.</param>
    /// <param name="itemData">The item as the client receives it, see <see cref="MarketListing.ItemData"/>.</param>
    /// <param name="announce">If set to <c>true</c>, the seller announces the listing with the /post chat command
    /// (MU Volta: limited like any /post).</param>
    /// <param name="secondPrice">The second part of the price; 0 if the price has one part.</param>
    /// <param name="secondPriceItem">The group and number of the price item of the second part; <c>null</c> for zen.</param>
    /// <returns>The result.</returns>
    public async ValueTask<MarketResult> ListItemAsync(Player player, byte inventorySlot, int price, (byte Group, short Number)? priceItem, byte[] itemData, bool announce = false, int secondPrice = 0, (byte Group, short Number)? secondPriceItem = null)
    {
        (price, priceItem, secondPrice, secondPriceItem) = MarketRules.NormalizePrice(price, priceItem, secondPrice, secondPriceItem);
        var announcement = announce && player.Inventory?.GetItem(inventorySlot) is { } item
            ? MarketRules.GetAnnouncement(item, MarketRules.FormatPrice(price, GetName(player.GameContext, priceItem), secondPrice, GetName(player.GameContext, secondPriceItem), player.Culture), player.Culture)
            : null;
        var result = await this.TryListItemAsync(player, inventorySlot, price, priceItem, secondPrice, secondPriceItem, itemData).ConfigureAwait(false);
        await ShowResultAsync(player, result).ConfigureAwait(false);
        if (result == MarketResult.Success)
        {
            await this.ShowOwnListingsAsync(player).ConfigureAwait(false);
            if (announcement is not null)
            {
                await AnnounceAsync(player, announcement).ConfigureAwait(false);
            }
        }

        return result;
    }

    /// <summary>
    /// Buys a listing.
    /// </summary>
    /// <param name="player">The buyer.</param>
    /// <param name="listingId">The listing identifier.</param>
    /// <param name="expectedPrice">The price which the client showed.</param>
    /// <param name="expectedSecondPrice">The second part of the price which the client showed; 0 for none.</param>
    /// <returns>The result. The item waits in the collection box of the buyer.</returns>
    public async ValueTask<MarketResult> BuyAsync(Player player, Guid listingId, int expectedPrice, int expectedSecondPrice = 0)
    {
        var result = await this.TryBuyAsync(player, listingId, expectedPrice, expectedSecondPrice).ConfigureAwait(false);
        await ShowResultAsync(player, result).ConfigureAwait(false);
        return result;
    }

    /// <summary>
    /// Cancels an active listing of the account of the player. The item waits in the collection box.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="listingId">The listing identifier.</param>
    /// <returns>The result.</returns>
    public async ValueTask<MarketResult> CancelAsync(Player player, Guid listingId)
    {
        var result = await this.TryCancelAsync(player, listingId).ConfigureAwait(false);
        await ShowResultAsync(player, result).ConfigureAwait(false);
        if (result == MarketResult.Success)
        {
            await this.ShowOwnListingsAsync(player).ConfigureAwait(false);
        }

        return result;
    }

    /// <summary>
    /// Shows the collection box of the account of the player.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <returns>The task.</returns>
    public async ValueTask ShowCollectionAsync(Player player)
    {
        if (GlobalMarketFeaturePlugIn.GetActiveConfiguration(player.GameContext) is null || player.Account is not { } account)
        {
            await ShowResultAsync(player, MarketResult.Disabled).ConfigureAwait(false);
            return;
        }

        var credits = await player.PersistenceContext.GetUncollectedMarketCreditsAsync(account.GetId()).ConfigureAwait(false);
        var sums = credits
            .GroupBy(c => (c.CurrencyItemGroup, c.CurrencyItemNumber))
            .Select(g => (g.Key.CurrencyItemGroup, g.Key.CurrencyItemNumber, g.Sum(c => (long)c.Amount)))
            .ToList();
        var sales = await GetSalesAsync(player, credits).ConfigureAwait(false);
        player.PersistenceContext.ForgetMarketEntities(credits);
        var returned = await GetReturnedListingsAsync(player, account.GetId()).ConfigureAwait(false);
        await player.InvokeViewPlugInAsync<IGlobalMarketViewPlugIn>(p => p.ShowCollectionAsync(sums, returned, sales)).ConfigureAwait(false);
    }

    /// <summary>
    /// Collects the payments and returned items, as far as the inventory and the zen limit allow.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <returns>The result.</returns>
    public async ValueTask<MarketResult> CollectAsync(Player player)
    {
        var result = await this.TryCollectAsync(player).ConfigureAwait(false);
        await ShowResultAsync(player, result).ConfigureAwait(false);
        await this.ShowCollectionAsync(player).ConfigureAwait(false);
        return result;
    }

    /// <summary>
    /// Expires the active listings whose time is over. The items wait in the collection boxes of the sellers.
    /// </summary>
    /// <param name="gameContext">The game context.</param>
    /// <param name="now">The current time (UTC).</param>
    /// <returns>The number of expired listings.</returns>
    public async ValueTask<int> ExpireListingsAsync(IGameContext gameContext, DateTime now)
    {
        if (GlobalMarketFeaturePlugIn.GetActiveConfiguration(gameContext) is null)
        {
            return 0;
        }

        using var context = gameContext.PersistenceContextProvider.CreateNewPlayerContext(gameContext.Configuration);
        var due = await context.SearchMarketListingsAsync(new MarketListingQuery(MarketListingStatus.Active, 0, 100) { ExpiresBefore = now }).ConfigureAwait(false);
        var expired = 0;
        foreach (var candidate in due)
        {
            using var l = await MarketListingLocks.LockAsync(candidate.Id).ConfigureAwait(false);
            if (MarketListingLocks.IsClaimed(candidate.Id))
            {
                continue;
            }

            var listing = await context.LoadMarketListingAsync(candidate.Id).ConfigureAwait(false);
            if (listing is not { Status: MarketListingStatus.Active } || listing.ExpiresAt > now)
            {
                continue;
            }

            listing.Status = MarketListingStatus.Expired;
            listing.ClosedAt = now;
            if (!await TrySaveAsync(context, gameContext, $"expiring listing {listing.Id}").ConfigureAwait(false))
            {
                break;
            }

            expired++;
            gameContext.PlugInManager.GetPlugInPoint<IGlobalMarketPlugIn>()?.ListingExpired(listing);
            context.ForgetMarketEntities([listing]);
        }

        return expired;
    }

    /// <summary>
    /// Determines whether the player talks to the market clerk.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="configuration">The configuration.</param>
    /// <returns><c>true</c>, if the player talks to the clerk.</returns>
    internal static bool IsAtClerk(Player player, GlobalMarketConfiguration configuration)
    {
        return player.PlayerState.CurrentState == PlayerState.NpcDialogOpened
               && player.OpenedNpc?.Definition.Number == configuration.ClerkNpcNumber;
    }

    /// <summary>
    /// Determines whether the state of the player allows to buy, i.e. the inventory isn't backed up by a trade or a crafting dialog.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="configuration">The configuration.</param>
    /// <returns><c>true</c>, if the player can buy.</returns>
    internal static bool CanTrade(Player player, GlobalMarketConfiguration configuration)
    {
        return (player.PlayerState.CurrentState.AllowsPersonalStoreTransactions() || IsAtClerk(player, configuration))
               && player.ShopStorage?.StoreOpen is not true;
    }

    /// <summary>
    /// Tells the seller about the sale: every character of the seller's account in this game server gets a system
    /// message in its language (and the market window its update). Sellers who aren't online get
    /// <see cref="MarketRules.GetUncollectedSalesMessage"/> when they enter the game.
    /// </summary>
    private static async ValueTask NotifySellerAsync(IGameContext gameContext, MarketListing listing, int payout, int secondPayout)
    {
        try
        {
            var priceItemName = GetName(gameContext, GetPriceItem(listing));
            var secondPriceItemName = GetName(gameContext, GetSecondPriceItem(listing));
            var players = await gameContext.GetPlayersAsync().ConfigureAwait(false);
            foreach (var seller in players.Where(p => p.Account is { } a && a.GetId() == listing.SellerAccountId && p.SelectedCharacter is not null && p.CurrentMap is not null))
            {
                var message = MarketRules.GetSoldMessage(
                    listing.ItemName,
                    MarketRules.FormatPrice(listing.Price, priceItemName, listing.SecondPrice, secondPriceItemName, seller.Culture),
                    MarketRules.FormatPrice(payout, priceItemName, secondPayout, secondPriceItemName, seller.Culture),
                    seller.Culture);
                await seller.ShowBlueMessageAsync(message).ConfigureAwait(false);
                await seller.InvokeViewPlugInAsync<IGlobalMarketViewPlugIn>(p => p.ShowSoldAsync(listing, payout, secondPayout)).ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            gameContext.LoggerFactory.CreateLogger<GlobalMarketActions>().LogError(ex, "Global market: telling the seller about listing {Listing} failed.", listing.Id);
        }
    }

    private static async ValueTask AnnounceAsync(Player player, string announcement)
    {
        try
        {
            // The configured /post command (MU Volta's costs zen and limits bursts) decides, like a typed /post.
            if (player.GameContext.PlugInManager.GetStrategy<IChatCommandPlugIn>(PostCommand) is { } post
                && player.SelectedCharacter?.CharacterStatus >= post.MinCharacterStatusRequirement)
            {
                await post.HandleCommandAsync(player, $"{PostCommand} {announcement}").ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            player.Logger.LogError(ex, "Global market: the announcement of a listing failed.");
        }
    }

    private static ValueTask ShowResultAsync(Player player, MarketResult result)
    {
        return player.InvokeViewPlugInAsync<IGlobalMarketViewPlugIn>(p => p.ShowResultAsync(result));
    }

    private static async ValueTask<bool> TrySaveAsync(IContext context, IGameContext gameContext, string what)
    {
        try
        {
            if (await context.SaveChangesAsync().ConfigureAwait(false))
            {
                return true;
            }

            gameContext.LoggerFactory.CreateLogger<GlobalMarketActions>().LogError("Global market: saving failed when {what}.", what);
        }
        catch (Exception ex)
        {
            gameContext.LoggerFactory.CreateLogger<GlobalMarketActions>().LogError(ex, "Global market: saving failed when {what}.", what);
        }

        return false;
    }

    /// <summary>
    /// MU Volta: the sales behind the waiting payments, so the collection can say what was sold to whom.
    /// A listing with a price in two currencies has two credits and is one sale.
    /// </summary>
    private static async ValueTask<IReadOnlyList<MarketSale>> GetSalesAsync(Player player, IReadOnlyList<MarketCredit> credits)
    {
        var sales = new List<MarketSale>();
        foreach (var sale in credits.GroupBy(c => c.ListingId).OrderBy(g => g.Min(c => c.CreatedAt)).Take(MaximumCollectionSales))
        {
            var listing = await player.PersistenceContext.LoadMarketListingAsync(sale.Key).ConfigureAwait(false);
            if (listing is null)
            {
                continue;
            }

            sales.Add(new MarketSale(
                listing.ItemData,
                listing.BuyerCharacterName ?? string.Empty,
                sale.Select(c => (c.CurrencyItemGroup, c.CurrencyItemNumber, (long)c.Amount)).ToList()));
            player.PersistenceContext.ForgetMarketEntities([listing]);
        }

        return sales;
    }

    private static async ValueTask<IReadOnlyList<MarketListing>> GetReturnedListingsAsync(Player player, Guid accountId)
    {
        var cancelled = await player.PersistenceContext.SearchMarketListingsAsync(new MarketListingQuery(MarketListingStatus.Cancelled, 0, 200) { SellerAccountId = accountId }).ConfigureAwait(false);
        var expired = await player.PersistenceContext.SearchMarketListingsAsync(new MarketListingQuery(MarketListingStatus.Expired, 0, 200) { SellerAccountId = accountId }).ConfigureAwait(false);
        var bought = await player.PersistenceContext.SearchMarketListingsAsync(new MarketListingQuery(MarketListingStatus.Bought, 0, 200) { BuyerAccountId = accountId }).ConfigureAwait(false);
        return cancelled.Concat(expired).Concat(bought).OrderBy(l => l.ClosedAt).ToList();
    }

    private static ItemDefinition? FindDefinition(IGameContext gameContext, byte group, short number)
    {
        return gameContext.Configuration.Items.FirstOrDefault(d => d.Group == group && d.Number == number);
    }

    private static string? GetName(IGameContext gameContext, (byte Group, short Number)? priceItem)
    {
        if (MarketRules.IsWCoin(priceItem))
        {
            return MarketRules.WCoinName;
        }

        return priceItem is { } p ? FindDefinition(gameContext, p.Group, p.Number)?.Name.ValueInNeutralLanguage : null;
    }

    private static (byte Group, short Number)? GetPriceItem(MarketListing listing)
    {
        return listing.PriceItemGroup is { } group ? (group, listing.PriceItemNumber ?? 0) : null;
    }

    private static (byte Group, short Number)? GetSecondPriceItem(MarketListing listing)
    {
        return listing.SecondPriceItemGroup is { } group ? (group, listing.SecondPriceItemNumber ?? 0) : null;
    }

    /// <summary>
    /// Gets the parts of the price of a listing: one, or two for a price like 1 Jewel of Bless + 1 Jewel of Soul.
    /// </summary>
    private static IReadOnlyList<(int Amount, (byte Group, short Number)? Item)> GetPriceParts(MarketListing listing)
    {
        return listing.SecondPrice > 0
            ? [(listing.Price, GetPriceItem(listing)), (listing.SecondPrice, GetSecondPriceItem(listing))]
            : [(listing.Price, GetPriceItem(listing))];
    }

    private async ValueTask<MarketResult> TryListItemAsync(Player player, byte inventorySlot, int price, (byte Group, short Number)? priceItem, int secondPrice, (byte Group, short Number)? secondPriceItem, byte[] itemData)
    {
        if (GlobalMarketFeaturePlugIn.GetActiveConfiguration(player.GameContext) is not { } configuration)
        {
            return MarketResult.Disabled;
        }

        if (configuration.ListOnlyAtClerk && !IsAtClerk(player, configuration))
        {
            return MarketResult.NotAtClerk;
        }

        if (!CanTrade(player, configuration) || player.Account is not { } account || player.SelectedCharacter is not { } character || player.Inventory is not { } inventory)
        {
            return MarketResult.Busy;
        }

        if (player.Level < configuration.MinimumCharacterLevel)
        {
            return MarketResult.CharacterLevelTooLow;
        }

        if (inventorySlot < InventoryConstants.EquippableSlotsCount
            || inventory.GetItem(inventorySlot) is not { } item
            || inventorySlot >= InventoryConstants.FirstStoreItemSlotIndex)
        {
            return MarketResult.ItemNotFound;
        }

        if (!MarketRules.IsSellable(item))
        {
            return MarketResult.ItemNotSellable;
        }

        var maximumZen = player.GameContext.Configuration.MaximumInventoryMoney;
        var priceCheck = MarketRules.CheckPrice(configuration, price, priceItem, secondPrice, secondPriceItem, maximumZen);
        if (priceCheck != MarketResult.Success)
        {
            return priceCheck;
        }

        if ((priceItem is { } currency && !MarketRules.IsWCoin(currency) && FindDefinition(player.GameContext, currency.Group, currency.Number) is null)
            || (secondPriceItem is { } secondCurrency && !MarketRules.IsWCoin(secondCurrency) && FindDefinition(player.GameContext, secondCurrency.Group, secondCurrency.Number) is null))
        {
            return MarketResult.CurrencyNotAllowed;
        }

        var activeCount = await player.PersistenceContext.CountMarketListingsAsync(
            new MarketListingQuery(MarketListingStatus.Active) { SellerAccountId = account.GetId() }).ConfigureAwait(false);
        if (activeCount >= configuration.MaximumActiveListingsPerAccount)
        {
            return MarketResult.TooManyListings;
        }

        var fee = MarketRules.CalculateListingFee(configuration, price, priceItem, secondPrice, secondPriceItem);
        if (player.Money < fee)
        {
            return MarketResult.NotEnoughZen;
        }

        var now = DateTime.UtcNow;
        MarketListing? listing = null;
        var saved = await player.RunPersistenceExclusiveAsync(async () =>
        {
            var context = player.PersistenceContext;
            listing = context.CreateNew<MarketListing>();
            listing.Storage = context.CreateNew<ItemStorage>();
            listing.SellerAccountId = account.GetId();
            listing.SellerCharacterName = character.Name;
            listing.Price = price;
            listing.PriceItemGroup = priceItem?.Group;
            listing.PriceItemNumber = priceItem?.Number;
            listing.SecondPrice = secondPrice;
            listing.SecondPriceItemGroup = secondPriceItem?.Group;
            listing.SecondPriceItemNumber = secondPriceItem?.Number;
            listing.FeePaid = fee;
            listing.ListedAt = now;
            listing.ExpiresAt = now.AddHours(Math.Max(1, configuration.ListingDurationHours));
            listing.Status = MarketListingStatus.Active;
            listing.ItemData = itemData;
            MarketRules.Describe(listing, item, player.GameContext.Configuration);

            player.TryRemoveMoney(fee);
            await inventory.RemoveItemAsync(item).ConfigureAwait(false);
            item.SetStorePrice(null);
            item.ItemSlot = 0;
            listing.Storage.Items.Add(item);

            if (await TrySaveAsync(context, player.GameContext, $"listing {item} of {player}").ConfigureAwait(false))
            {
                return true;
            }

            // Undo in memory, so that the next save of the player doesn't save the listing without its checks.
            listing.Storage.Items.Remove(item);
            item.ItemSlot = inventorySlot;
            await inventory.AddItemAsync(inventorySlot, item).ConfigureAwait(false);
            player.TryAddMoney(fee);
            await context.DeleteAsync(listing).ConfigureAwait(false);
            return false;
        }).ConfigureAwait(false);

        if (!saved || listing is null)
        {
            return MarketResult.Failed;
        }

        player.Logger.LogInformation("Global market: {player} listed {item} for {price} {currency} + {secondPrice} {secondCurrency} (listing {listing}, fee {fee}).", player, item, price, priceItem is { } c ? $"{c.Group}/{c.Number}" : "zen", secondPrice, secondPriceItem is { } c2 ? $"{c2.Group}/{c2.Number}" : "zen", listing.Id, fee);
        await player.InvokeViewPlugInAsync<IItemRemovedPlugIn>(p => p.RemoveItemAsync(inventorySlot)).ConfigureAwait(false);
        await player.InvokeViewPlugInAsync<IUpdateMoneyPlugIn>(p => p.UpdateMoneyAsync()).ConfigureAwait(false);
        player.GameContext.PlugInManager.GetPlugInPoint<IGlobalMarketPlugIn>()?.ItemListed(player, listing, item);
        player.PersistenceContext.ForgetMarketEntities([listing]);
        return MarketResult.Success;
    }

    private async ValueTask<MarketResult> TryBuyAsync(Player player, Guid listingId, int expectedPrice, int expectedSecondPrice)
    {
        if (GlobalMarketFeaturePlugIn.GetActiveConfiguration(player.GameContext) is not { } configuration)
        {
            return MarketResult.Disabled;
        }

        if (!CanTrade(player, configuration) || player.Account is not { } account || player.SelectedCharacter is not { } character || player.Inventory is null)
        {
            return MarketResult.Busy;
        }

        if (configuration.IsWCoinAllowed)
        {
            // Coins bought on the website wait as grants; apply them first, so that they can pay a W Coin price.
            await player.ApplyPendingCashShopCoinGrantsAsync().ConfigureAwait(false);
        }

        using var listingLock = await MarketListingLocks.LockAsync(listingId).ConfigureAwait(false);
        if (MarketListingLocks.IsClaimed(listingId))
        {
            return MarketResult.ListingNotAvailable;
        }

        var outcome = await player.RunPersistenceExclusiveAsync<(MarketResult Result, Purchase? Purchase)>(async () =>
        {
            var context = player.PersistenceContext;
            var listing = await context.LoadMarketListingAsync(listingId).ConfigureAwait(false);
            if (listing is null)
            {
                return (MarketResult.ListingNotAvailable, (Purchase?)null);
            }

            var check = this.CheckPurchase(player, account, listing, expectedPrice, expectedSecondPrice, DateTime.UtcNow);
            if (check != MarketResult.Success)
            {
                context.ForgetMarketEntities([listing]);
                return (check, null);
            }

            // The item stays in the storage of the listing until the buyer collects it at the clerk.
            var item = listing.Storage!.Items.First();
            var payment = await this.TryPayAsync(player, listing).ConfigureAwait(false);
            if (payment.Result != MarketResult.Success)
            {
                context.ForgetMarketEntities([listing]);
                return (payment.Result, null);
            }

            var now = DateTime.UtcNow;
            var payout = MarketRules.CalculatePayout(configuration, listing.Price, GetPriceItem(listing));
            var secondPayout = listing.SecondPrice > 0 ? MarketRules.CalculatePayout(configuration, listing.SecondPrice, GetSecondPriceItem(listing)) : 0;
            listing.Status = MarketListingStatus.Bought;
            listing.BuyerAccountId = account.GetId();
            listing.BuyerCharacterName = character.Name;
            listing.ClosedAt = now;

            var credits = new List<MarketCredit>();
            foreach (var (amount, currency) in new[] { (payout, GetPriceItem(listing)), (secondPayout, GetSecondPriceItem(listing)) })
            {
                if (amount <= 0)
                {
                    continue;
                }

                var credit = context.CreateNew<MarketCredit>();
                credit.AccountId = listing.SellerAccountId;
                credit.ListingId = listing.Id;
                credit.Amount = amount;
                credit.CurrencyItemGroup = currency?.Group;
                credit.CurrencyItemNumber = currency?.Number;
                credit.CreatedAt = now;
                credits.Add(credit);
            }

            // Not offered again, even if the save fails: then the changes are saved with the next save of the player.
            MarketListingLocks.Claim(listingId);
            foreach (var (paymentItem, _) in payment.PaymentItems)
            {
                await context.DeleteAsync(paymentItem).ConfigureAwait(false);
            }

            var saved = await TrySaveAsync(context, player.GameContext, $"buying listing {listing.Id} by {player}").ConfigureAwait(false);
            if (saved)
            {
                MarketListingLocks.Release(listingId);
                context.ForgetMarketEntities([listing, .. credits]);
            }

            return (MarketResult.Success, new Purchase(listing, item, payment.PaymentItems, payout, secondPayout, saved));
        }).ConfigureAwait(false);

        var (result, purchase) = outcome;
        if (purchase is null)
        {
            return result;
        }

        var (boughtListing, boughtItem, paymentItems, paidOut, secondPaidOut, isSaved) = purchase;
        player.Logger.Log(
            isSaved ? LogLevel.Information : LogLevel.Error,
            "Global market: {player} bought {item} of {seller} for {price} {currency} + {secondPrice} {secondCurrency} (listing {listing}, seller gets {payout} + {secondPayout}); saved: {saved}.",
            player,
            boughtItem,
            boughtListing.SellerCharacterName,
            boughtListing.Price,
            boughtListing.PriceItemGroup is { } g ? $"{g}/{boughtListing.PriceItemNumber}" : "zen",
            boughtListing.SecondPrice,
            boughtListing.SecondPriceItemGroup is { } g2 ? $"{g2}/{boughtListing.SecondPriceItemNumber}" : "zen",
            boughtListing.Id,
            paidOut,
            secondPaidOut,
            isSaved);
        foreach (var (_, slot) in paymentItems)
        {
            await player.InvokeViewPlugInAsync<IItemRemovedPlugIn>(p => p.RemoveItemAsync(slot)).ConfigureAwait(false);
        }

        await player.InvokeViewPlugInAsync<IUpdateMoneyPlugIn>(p => p.UpdateMoneyAsync()).ConfigureAwait(false);
        player.GameContext.PlugInManager.GetPlugInPoint<IGlobalMarketPlugIn>()?.ItemBought(player, boughtListing, boughtItem, paymentItems.Select(p => p.Item).ToList(), paidOut, secondPaidOut);

        await NotifySellerAsync(player.GameContext, boughtListing, paidOut, secondPaidOut).ConfigureAwait(false);

        return MarketResult.Success;
    }

    private MarketResult CheckPurchase(Player player, Account account, MarketListing listing, int expectedPrice, int expectedSecondPrice, DateTime now)
    {
        if (listing.Status != MarketListingStatus.Active || listing.ExpiresAt <= now || listing.Storage?.Items.Count != 1)
        {
            return MarketResult.ListingNotAvailable;
        }

        if (listing.SellerAccountId == account.GetId())
        {
            return MarketResult.OwnListing;
        }

        if (listing.Price != expectedPrice || listing.SecondPrice != expectedSecondPrice)
        {
            return MarketResult.PriceChanged;
        }

        if (GetPriceParts(listing).Any(part => part.Item is { } item && MarketRules.IsWCoin(item) && GlobalMarketFeaturePlugIn.GetActiveConfiguration(player.GameContext) is not { IsWCoinAllowed: true }))
        {
            return MarketResult.CurrencyNotAllowed;
        }

        if (GetPriceParts(listing).Any(part => part.Item is { } item && !MarketRules.IsWCoin(item) && FindDefinition(player.GameContext, item.Group, item.Number) is null))
        {
            return MarketResult.CurrencyNotAllowed;
        }

        return MarketResult.Success;
    }

    private async ValueTask<(MarketResult Result, IReadOnlyList<(Item Item, byte Slot)> PaymentItems)> TryPayAsync(Player player, MarketListing listing)
    {
        // Everything is checked before anything is taken, so a price of two parts is paid completely or not at all.
        var parts = GetPriceParts(listing);
        var zen = parts.Where(part => part.Item is null).Sum(part => (long)part.Amount);
        if (player.Money < zen)
        {
            return (MarketResult.NotEnoughZen, []);
        }

        var wCoin = parts.Where(part => MarketRules.IsWCoin(part.Item)).Sum(part => (long)part.Amount);
        if (wCoin > 0 && (player.Account is not { } buyerAccount || buyerAccount.WCoinC < wCoin))
        {
            return (MarketResult.NotEnoughWCoin, []);
        }

        var selectedItems = new List<Item>();
        foreach (var (amount, currency) in parts)
        {
            if (currency is not { } c || MarketRules.IsWCoin(c))
            {
                continue;
            }

            var definition = FindDefinition(player.GameContext, c.Group, c.Number);
            var rows = ItemShopCurrencyExchange.GetPaymentRows(player, definition);
            if (rows.Sum(r => r.Pieces) < amount)
            {
                return (MarketResult.NotEnoughItems, []);
            }

            if (ItemShopCurrencyExchange.SelectRows(rows, amount) is not { } selected)
            {
                return (MarketResult.ExactAmountNotPayable, []);
            }

            selectedItems.AddRange(selected.Select(row => row.Item));
        }

        if (zen > 0 && !player.TryRemoveMoney((int)zen))
        {
            return (MarketResult.NotEnoughZen, []);
        }

        if (wCoin > 0)
        {
            // Checked above; the persistence lock of the player is held, so nothing else changed the balance.
            player.Account!.WCoinC -= (int)wCoin;
        }

        var paymentItems = new List<(Item Item, byte Slot)>();
        foreach (var paymentItem in selectedItems)
        {
            var slot = paymentItem.ItemSlot;
            await player.Inventory!.RemoveItemAsync(paymentItem).ConfigureAwait(false);
            paymentItems.Add((paymentItem, slot));
        }

        return (MarketResult.Success, paymentItems);
    }

    private async ValueTask<MarketResult> TryCancelAsync(Player player, Guid listingId)
    {
        if (GlobalMarketFeaturePlugIn.GetActiveConfiguration(player.GameContext) is null)
        {
            return MarketResult.Disabled;
        }

        if (player.Account is not { } account)
        {
            return MarketResult.Busy;
        }

        using var listingLock = await MarketListingLocks.LockAsync(listingId).ConfigureAwait(false);
        if (MarketListingLocks.IsClaimed(listingId))
        {
            return MarketResult.ListingNotAvailable;
        }

        MarketListing? cancelled = null;
        var result = await player.RunPersistenceExclusiveAsync(async () =>
        {
            var context = player.PersistenceContext;
            var listing = await context.LoadMarketListingAsync(listingId).ConfigureAwait(false);
            if (listing is null)
            {
                return MarketResult.ListingNotAvailable;
            }

            if (listing.SellerAccountId != account.GetId())
            {
                context.ForgetMarketEntities([listing]);
                return MarketResult.NotOwnListing;
            }

            if (listing.Status != MarketListingStatus.Active)
            {
                context.ForgetMarketEntities([listing]);
                return MarketResult.ListingNotAvailable;
            }

            listing.Status = MarketListingStatus.Cancelled;
            listing.ClosedAt = DateTime.UtcNow;
            if (!await TrySaveAsync(context, player.GameContext, $"cancelling listing {listing.Id}").ConfigureAwait(false))
            {
                listing.Status = MarketListingStatus.Active;
                listing.ClosedAt = null;
                context.ForgetMarketEntities([listing]);
                return MarketResult.Failed;
            }

            cancelled = listing;
            context.ForgetMarketEntities([listing]);
            return MarketResult.Success;
        }).ConfigureAwait(false);

        if (cancelled is not null)
        {
            player.Logger.LogInformation("Global market: {player} cancelled listing {listing}.", player, cancelled.Id);
            player.GameContext.PlugInManager.GetPlugInPoint<IGlobalMarketPlugIn>()?.ListingCancelled(player, cancelled);
        }

        return result;
    }

    private async ValueTask<MarketResult> TryCollectAsync(Player player)
    {
        if (GlobalMarketFeaturePlugIn.GetActiveConfiguration(player.GameContext) is not { } configuration)
        {
            return MarketResult.Disabled;
        }

        if (!IsAtClerk(player, configuration))
        {
            return MarketResult.NotAtClerk;
        }

        if (!CanTrade(player, configuration) || player.Account is not { } account || player.Inventory is not { } inventory)
        {
            return MarketResult.Busy;
        }

        var returned = await GetReturnedListingsAsync(player, account.GetId()).ConfigureAwait(false);
        var locks = new List<IDisposable>();
        try
        {
            foreach (var listing in returned)
            {
                locks.Add(await MarketListingLocks.LockAsync(listing.Id).ConfigureAwait(false));
            }

            return await player.RunPersistenceExclusiveAsync(() => this.CollectLockedAsync(player, account, inventory, returned)).ConfigureAwait(false);
        }
        finally
        {
            foreach (var l in locks)
            {
                l.Dispose();
            }
        }
    }

    private async ValueTask<MarketResult> CollectLockedAsync(Player player, Account account, IStorage inventory, IReadOnlyList<MarketListing> returned)
    {
        var context = player.PersistenceContext;
        var now = DateTime.UtcNow;
        var credits = await context.GetUncollectedMarketCreditsAsync(account.GetId()).ConfigureAwait(false);
        if (credits.Count == 0 && returned.Count == 0)
        {
            return MarketResult.NothingToCollect;
        }

        var maximumZen = (long)player.GameContext.Configuration.MaximumInventoryMoney;
        var previousMoney = player.Money;
        var newItems = new List<Item>();
        var collectedListings = new List<MarketListing>();
        var complete = true;

        long collectedWCoin = 0;
        foreach (var credit in credits)
        {
            int collected;
            if (MarketRules.IsWCoin(credit.CurrencyItemGroup))
            {
                collected = (int)Math.Min(credit.Amount, Math.Max(0, int.MaxValue - (long)account.WCoinC));
                account.WCoinC += collected;
                collectedWCoin += collected;
            }
            else if (credit.CurrencyItemGroup is not { } group || credit.CurrencyItemNumber is not { } number)
            {
                collected = (int)Math.Min(credit.Amount, Math.Max(0, maximumZen - player.Money));
                player.Money += collected;
            }
            else
            {
                collected = await this.CreateCurrencyItemsAsync(player, inventory, group, number, credit.Amount, newItems).ConfigureAwait(false);
            }

            credit.Amount -= collected;
            if (credit.Amount == 0)
            {
                credit.CollectedAt = now;
            }
            else
            {
                complete = false;
            }
        }

        foreach (var candidate in returned)
        {
            var listing = await context.LoadMarketListingAsync(candidate.Id).ConfigureAwait(false);
            if (listing is null)
            {
                continue;
            }

            var isReturned = listing.Status is MarketListingStatus.Cancelled or MarketListingStatus.Expired && listing.SellerAccountId == account.GetId();
            var isBought = listing.Status == MarketListingStatus.Bought && listing.BuyerAccountId == account.GetId();
            if (!isReturned && !isBought)
            {
                context.ForgetMarketEntities([listing]);
                continue;
            }

            var collectedStatus = isBought ? MarketListingStatus.Sold : MarketListingStatus.Collected;
            if (listing.Storage?.Items.FirstOrDefault() is not { } item)
            {
                // Nothing in it; shouldn't happen.
                listing.Status = collectedStatus;
                collectedListings.Add(listing);
                continue;
            }

            if (inventory.CheckInvSpace(item) is not { } slot)
            {
                complete = false;
                context.ForgetMarketEntities([listing]);
                continue;
            }

            listing.Storage.Items.Remove(item);
            item.ItemSlot = slot;
            await inventory.AddItemAsync(slot, item).ConfigureAwait(false);
            listing.Status = collectedStatus;
            collectedListings.Add(listing);
            newItems.Add(item);
        }

        var collectedZen = (long)player.Money - previousMoney;
        if (collectedZen == 0 && collectedWCoin == 0 && newItems.Count == 0 && collectedListings.Count == 0)
        {
            context.ForgetMarketEntities(credits);
            return MarketResult.InventoryFull;
        }

        if (await TrySaveAsync(context, player.GameContext, $"collecting for {player}").ConfigureAwait(false))
        {
            context.ForgetMarketEntities(credits);
            context.ForgetMarketEntities(collectedListings);
        }
        else
        {
            // The changes stay in the context and are saved with the next save of the player, all together.
            player.Logger.LogError("Global market: the collection of {player} wasn't saved yet: {zen} zen, {items} items.", player, collectedZen, newItems.Count);
        }

        player.Logger.LogInformation("Global market: {player} collected {zen} zen, {wCoin} W Coin and {items} items.", player, collectedZen, collectedWCoin, newItems.Count);
        foreach (var item in newItems)
        {
            await player.InvokeViewPlugInAsync<IItemAppearPlugIn>(p => p.ItemAppearAsync(item)).ConfigureAwait(false);
        }

        await player.InvokeViewPlugInAsync<IUpdateMoneyPlugIn>(p => p.UpdateMoneyAsync()).ConfigureAwait(false);
        player.GameContext.PlugInManager.GetPlugInPoint<IGlobalMarketPlugIn>()?.Collected(player, collectedZen, collectedWCoin, newItems);
        return complete ? MarketResult.Success : MarketResult.PartiallyCollected;
    }

    private async ValueTask<int> CreateCurrencyItemsAsync(Player player, IStorage inventory, byte group, short number, int pieces, List<Item> newItems)
    {
        if (FindDefinition(player.GameContext, group, number) is not { } single)
        {
            player.Logger.LogError("Global market: the currency item {group}/{number} doesn't exist; {pieces} pieces stay in the collection box.", group, number, pieces);
            return 0;
        }

        var bundle = player.GameContext.Configuration.JewelMixes
            .Where(mix => ShopPrice.IsSameItem(mix.SingleJewel, single))
            .Select(mix => mix.MixedJewel)
            .OfType<ItemDefinition>()
            .FirstOrDefault();
        var collected = 0;
        foreach (var (bundleLevel, rowPieces) in MarketRules.SplitIntoRows(pieces, bundle is not null))
        {
            var item = player.PersistenceContext.CreateNew<Item>();
            item.Definition = bundleLevel is null ? single : bundle;
            item.Level = bundleLevel ?? 0;
            item.Durability = 1;
            if (inventory.CheckInvSpace(item) is not { } slot)
            {
                await player.PersistenceContext.DeleteAsync(item).ConfigureAwait(false);
                break;
            }

            item.ItemSlot = slot;
            await inventory.AddItemAsync(slot, item).ConfigureAwait(false);
            newItems.Add(item);
            collected += rowPieces;
        }

        return collected;
    }

    private sealed record Purchase(MarketListing Listing, Item Item, IReadOnlyList<(Item Item, byte Slot)> PaymentItems, int Payout, int SecondPayout, bool IsSaved);
}
