// <copyright file="MagicGladiatorPvpDamage.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

using MUnique.OpenMU.DataModel.Configuration;

/// <summary>
/// The Magic Gladiator's spells (every wizardry skill: Blast, Gigantic Storm, Ice, Lightning, Poison, ...) deal
/// 25 % less damage to players (MU Volta: Blast and Gigantic Storm 2026-12-01, all spells 2026-12-02 after a PvP
/// test where Lightning hit a Summoner of the same level about 3x harder than she hit back). The class gets 7 points
/// per level instead of 5, so an Energy MG has about 40 % more Energy than a Dark Wizard or Summoner of its level.
/// The Dark Wizard has the same skills and keeps their damage, so this depends on the caster's class and can't be
/// a skill attribute. Physical skills (Fire Slash, Flame Strike, Power Slash) keep their damage.
/// </summary>
public static class MagicGladiatorPvpDamage
{
    /// <summary>
    /// The damage factor of the spells against players.
    /// </summary>
    public const double Factor = 0.75;

    private const byte MagicGladiator = 12;
    private const byte DuelMaster = 13;

    /// <summary>
    /// Gets the damage factor of a skill hit.
    /// </summary>
    /// <param name="attackerClassNumber">The class number of the attacking player, <c>null</c> for others.</param>
    /// <param name="damageType">The damage type of the skill.</param>
    /// <param name="isPvp">Whether the target is a player.</param>
    /// <returns><see cref="Factor"/> for the spells of a Magic Gladiator against a player, else 1.</returns>
    public static double Of(byte? attackerClassNumber, DamageType damageType, bool isPvp)
        => isPvp && attackerClassNumber is MagicGladiator or DuelMaster && damageType == DamageType.Wizardry ? Factor : 1.0;
}
