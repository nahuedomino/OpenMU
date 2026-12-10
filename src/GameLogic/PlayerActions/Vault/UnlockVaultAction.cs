// <copyright file="UnlockVaultAction.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Vault;

using MUnique.OpenMU.GameLogic.Views.Vault;

/// <summary>
/// Action which unlocks the vault of a player, if the correct pin is provided.
/// </summary>
public class UnlockVaultAction
{
    private readonly LoginThrottle _throttle;

    /// <summary>
    /// Initializes a new instance of the <see cref="UnlockVaultAction"/> class.
    /// </summary>
    /// <param name="throttle">The wrong pin throttle; <c>null</c> for <see cref="LoginThrottle.VaultPin"/>.</param>
    public UnlockVaultAction(LoginThrottle? throttle = null)
    {
        this._throttle = throttle ?? LoginThrottle.VaultPin;
    }

    /// <summary>
    /// Unlocks the vault of a player, if the correct pin is provided.
    /// MU Volta: after <see cref="LoginThrottle.MaximumFailedAttempts"/> wrong pins, every pin is refused for
    /// <see cref="LoginThrottle.LockoutDuration"/>, so the 10,000 pins can't be tried one after another.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="pin">The pin.</param>
    public async ValueTask UnlockVaultAsync(Player player, string pin)
    {
        VaultLockChangeResult result;
        var loginName = player.Account?.LoginName ?? string.Empty;
        if (player.Account is null || this._throttle.IsLockedOut(loginName))
        {
            player.Logger.LogWarning("Vault unlock refused, too many wrong pins, account: [{Account}].", loginName);
            result = VaultLockChangeResult.UnlockFailedByWrongPin;
        }
        else if (player.Account.VaultPassword == pin)
        {
            this._throttle.RecordSuccess(loginName);
            player.IsVaultLocked = false;
            result = VaultLockChangeResult.Unlocked;
        }
        else
        {
            if (this._throttle.RecordFailure(loginName))
            {
                player.Logger.LogWarning("Vault pin locked for {Minutes} minutes after {Attempts} wrong pins, account: [{Account}].", LoginThrottle.LockoutDuration.TotalMinutes, LoginThrottle.MaximumFailedAttempts, loginName);
            }

            result = VaultLockChangeResult.UnlockFailedByWrongPin;
        }

        await player.InvokeViewPlugInAsync<IShowVaultLockChangeResponse>(p => p.ShowResponseAsync(result)).ConfigureAwait(false);
    }
}
