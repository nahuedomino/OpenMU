// <copyright file="RageFighterMultiHitDefense.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

/// <summary>
/// The Rage Fighter's multi-hit skills subtract only half of a player's defense on each hit (MU Volta, 2026-12-04).
/// A PvP hit log showed the full defense taken from each of the 4 to 8 hits: a level 250 Vitality Rage Fighter hit
/// an Agility Elf (defense 227) for about 95 per hit, about 370 damage per second, while the elf dealt about 1,390;
/// at 400 the gap was 1.5x (Vitality) to 5x (Energy) against a Magic Gladiator. A single-hit skill pays the
/// defense only once. Monsters keep the full defense.
/// </summary>
public static class RageFighterMultiHitDefense
{
    /// <summary>
    /// The factor of the defense against players.
    /// </summary>
    public const double Factor = 0.5;

    private static readonly HashSet<short> Skills =
    [
        260, // Killing Blow
        261, // Beast Uppercut
        262, // Chain Drive
        264, // Dragon Roar
        270, // Phoenix Shot
        551, // Killing Blow Strengthener
        552, // Beast Uppercut Strengthener
        554, // Killing Blow Mastery
        555, // Beast Uppercut Mastery
        558, // Chain Drive Strengthener
        560, // Dragon Roar Strengthener
    ];

    /// <summary>
    /// Gets the factor of the defender's defense for a hit.
    /// </summary>
    /// <param name="skillNumber">The number of the skill, <c>null</c> without a skill.</param>
    /// <param name="isPvp">Whether the target is a player.</param>
    /// <returns><see cref="Factor"/> for a Rage Fighter multi-hit skill against a player, else 1.</returns>
    public static double Of(short? skillNumber, bool isPvp)
        => isPvp && skillNumber is { } number && Skills.Contains(number) ? Factor : 1.0;
}
