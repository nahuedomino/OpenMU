// <copyright file="FollowUpHitDamage.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Skills;

/// <summary>
/// The damage factor of the follow-up hits of an area skill which hits a target more than once per cast.
/// MU Volta (2026-12-07): Fire Slash's second hit deals half damage (both hits at full damage were too strong).
/// </summary>
public static class FollowUpHitDamage
{
    /// <summary>
    /// The damage factor of Fire Slash's hits after the first one on the same target.
    /// </summary>
    public const double FireSlashFactor = 0.5;

    private const short FireSlash = 55;
    private const short FireSlashStrengthener = 490;

    /// <summary>
    /// Gets the damage factor of a hit.
    /// </summary>
    /// <param name="skillNumber">The number of the skill.</param>
    /// <param name="hitNumber">The number of the hit on the same target in this cast, starting at 1.</param>
    /// <returns><see cref="FireSlashFactor"/> for the follow-up hits of Fire Slash, else 1.</returns>
    public static double Of(short skillNumber, int hitNumber)
        => hitNumber > 1 && skillNumber is FireSlash or FireSlashStrengthener ? FireSlashFactor : 1.0;
}
