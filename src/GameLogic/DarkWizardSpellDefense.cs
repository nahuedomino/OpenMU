// <copyright file="DarkWizardSpellDefense.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

using MUnique.OpenMU.DataModel.Configuration;

/// <summary>
/// A player's defense takes at most half of the damage of a Dark Wizard's spell (MU Volta, 2026-12-04).
/// A PvP hit log of a level 50 Dark Wizard (Angelic Staff +1) showed Flame hitting a Dark Knight (defense 93) for
/// 14 on average, about 7 per cast, while it hit a Magic Gladiator (defense 59) for 43 and an Elf (76) for 32:
/// the flat defense was about as high as the spell's damage. Now a spell keeps at least 50 % of its damage before
/// defense; a target whose defense is lower than that pays its full defense as before. Monsters, the Magic
/// Gladiator's spells and physical skills are unchanged.
/// </summary>
public static class DarkWizardSpellDefense
{
    /// <summary>
    /// The part of the damage which is kept at least.
    /// </summary>
    public const double MinimumDamageFactor = 0.5;

    private const byte DarkWizard = 0;
    private const byte SoulMaster = 2;
    private const byte GrandMaster = 3;

    /// <summary>
    /// Subtracts the defense from the damage of a hit.
    /// </summary>
    /// <param name="damage">The damage before defense.</param>
    /// <param name="defense">The defense of the target.</param>
    /// <param name="attackerClassNumber">The class number of the attacking player, <c>null</c> for others.</param>
    /// <param name="damageType">The damage type of the skill.</param>
    /// <param name="isPvp">Whether the target is a player.</param>
    /// <returns>The damage after defense.</returns>
    public static int Subtract(double damage, int defense, byte? attackerClassNumber, DamageType damageType, bool isPvp)
    {
        var result = damage - defense;
        if (isPvp
            && damageType == DamageType.Wizardry
            && attackerClassNumber is DarkWizard or SoulMaster or GrandMaster)
        {
            result = Math.Max(result, damage * MinimumDamageFactor);
        }

        return (int)result;
    }
}
