// <copyright file="TradeRequestAction.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Trade;

using System.Runtime.CompilerServices;
using MUnique.OpenMU.GameLogic.Views.Trade;

/// <summary>
/// Action to request a trade with another player.
/// </summary>
/// <remarks>
/// Both players stay in <see cref="PlayerState.TradeRequested"/> until the requested player answers, and neither can
/// trade with anyone else meanwhile. A request which isn't answered within <see cref="AnswerTimeout"/> is declined
/// for the requested player, as if it pressed Cancel.
/// </remarks>
public class TradeRequestAction
{
    /// <summary>
    /// The time the requested player has to answer a trade request.
    /// </summary>
    public static readonly TimeSpan AnswerTimeout = TimeSpan.FromSeconds(10);

    /// <summary>
    /// The latest request each requested player got, so that only that one is declined when its time is up.
    /// </summary>
    private static readonly ConditionalWeakTable<ITrader, object> LatestRequests = new();

    private readonly Func<Task> _waitForAnswerTimeout;

    /// <summary>
    /// Initializes a new instance of the <see cref="TradeRequestAction"/> class.
    /// </summary>
    public TradeRequestAction()
        : this(() => Task.Delay(AnswerTimeout))
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="TradeRequestAction"/> class.
    /// </summary>
    /// <param name="waitForAnswerTimeout">Completes when the time to answer a request is up.</param>
    public TradeRequestAction(Func<Task> waitForAnswerTimeout)
    {
        this._waitForAnswerTimeout = waitForAnswerTimeout;
    }

    /// <summary>
    /// Requests the trade from the other player.
    /// </summary>
    /// <param name="player">The player who requests the trade.</param>
    /// <param name="partner">The partner which will be requested.</param>
    /// <returns>The success of sending the request to the <paramref name="partner"/>.</returns>
    public async ValueTask<bool> RequestTradeAsync(ITrader player, ITrader partner)
    {
        if (player.IsTemplatePlayer || partner.IsTemplatePlayer)
        {
            player.Logger.LogWarning("This or the requested player is template player, cannot trade.");
            return false;
        }

        if (BaseTradeAction.HasOpenStore(player) || BaseTradeAction.HasOpenStore(partner))
        {
            // See PlayerState.AllowsPersonalStoreTransactions why a store and a trade exclude each other.
            player.Logger.LogWarning("{0} or the requested player {1} has an open store, cannot trade.", player.Name, partner.Name);
            return false;
        }

        if (player.ViewPlugIns.GetPlugIn<IShowTradeRequestPlugIn>() is null || partner.ViewPlugIns.GetPlugIn<IShowTradeRequestAnswerPlugIn>() is null)
        {
            return false;
        }

        if (!await partner.PlayerState.TryAdvanceToAsync(PlayerState.TradeRequested).ConfigureAwait(false))
        {
            return false;
        }

        if (!await player.PlayerState.TryAdvanceToAsync(PlayerState.TradeRequested).ConfigureAwait(false))
        {
            await partner.PlayerState.TryAdvanceToAsync(PlayerState.EnteredWorld).ConfigureAwait(false);
            return false;
        }

        player.TradingPartner = partner;
        partner.TradingPartner = player;
        var request = new object();
        LatestRequests.AddOrUpdate(partner, request);
        await partner.InvokeViewPlugInAsync<IShowTradeRequestPlugIn>(p => p.ShowTradeRequestAsync(player)).ConfigureAwait(false);
        _ = this.DeclineWhenUnansweredAsync(player, partner, request);
        return true;
    }

    private static bool IsUnanswered(ITrader requester, ITrader partner, object request)
    {
        return LatestRequests.TryGetValue(partner, out var latest)
            && ReferenceEquals(latest, request)
            && partner.PlayerState.CurrentState == PlayerState.TradeRequested
            && requester.PlayerState.CurrentState == PlayerState.TradeRequested
            && ReferenceEquals(partner.TradingPartner, requester)
            && ReferenceEquals(requester.TradingPartner, partner);
    }

    /// <summary>
    /// Declines the request for the requested player when it's still unanswered after the time to answer.
    /// </summary>
    private async Task DeclineWhenUnansweredAsync(ITrader requester, ITrader partner, object request)
    {
        try
        {
            await this._waitForAnswerTimeout().ConfigureAwait(false);
            if (!IsUnanswered(requester, partner, request))
            {
                return;
            }

            partner.Logger.LogInformation("Trade request of {requester} to {partner} declined: not answered within {timeout}.", requester.Name, partner.Name, AnswerTimeout);
            await new TradeAcceptAction().HandleTradeAcceptAsync(partner, false).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            partner.Logger.LogError(ex, "Error while declining the unanswered trade request of {requester} to {partner}.", requester.Name, partner.Name);
        }
    }
}