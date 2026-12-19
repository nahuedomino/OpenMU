// <copyright file="GlobalMarketFeaturePlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.GlobalMarket;

using System.Runtime.InteropServices;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// The global market: players list items with a price at the market clerk, and other players buy them while
/// the seller is offline. The payment and unsold items wait in the collection box of the seller.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.GlobalMarketFeaturePlugIn_Name), Description = nameof(PlugInResources.GlobalMarketFeaturePlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("6B1E4A0C-0B7D-4C64-9F1B-2E6F2C8A9D31")]
public class GlobalMarketFeaturePlugIn : IFeaturePlugIn, IDisabledByDefault, ISupportCustomConfiguration<GlobalMarketConfiguration>, ISupportDefaultCustomConfiguration
{
    /// <inheritdoc />
    public GlobalMarketConfiguration? Configuration { get; set; }

    /// <summary>
    /// Gets the configuration of the global market.
    /// </summary>
    /// <param name="gameContext">The game context.</param>
    /// <returns>The configuration; <c>null</c>, if the market is deactivated.</returns>
    public static GlobalMarketConfiguration? GetActiveConfiguration(IGameContext gameContext)
    {
        return gameContext.FeaturePlugIns.GetPlugIn<GlobalMarketFeaturePlugIn>() is { } plugIn
            ? plugIn.Configuration ?? new GlobalMarketConfiguration()
            : null;
    }

    /// <inheritdoc />
    public object CreateDefaultConfig()
    {
        return new GlobalMarketConfiguration();
    }
}
