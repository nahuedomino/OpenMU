// <copyright file="GlobalMarketSalesNoticePlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.GlobalMarket;

using System.Runtime.InteropServices;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// When a character enters the game (from the character selection, not after warps), tells the player about sales
/// of the account which wait to be collected, e.g. made while the player was offline.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.GlobalMarketSalesNoticePlugIn_Name), Description = nameof(PlugInResources.GlobalMarketSalesNoticePlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("5C1E7A93-2B64-4D0F-8E3A-9F17B2C6D405")]
public class GlobalMarketSalesNoticePlugIn : IPlayerStateChangedPlugIn
{
    /// <summary>
    /// The delay before the message, so the client can tell its language first (C1 FB 10 follows the map join).
    /// </summary>
    internal static TimeSpan Delay { get; set; } = TimeSpan.FromSeconds(3);

    /// <inheritdoc />
    public ValueTask PlayerStateChangedAsync(Player player, State previousState, State currentState)
    {
        if (previousState != PlayerState.CharacterSelection
            || currentState != PlayerState.EnteredWorld
            || player.Account is not { } account
            || GlobalMarketFeaturePlugIn.GetActiveConfiguration(player.GameContext) is null)
        {
            return ValueTask.CompletedTask;
        }

        _ = this.NotifyAsync(player, account.GetId());
        return ValueTask.CompletedTask;
    }

    /// <summary>
    /// Shows the messages, if sales or bought items wait to be collected.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="accountId">The account identifier.</param>
    /// <returns>The task.</returns>
    internal async Task NotifyAsync(Player player, Guid accountId)
    {
        try
        {
            if (Delay > TimeSpan.Zero)
            {
                await Task.Delay(Delay).ConfigureAwait(false);
            }

            if (player.SelectedCharacter is null || player.CurrentMap is null)
            {
                return;
            }

            var credits = await player.PersistenceContext.GetUncollectedMarketCreditsAsync(accountId).ConfigureAwait(false);
            var sales = credits.Select(c => c.ListingId).Distinct().Count();
            player.PersistenceContext.ForgetMarketEntities(credits);
            if (sales > 0)
            {
                await player.ShowBlueMessageAsync(MarketRules.GetUncollectedSalesMessage(sales, player.Culture)).ConfigureAwait(false);
            }

            var bought = await player.PersistenceContext.CountMarketListingsAsync(
                new MarketListingQuery(MarketListingStatus.Bought) { BuyerAccountId = accountId }).ConfigureAwait(false);
            if (bought > 0)
            {
                await player.ShowBlueMessageAsync(MarketRules.GetWaitingPurchasesMessage(bought, player.Culture)).ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            player.Logger.LogError(ex, "Global market: the notice about uncollected sales failed.");
        }
    }
}
