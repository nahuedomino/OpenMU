// <copyright file="GlobalMarketExpiryPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.GlobalMarket;

using System.Runtime.InteropServices;
using System.Threading;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Expires the listings of the global market whose time is over, once a minute.
/// </summary>
/// <remarks>
/// The periodic task runs every second on each game server of the process; the listings are shared, so it runs
/// once a minute in the whole process.
/// </remarks>
[PlugIn]
[Display(Name = nameof(PlugInResources.GlobalMarketExpiryPlugIn_Name), Description = nameof(PlugInResources.GlobalMarketExpiryPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("2D8B5F61-9A3C-4E07-B1D4-6C7E0F2A3B98")]
public class GlobalMarketExpiryPlugIn : IPeriodicTaskPlugIn
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

    private static readonly SemaphoreSlim Running = new(1, 1);

    private static DateTime _nextRun = DateTime.MinValue;

    private readonly GlobalMarketActions _actions = new();

    /// <inheritdoc />
    public async ValueTask ExecuteTaskAsync(GameContext gameContext)
    {
        var now = DateTime.UtcNow;
        if (now < _nextRun || !await Running.WaitAsync(0).ConfigureAwait(false))
        {
            return;
        }

        try
        {
            if (now < _nextRun)
            {
                return;
            }

            _nextRun = now + Interval;
            var expired = await this._actions.ExpireListingsAsync(gameContext, now).ConfigureAwait(false);
            if (expired > 0)
            {
                gameContext.LoggerFactory.CreateLogger<GlobalMarketExpiryPlugIn>().LogInformation("Global market: {count} listings expired.", expired);
            }
        }
        catch (Exception ex)
        {
            gameContext.LoggerFactory.CreateLogger<GlobalMarketExpiryPlugIn>().LogError(ex, "Global market: expiring listings failed.");
        }
        finally
        {
            Running.Release();
        }
    }

    /// <inheritdoc />
    public void ForceStart()
    {
        _nextRun = DateTime.MinValue;
    }
}
