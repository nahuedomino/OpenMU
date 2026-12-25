// <copyright file="AmmunitionHandler.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Offline;

/// <summary>
/// Keeps a bow or crossbow loaded during offline leveling: when the equipped arrows or bolts run out,
/// the next fitting stack from the inventory is put into the ammunition hand.
/// </summary>
/// <remarks>
/// MU Volta: offline leveling spends ammunition like online play. Online, the player puts the next stack
/// into the hand; offline nobody does, so an archer stopped attacking after one stack while the rest of
/// its arrows stayed in the bag.
/// </remarks>
internal sealed class AmmunitionHandler
{
    private const byte BowGroup = 4;

    private readonly Player _player;

    /// <summary>
    /// Initializes a new instance of the <see cref="AmmunitionHandler"/> class.
    /// </summary>
    /// <param name="player">The player.</param>
    public AmmunitionHandler(Player player)
    {
        this._player = player;
    }

    /// <summary>
    /// Equips the next fitting ammunition stack from the inventory if the ammunition hand is empty.
    /// </summary>
    /// <returns><c>true</c> if a stack was equipped; otherwise, <c>false</c>.</returns>
    public async ValueTask<bool> RefillAsync()
    {
        if (this._player.Inventory is not { } inventory
            || inventory.EquippedAmmunitionItem is not null)
        {
            return false;
        }

        var weapon = inventory.EquippedItems.FirstOrDefault(i =>
            (i.ItemSlot == InventoryConstants.LeftHandSlot || i.ItemSlot == InventoryConstants.RightHandSlot)
            && i.Definition is { Group: BowGroup, IsAmmunition: false });
        if (weapon is null)
        {
            return false;
        }

        var ammunitionSlot = weapon.ItemSlot == InventoryConstants.RightHandSlot
            ? InventoryConstants.LeftHandSlot
            : InventoryConstants.RightHandSlot;
        if (inventory.GetItem(ammunitionSlot) is not null)
        {
            return false;
        }

        var stack = inventory.Items
            .Where(i => i.ItemSlot > InventoryConstants.LastEquippableItemSlotIndex
                        && i.ItemSlot < InventoryConstants.FirstStoreItemSlotIndex // not the personal store
                        && i.Durability >= 1
                        && i.Definition is { IsAmmunition: true } definition
                        && definition.ItemSlot?.ItemSlots.Contains(ammunitionSlot) == true)
            .OrderBy(i => i.ItemSlot)
            .FirstOrDefault();
        if (stack is null)
        {
            return false;
        }

        var fromSlot = stack.ItemSlot;
        await inventory.RemoveItemAsync(stack).ConfigureAwait(false);
        if (await inventory.AddItemAsync(ammunitionSlot, stack).ConfigureAwait(false))
        {
            this._player.Logger.LogDebug(
                "Offline: {CharacterName} equipped {Item} from inventory slot {Slot}.",
                this._player.Name,
                stack,
                fromSlot);
            return true;
        }

        // Put it back where it was; the hand slot refused it.
        await inventory.AddItemAsync(fromSlot, stack).ConfigureAwait(false);
        return false;
    }

}
