// <copyright file="OfflinePlayerMuHelperTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests.Offline;

using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.Offline;
using MUnique.OpenMU.GameServer.RemoteView.MuHelper;

/// <summary>
/// Tests for <see cref="OfflinePlayerMuHelper"/>.
/// </summary>
[TestFixture]
public class OfflinePlayerMuHelperTests
{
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
    /// Tests that the intelligence can be created and started.
    /// </summary>
    [Test]
    public async ValueTask StartsWithoutExceptionAsync()
    {
        // Arrange
        var player = await this.CreateOfflinePlayerAsync().ConfigureAwait(false);

        // Act
        var intelligence = new OfflinePlayerMuHelper(player);
        intelligence.Start();

        intelligence?.Dispose();
    }

    /// <summary>
    /// Tests that disposing the intelligence twice does not throw.
    /// </summary>
    [Test]
    public async ValueTask DisposeTwiceDoesNotThrowAsync()
    {
        // Arrange
        var player = await this.CreateOfflinePlayerAsync().ConfigureAwait(false);
        var intelligence = new OfflinePlayerMuHelper(player);
        intelligence.Start();

        // Act & Assert
        intelligence.Dispose();
        intelligence.Dispose();
    }

    /// <summary>
    /// The running helper skips its attack step (which starts with loading the bow) while the mana for
    /// Infinity Arrow is missing, and goes on once it was cast.
    /// </summary>
    [Test]
    public async ValueTask HoldsTheAttackStepUntilInfinityArrowIsCastAsync()
    {
        var player = await this.CreateOfflinePlayerAsync().ConfigureAwait(false);
        await player.PlayerState.TryAdvanceToAsync(PlayerState.EnteredWorld).ConfigureAwait(false);
        var infinityArrow = await BuffHandlerTests.AddInfinityArrowAsync(player).ConfigureAwait(false);
        player.MuHelperSettings = new MuHelperSettings { BuffSkill0Id = infinityArrow.Number };
        player.Attributes![Stats.CurrentHealth] = 100;
        player.Attributes[Stats.CurrentMana] = 10;
        player.Attributes.AddElement(new ConstantElement(1), Stats.AmmunitionConsumptionRate);
        var inventory = player.Inventory!;
        await inventory.AddItemAsync(InventoryConstants.RightHandSlot, AmmunitionHandlerTests.CreateItem(5, isAmmunition: false, InventoryConstants.RightHandSlot)).ConfigureAwait(false);
        await inventory.AddItemAsync(30, AmmunitionHandlerTests.CreateItem(15, isAmmunition: true, InventoryConstants.LeftHandSlot)).ConfigureAwait(false);

        var helper = new OfflinePlayerMuHelper(player);
        try
        {
            helper.Start();
            await Task.Delay(2000).ConfigureAwait(false);
            Assert.That(inventory.EquippedAmmunitionItem, Is.Null);

            player.Attributes[Stats.CurrentMana] = 60;
            Assert.That(() => inventory.EquippedAmmunitionItem, Is.Not.Null.After(5000, 100));
            Assert.That(player.MagicEffectList.HasEffect(infinityArrow.MagicEffectDef!), Is.True);
        }
        finally
        {
            await helper.DisposeAsync().ConfigureAwait(false);
            await player.MagicEffectList.ClearAllEffectsAsync().ConfigureAwait(false);
        }
    }

    /// <summary>
    /// The running helper buffs while it should wait before hunting, but it doesn't reach its attack step (which starts
    /// with loading the bow). Afterwards it isn't asked again.
    /// </summary>
    [Test]
    public async ValueTask BuffsButDoesNotHuntWhileItShouldWaitAsync()
    {
        var player = await this.CreateOfflinePlayerAsync().ConfigureAwait(false);
        await player.PlayerState.TryAdvanceToAsync(PlayerState.EnteredWorld).ConfigureAwait(false);
        var infinityArrow = await BuffHandlerTests.AddInfinityArrowAsync(player).ConfigureAwait(false);
        player.MuHelperSettings = new MuHelperSettings { BuffSkill0Id = infinityArrow.Number };
        player.Attributes![Stats.CurrentHealth] = 100;
        player.Attributes[Stats.CurrentMana] = 60;
        player.Attributes.AddElement(new ConstantElement(1), Stats.AmmunitionConsumptionRate);
        var inventory = player.Inventory!;
        await inventory.AddItemAsync(InventoryConstants.RightHandSlot, AmmunitionHandlerTests.CreateItem(5, isAmmunition: false, InventoryConstants.RightHandSlot)).ConfigureAwait(false);
        await inventory.AddItemAsync(30, AmmunitionHandlerTests.CreateItem(15, isAmmunition: true, InventoryConstants.LeftHandSlot)).ConfigureAwait(false);
        var shouldWait = true;
        player.ShouldWaitBeforeHunting = () => shouldWait;

        var helper = new OfflinePlayerMuHelper(player);
        try
        {
            helper.Start();
            Assert.That(() => player.MagicEffectList.HasEffect(infinityArrow.MagicEffectDef!), Is.True.After(5000, 100));
            await Task.Delay(1500).ConfigureAwait(false);
            Assert.That(inventory.EquippedAmmunitionItem, Is.Null);

            shouldWait = false;
            Assert.That(() => inventory.EquippedAmmunitionItem, Is.Not.Null.After(5000, 100));
            Assert.That(player.ShouldWaitBeforeHunting, Is.Null);
        }
        finally
        {
            await helper.DisposeAsync().ConfigureAwait(false);
            await player.MagicEffectList.ClearAllEffectsAsync().ConfigureAwait(false);
        }
    }

    private async ValueTask<OfflinePlayer> CreateOfflinePlayerAsync()
    {
        return await PlayerTestHelper.CreateOfflineLevelingPlayerAsync(this._gameContext).ConfigureAwait(false);
    }

}
