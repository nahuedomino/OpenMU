// <copyright file="AmmunitionHandlerTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests.Offline;

using MUnique.OpenMU.DataModel;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Offline;
using Item = MUnique.OpenMU.Persistence.BasicModel.Item;
using ItemDefinition = MUnique.OpenMU.Persistence.BasicModel.ItemDefinition;
using ItemSlotType = MUnique.OpenMU.Persistence.BasicModel.ItemSlotType;

/// <summary>
/// Tests for <see cref="AmmunitionHandler"/>.
/// </summary>
[TestFixture]
public class AmmunitionHandlerTests
{
    private const byte BowGroup = 4;

    private IGameContext _gameContext = null!;

    /// <summary>
    /// Sets up a fresh game context before each test.
    /// </summary>
    [SetUp]
    public void SetUp()
    {
        this._gameContext = GameContextTestHelper.CreateGameContext();
    }

    /// <summary>
    /// A bow with an empty ammunition hand gets the first arrow stack of the bag.
    /// </summary>
    [Test]
    public async ValueTask EquipsTheNextArrowStackWhenTheHandIsEmptyAsync()
    {
        var player = await PlayerTestHelper.CreateOfflineLevelingPlayerAsync(this._gameContext).ConfigureAwait(false);
        var inventory = player.Inventory!;
        await inventory.AddItemAsync(InventoryConstants.RightHandSlot, CreateItem(5, isAmmunition: false, InventoryConstants.RightHandSlot)).ConfigureAwait(false);
        var arrows = CreateItem(15, isAmmunition: true, InventoryConstants.LeftHandSlot, durability: 255);
        await inventory.AddItemAsync(30, arrows).ConfigureAwait(false);

        var refilled = await new AmmunitionHandler(player).RefillAsync().ConfigureAwait(false);

        Assert.That(refilled, Is.True);
        Assert.That(inventory.GetItem(InventoryConstants.LeftHandSlot), Is.SameAs(arrows));
        Assert.That(inventory.GetItem(30), Is.Null);
        Assert.That(inventory.EquippedAmmunitionItem, Is.SameAs(arrows));
    }

    /// <summary>
    /// A crossbow takes bolts, not arrows: only the stack which fits the ammunition hand is used.
    /// </summary>
    [Test]
    public async ValueTask UsesOnlyAmmunitionWhichFitsTheHandAsync()
    {
        var player = await PlayerTestHelper.CreateOfflineLevelingPlayerAsync(this._gameContext).ConfigureAwait(false);
        var inventory = player.Inventory!;
        await inventory.AddItemAsync(InventoryConstants.LeftHandSlot, CreateItem(9, isAmmunition: false, InventoryConstants.LeftHandSlot)).ConfigureAwait(false);
        var arrows = CreateItem(15, isAmmunition: true, InventoryConstants.LeftHandSlot);
        var bolts = CreateItem(7, isAmmunition: true, InventoryConstants.RightHandSlot);
        await inventory.AddItemAsync(20, arrows).ConfigureAwait(false);
        await inventory.AddItemAsync(40, bolts).ConfigureAwait(false);

        await new AmmunitionHandler(player).RefillAsync().ConfigureAwait(false);

        Assert.That(inventory.GetItem(InventoryConstants.RightHandSlot), Is.SameAs(bolts));
        Assert.That(inventory.GetItem(20), Is.SameAs(arrows));
    }

    /// <summary>
    /// Arrows offered in the personal store stay there.
    /// </summary>
    [Test]
    public async ValueTask LeavesThePersonalStoreAloneAsync()
    {
        var player = await PlayerTestHelper.CreateOfflineLevelingPlayerAsync(this._gameContext).ConfigureAwait(false);
        var inventory = player.Inventory!;
        await inventory.AddItemAsync(InventoryConstants.RightHandSlot, CreateItem(5, isAmmunition: false, InventoryConstants.RightHandSlot)).ConfigureAwait(false);
        var storeArrows = CreateItem(15, isAmmunition: true, InventoryConstants.LeftHandSlot);
        Assert.That(await player.ShopStorage!.AddItemAsync(InventoryConstants.FirstStoreItemSlotIndex, storeArrows).ConfigureAwait(false), Is.True);

        var refilled = await new AmmunitionHandler(player).RefillAsync().ConfigureAwait(false);

        Assert.That(refilled, Is.False);
        Assert.That(player.ShopStorage!.GetItem(InventoryConstants.FirstStoreItemSlotIndex), Is.SameAs(storeArrows));
        Assert.That(inventory.GetItem(InventoryConstants.LeftHandSlot), Is.Null);
    }

    /// <summary>
    /// While a stack is equipped, nothing changes.
    /// </summary>
    [Test]
    public async ValueTask DoesNothingWhileAmmunitionIsEquippedAsync()
    {
        var player = await PlayerTestHelper.CreateOfflineLevelingPlayerAsync(this._gameContext).ConfigureAwait(false);
        var inventory = player.Inventory!;
        await inventory.AddItemAsync(InventoryConstants.RightHandSlot, CreateItem(5, isAmmunition: false, InventoryConstants.RightHandSlot)).ConfigureAwait(false);
        var equipped = CreateItem(15, isAmmunition: true, InventoryConstants.LeftHandSlot, durability: 3);
        await inventory.AddItemAsync(InventoryConstants.LeftHandSlot, equipped).ConfigureAwait(false);
        var spare = CreateItem(15, isAmmunition: true, InventoryConstants.LeftHandSlot);
        await inventory.AddItemAsync(30, spare).ConfigureAwait(false);

        var refilled = await new AmmunitionHandler(player).RefillAsync().ConfigureAwait(false);

        Assert.That(refilled, Is.False);
        Assert.That(inventory.GetItem(InventoryConstants.LeftHandSlot), Is.SameAs(equipped));
        Assert.That(inventory.GetItem(30), Is.SameAs(spare));
    }

    internal static Item CreateItem(short number, bool isAmmunition, byte slot, byte durability = 100)
    {
        var slotType = new ItemSlotType();
        slotType.ItemSlots.Add(slot);
        return new Item
        {
            Definition = new ItemDefinition
            {
                Group = BowGroup,
                Number = number,
                IsAmmunition = isAmmunition,
                Durability = 255,
                ItemSlot = slotType,
                Width = 1,
                Height = 1,
            },
            Durability = durability,
        };
    }
}
