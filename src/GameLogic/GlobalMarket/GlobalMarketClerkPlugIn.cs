// <copyright file="GlobalMarketClerkPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.GlobalMarket;

using System.Runtime.InteropServices;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Opens the global market window when a player talks to the market clerk (<see cref="GlobalMarketConfiguration.ClerkNpcNumber"/>).
/// The NPC must not have a window type, so that the talk reaches this plugin.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.GlobalMarketClerkPlugIn_Name), Description = nameof(PlugInResources.GlobalMarketClerkPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("C3F0E9B4-71D2-4B8A-9C55-0E4A8F1D2B67")]
public class GlobalMarketClerkPlugIn : IPlayerTalkToNpcPlugIn
{
    private readonly GlobalMarketActions _actions = new();

    /// <inheritdoc />
    public async ValueTask PlayerTalksToNpcAsync(Player player, NonPlayerCharacter npc, NpcTalkEventArgs eventArgs)
    {
        if (GlobalMarketFeaturePlugIn.GetActiveConfiguration(player.GameContext) is not { } configuration
            || npc.Definition.Number != configuration.ClerkNpcNumber)
        {
            return;
        }

        eventArgs.HasBeenHandled = true;
        eventArgs.LeavesDialogOpen = true;
        await this._actions.OpenAsync(player).ConfigureAwait(false);
    }
}
