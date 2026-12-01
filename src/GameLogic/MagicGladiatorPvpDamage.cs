// <copyright file="MagicGladiatorPvpDamage.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

/// <summary>
/// The Energy Magic Gladiator's area spells deal 25 % less damage to players (MU Volta, 2026-12-01).
/// Blast (Cometfall) is also a Dark Wizard skill, which keeps its damage, so this depends on the caster's class
/// and can't be a skill attribute.
/// </summary>
public static class MagicGladiatorPvpDamage
{
    /// <summary>
    /// The damage factor of the skills against players.
    /// </summary>
    public const double Factor = 0.75;

    private const byte MagicGladiator = 12;
    private const byte DuelMaster = 13;

    private static readonly IReadOnlySet<short> Skills = new HashSet<short>
    {
        13, // Blast (Cometfall)
        237, // Gigantic Storm
        484, // Blast Strengthener (Duel Master)
    };

    /// <summary>
    /// Gets the damage factor of a skill hit.
    /// </summary>
    /// <param name="attackerClassNumber">The class number of the attacking player, <c>null</c> for others.</param>
    /// <param name="skillNumber">The number of the skill.</param>
    /// <param name="isPvp">Whether the target is a player.</param>
    /// <returns><see cref="Factor"/> for the skills of a Magic Gladiator against a player, else 1.</returns>
    public static double Of(byte? attackerClassNumber, short skillNumber, bool isPvp)
        => isPvp && attackerClassNumber is MagicGladiator or DuelMaster && Skills.Contains(skillNumber) ? Factor : 1.0;
}
