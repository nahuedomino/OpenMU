// <copyright file="MarketListingLocks.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.GlobalMarket;

using System.Collections.Concurrent;
using Nito.AsyncEx;

/// <summary>
/// Serializes the changes of each listing within the game server process.
/// </summary>
/// <remarks>
/// All changes of listings run in this process (all-in-one deployment), so a lock per listing is enough to keep two
/// buyers, or a buyer and the expiration, from changing the same listing. A listing whose purchase was changed in memory
/// but not saved yet is "claimed": it isn't offered again until the server restarts, when the database is the truth again.
/// </remarks>
public static class MarketListingLocks
{
    private static readonly ConcurrentDictionary<Guid, AsyncLock> Locks = new();

    private static readonly ConcurrentDictionary<Guid, bool> Claimed = new();

    /// <summary>
    /// Locks the listing.
    /// </summary>
    /// <param name="listingId">The listing identifier.</param>
    /// <returns>The disposable which releases the lock.</returns>
    public static AwaitableDisposable<IDisposable> LockAsync(Guid listingId)
    {
        return Locks.GetOrAdd(listingId, _ => new AsyncLock()).LockAsync();
    }

    /// <summary>
    /// Determines whether the listing is claimed by a purchase which isn't saved yet.
    /// </summary>
    /// <param name="listingId">The listing identifier.</param>
    /// <returns><c>true</c>, if claimed.</returns>
    public static bool IsClaimed(Guid listingId) => Claimed.ContainsKey(listingId);

    /// <summary>
    /// Claims the listing.
    /// </summary>
    /// <param name="listingId">The listing identifier.</param>
    public static void Claim(Guid listingId) => Claimed[listingId] = true;

    /// <summary>
    /// Releases the claim and the lock object of a listing whose state is saved.
    /// </summary>
    /// <param name="listingId">The listing identifier.</param>
    public static void Release(Guid listingId)
    {
        Claimed.TryRemove(listingId, out _);
    }
}
