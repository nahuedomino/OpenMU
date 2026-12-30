// <copyright file="DiscordLinkRewardResult.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Discord;

/// <summary>
/// The result of <see cref="DiscordLinkReward.GrantAsync"/>.
/// </summary>
public enum DiscordLinkRewardResult
{
    /// <summary>
    /// The reward was granted.
    /// </summary>
    Granted,

    /// <summary>
    /// The game account got the reward before.
    /// </summary>
    AccountAlreadyRewarded,

    /// <summary>
    /// The Discord user got the reward before, for another game account.
    /// </summary>
    UserAlreadyRewarded,
}
