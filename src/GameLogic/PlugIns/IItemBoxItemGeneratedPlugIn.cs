// <copyright file="IItemBoxItemGeneratedPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlugIns;

using System.Runtime.InteropServices;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// A plugin interface which is called when an item box (e.g. a box of kundun or a ring of warrior) which a player
/// dropped created its item, before the item is put on the ground. A plugin may change the item, e.g. its options.
/// </summary>
[Guid("6B0E3A5C-3F1D-4C8E-9A57-2D4E1B9C7F30")]
[PlugInPoint("Item box item generated", "Plugins which are called when an item box dropped by a player created its item, before it's put on the ground.")]
public interface IItemBoxItemGeneratedPlugIn
{
    /// <summary>
    /// Is called when an item box dropped by a player created its item.
    /// </summary>
    /// <param name="player">The player who dropped the box.</param>
    /// <param name="sourceItem">The dropped item box.</param>
    /// <param name="item">The created item, which isn't on the ground yet.</param>
    void ItemGenerated(Player player, Item sourceItem, Item item);
}
