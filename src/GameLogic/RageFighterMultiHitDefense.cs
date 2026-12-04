// <copyright file="RageFighterMultiHitDefense.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

/// <summary>
/// The Rage Fighter's multi-hit skills subtract only part of a player's defense on each hit (MU Volta).
/// 2026-12-04 00:57 CET: half the defense for all of them. A PvP hit log showed the full defense taken from each
/// of the 4 to 8 hits: a level 250 Vitality Rage Fighter hit an Agility Elf (defense 227) for about 95 per hit.
/// 2026-12-04 retest (22:52-23:12 CET): the Vitality skills became too strong (RFV400 kills a DK400 in 4.8 Chain
/// Drives, the DK needs 11.5 hits) and go to 65 %, while Dark Side, the Agility skill, still took the full defense
/// (131 per hit against RFV250, 55 against a level 240 Dark Lord) and now takes half, like Dragon Roar.
/// A single-hit skill pays the defense only once. Monsters keep the full defense.
/// </summary>
public static class RageFighterMultiHitDefense
{
    /// <summary>
    /// The factor of a player's defense for the Vitality skills (Killing Blow, Beast Uppercut, Chain Drive, Phoenix Shot).
    /// </summary>
    public const double VitalitySkillFactor = 0.65;

    /// <summary>
    /// The factor of a player's defense for Dark Side (Agility) and Dragon Roar (Energy).
    /// </summary>
    public const double HalfFactor = 0.5;

    private static readonly Dictionary<short, double> Factors = new()
    {
        [260] = VitalitySkillFactor, // Killing Blow
        [261] = VitalitySkillFactor, // Beast Uppercut
        [262] = VitalitySkillFactor, // Chain Drive
        [270] = VitalitySkillFactor, // Phoenix Shot
        [551] = VitalitySkillFactor, // Killing Blow Strengthener
        [552] = VitalitySkillFactor, // Beast Uppercut Strengthener
        [554] = VitalitySkillFactor, // Killing Blow Mastery
        [555] = VitalitySkillFactor, // Beast Uppercut Mastery
        [558] = VitalitySkillFactor, // Chain Drive Strengthener
        [263] = HalfFactor, // Dark Side
        [559] = HalfFactor, // Dark Side Strengthener
        [264] = HalfFactor, // Dragon Roar
        [560] = HalfFactor, // Dragon Roar Strengthener
    };

    /// <summary>
    /// Gets the factor of the defender's defense for a hit.
    /// </summary>
    /// <param name="skillNumber">The number of the skill, <c>null</c> without a skill.</param>
    /// <param name="isPvp">Whether the target is a player.</param>
    /// <returns>The factor for a Rage Fighter multi-hit skill against a player, else 1.</returns>
    public static double Of(short? skillNumber, bool isPvp)
        => isPvp && skillNumber is { } number && Factors.TryGetValue(number, out var factor) ? factor : 1.0;
}
