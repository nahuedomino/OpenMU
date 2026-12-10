// <copyright file="VaultLockTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.ItemCrafting;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.PlayerActions;
using MUnique.OpenMU.GameLogic.PlayerActions.Vault;

/// <summary>
/// Tests for the vault pin (MU Volta): a new pin locks the vault at once, and closing the vault locks it again.
/// </summary>
[TestFixture]
public class VaultLockTests
{
    private const string AccountPassword = "secret12";
    private const string Pin = "7403";

    /// <summary>
    /// Verifies that setting a pin locks the vault right away, not only from the next login.
    /// </summary>
    [Test]
    public async ValueTask SettingAPinLocksTheVaultAsync()
    {
        var player = await CreatePlayerAsync().ConfigureAwait(false);

        await new SetVaultPinAction().SetPinAsync(player, Pin, AccountPassword).ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(player.Account!.VaultPassword, Is.EqualTo(Pin));
            Assert.That(player.IsVaultLocked, Is.True);
        });
    }

    /// <summary>
    /// Verifies that a wrong account password neither sets a pin nor locks the vault.
    /// </summary>
    [Test]
    public async ValueTask WrongAccountPasswordDoesNotLockTheVaultAsync()
    {
        var player = await CreatePlayerAsync().ConfigureAwait(false);

        await new SetVaultPinAction().SetPinAsync(player, Pin, "wrong").ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(player.Account!.VaultPassword, Is.Empty);
            Assert.That(player.IsVaultLocked, Is.False);
        });
    }

    /// <summary>
    /// Verifies that the pin unlocks the vault, and closing the vault window locks it again.
    /// </summary>
    [Test]
    public async ValueTask ClosingTheVaultLocksItAgainAsync()
    {
        var player = await CreatePlayerAsync().ConfigureAwait(false);
        await new SetVaultPinAction().SetPinAsync(player, Pin, AccountPassword).ConfigureAwait(false);
        await OpenVaultAsync(player).ConfigureAwait(false);

        await new UnlockVaultAction().UnlockVaultAsync(player, Pin).ConfigureAwait(false);
        Assert.That(player.IsVaultLocked, Is.False);

        await new CloseNpcDialogAction().CloseNpcDialogAsync(player).ConfigureAwait(false);
        Assert.That(player.IsVaultLocked, Is.True);
    }

    /// <summary>
    /// Verifies that five wrong pins lock the pin for 15 minutes: even the right pin is refused until then.
    /// </summary>
    [Test]
    public async ValueTask FiveWrongPinsRefuseEvenTheRightPinAsync()
    {
        var now = new DateTime(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc);
        var action = new UnlockVaultAction(new LoginThrottle(() => now));
        var player = await CreatePlayerAsync().ConfigureAwait(false);
        await new SetVaultPinAction().SetPinAsync(player, Pin, AccountPassword).ConfigureAwait(false);

        for (var i = 0; i < LoginThrottle.MaximumFailedAttempts; i++)
        {
            await action.UnlockVaultAsync(player, "0000").ConfigureAwait(false);
        }

        await action.UnlockVaultAsync(player, Pin).ConfigureAwait(false);
        Assert.That(player.IsVaultLocked, Is.True, "right pin during the lockout");

        now += LoginThrottle.LockoutDuration + TimeSpan.FromSeconds(1);
        await action.UnlockVaultAsync(player, Pin).ConfigureAwait(false);
        Assert.That(player.IsVaultLocked, Is.False, "right pin after the lockout");
    }

    /// <summary>
    /// Verifies that closing the vault leaves a vault without a pin unlocked.
    /// </summary>
    [Test]
    public async ValueTask ClosingAVaultWithoutPinKeepsItUnlockedAsync()
    {
        var player = await CreatePlayerAsync().ConfigureAwait(false);
        await OpenVaultAsync(player).ConfigureAwait(false);

        await new CloseNpcDialogAction().CloseNpcDialogAsync(player).ConfigureAwait(false);

        Assert.That(player.IsVaultLocked, Is.False);
    }

    /// <summary>
    /// Verifies that removing the pin unlocks the vault and closing it keeps it unlocked.
    /// </summary>
    [Test]
    public async ValueTask RemovingThePinKeepsTheVaultUnlockedAfterClosingAsync()
    {
        var player = await CreatePlayerAsync().ConfigureAwait(false);
        await new SetVaultPinAction().SetPinAsync(player, Pin, AccountPassword).ConfigureAwait(false);
        await OpenVaultAsync(player).ConfigureAwait(false);

        await new RemoveVaultPinAction().RemovePinAsync(player, AccountPassword).ConfigureAwait(false);
        await new CloseNpcDialogAction().CloseNpcDialogAsync(player).ConfigureAwait(false);

        Assert.That(player.IsVaultLocked, Is.False);
    }

    private static async ValueTask<Player> CreatePlayerAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        player.Account!.PasswordHash = BCrypt.Net.BCrypt.HashPassword(AccountPassword);
        player.Account.VaultPassword = string.Empty;
        player.IsVaultLocked = false;
        return player;
    }

    private static async ValueTask OpenVaultAsync(Player player)
    {
        var vault = new Mock<ItemStorage>();
        vault.SetupAllProperties();
        vault.Setup(v => v.Items).Returns(new List<Item>());
        Mock.Get(player.Account!).SetupProperty(account => account.Vault, vault.Object);
        var definition = new Mock<MonsterDefinition>();
        definition.SetupAllProperties();
        definition.Setup(d => d.ItemCraftings).Returns(new List<ItemCrafting>());
        definition.Object.NpcWindow = NpcWindow.VaultStorage;
        await new TalkNpcAction().TalkToNpcAsync(player, new NonPlayerCharacter(null!, definition.Object, null!)).ConfigureAwait(false);
        Assert.That(player.OpenedNpc, Is.Not.Null);
    }
}
