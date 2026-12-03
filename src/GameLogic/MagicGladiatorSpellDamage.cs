// <copyright file="MagicGladiatorSpellDamage.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

using MUnique.OpenMU.DataModel.Configuration;

/// <summary>
/// The Magic Gladiator's spells (every wizardry skill: Blast, Gigantic Storm, Ice, Lightning, Poison, ...) deal half
/// damage, against players and monsters (MU Volta, 2026-12-04). The class has a skill damage multiplier of 2 for
/// its sword skills, which also applied to its spells, while a Dark Wizard casts them with 1; this factor brings the
/// spells back to 1x. Before: 0.75 against players only (Blast and Gigantic Storm 2026-12-01, all spells 2026-12-02
/// after a PvP test where Lightning hit a Summoner of the same level about 3x harder than she hit back).
/// The Dark Wizard has the same skills and keeps their damage, so this depends on the caster's class and can't be
/// a skill attribute. Physical skills (Fire Slash, Flame Strike, Power Slash) keep their damage.
/// </summary>
public static class MagicGladiatorSpellDamage
{
    /// <summary>
    /// The damage factor of the spells.
    /// </summary>
    public const double Factor = 0.5;

    private const byte MagicGladiator = 12;
    private const byte DuelMaster = 13;

    /// <summary>
    /// Gets the damage factor of a skill hit.
    /// </summary>
    /// <param name="attackerClassNumber">The class number of the attacking player, <c>null</c> for others.</param>
    /// <param name="damageType">The damage type of the skill.</param>
    /// <returns><see cref="Factor"/> for the spells of a Magic Gladiator, else 1.</returns>
    public static double Of(byte? attackerClassNumber, DamageType damageType)
        => attackerClassNumber is MagicGladiator or DuelMaster && damageType == DamageType.Wizardry ? Factor : 1.0;
}
