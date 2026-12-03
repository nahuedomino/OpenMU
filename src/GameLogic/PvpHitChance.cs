// <copyright file="PvpHitChance.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

/// <summary>
/// The chance of a player's hit to land on another player: attack rate / (attack rate + defense rate), like the
/// original server's PvP miss check at equal levels (MU Volta 2026-12-03). OpenMU used 1 - defense / attack, which
/// made low-Agility builds miss a lot: a level 200 Rage Fighter with 100 Agility hit a 300 Agility Dark Knight 38 %
/// of the time (62 % now), and every hit of Chain Drive or Multi-Shot rolls on its own.
/// </summary>
public static class PvpHitChance
{
    /// <summary>
    /// The lowest chance, as before.
    /// </summary>
    public const float Minimum = 0.03f;

    /// <summary>
    /// Gets the hit chance.
    /// </summary>
    /// <param name="attackRate">The attacker's PvP attack rate.</param>
    /// <param name="defenseRate">The defender's PvP defense rate.</param>
    /// <returns>The chance between <see cref="Minimum"/> and 1.</returns>
    public static float Of(float attackRate, float defenseRate)
    {
        if (attackRate <= 0)
        {
            return Minimum;
        }

        return Math.Clamp(attackRate / (attackRate + Math.Max(defenseRate, 0)), Minimum, 1.0f);
    }
}
