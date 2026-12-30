// <copyright file="DiscordLinkReward.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Discord;

using System.Globalization;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.Persistence;

/// <summary>
/// Grants Goblin Points for linking a Discord user to a game account, once per game account and once per Discord user.
/// </summary>
/// <remarks>
/// It's granted as <see cref="CashShopCoinGrant"/>, which the game server applies to the balance of the account.
/// The unique references of the grants ensure that it's only granted once, also after unlinking and linking again.
/// As a grant has just one reference, the one of the account is kept by a second, already applied grant of 0 in the same save.
/// </remarks>
public sealed class DiscordLinkReward
{
    private const string Reason = "Discord";

    private readonly Func<IPlayerContext> _createContext;

    /// <summary>
    /// Initializes a new instance of the <see cref="DiscordLinkReward"/> class.
    /// </summary>
    /// <param name="createContext">The function which creates a new persistence context.</param>
    /// <param name="goblinPoints">The granted Goblin Points; 0, if there is no reward.</param>
    public DiscordLinkReward(Func<IPlayerContext> createContext, int goblinPoints)
    {
        this._createContext = createContext;
        this.GoblinPoints = goblinPoints;
    }

    /// <summary>
    /// Gets the granted Goblin Points.
    /// </summary>
    public int GoblinPoints { get; }

    /// <summary>
    /// Gets a value indicating whether there is a reward.
    /// </summary>
    public bool IsEnabled => this.GoblinPoints > 0;

    /// <summary>
    /// Grants the reward, if neither the account nor the user got it before.
    /// </summary>
    /// <param name="accountId">The identifier of the linked account.</param>
    /// <param name="userId">The identifier of the linked Discord user.</param>
    /// <returns>The result.</returns>
    public async ValueTask<DiscordLinkRewardResult> GrantAsync(Guid accountId, ulong userId)
    {
        var accountReference = $"discord-link-account:{accountId:N}";
        var userReference = string.Create(CultureInfo.InvariantCulture, $"discord-link-user:{userId}");
        if (await this.FindPreviousAsync(accountReference, userReference).ConfigureAwait(false) is { } previous)
        {
            return previous;
        }

        try
        {
            using var context = this._createContext();
            var now = DateTime.UtcNow;
            AddGrant(context, accountId, this.GoblinPoints, userReference, now, null);
            AddGrant(context, accountId, 0, accountReference, now, now);
            await context.SaveChangesAsync().ConfigureAwait(false);
            return DiscordLinkRewardResult.Granted;
        }
        catch
        {
            // When it was granted at the same time by another command, a unique reference rejects this one.
            if (await this.FindPreviousAsync(accountReference, userReference).ConfigureAwait(false) is { } concurrent)
            {
                return concurrent;
            }

            throw;
        }
    }

    private static void AddGrant(IPlayerContext context, Guid accountId, int amount, string reference, DateTime createdAt, DateTime? appliedAt)
    {
        var grant = context.CreateNew<CashShopCoinGrant>();
        grant.AccountId = accountId;
        grant.CoinType = CashShopCoinType.GoblinPoints;
        grant.Amount = amount;
        grant.Reason = Reason;
        grant.GrantedBy = "Discord bot";
        grant.Reference = reference;
        grant.CreatedAt = createdAt;
        grant.AppliedAt = appliedAt;
    }

    private async ValueTask<DiscordLinkRewardResult?> FindPreviousAsync(string accountReference, string userReference)
    {
        using var context = this._createContext();
        if (await context.GetCashShopCoinGrantByReferenceAsync(accountReference).ConfigureAwait(false) is not null)
        {
            return DiscordLinkRewardResult.AccountAlreadyRewarded;
        }

        return await context.GetCashShopCoinGrantByReferenceAsync(userReference).ConfigureAwait(false) is not null
            ? DiscordLinkRewardResult.UserAlreadyRewarded
            : null;
    }
}
