// <copyright file="SkillCooldowns.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

using System.Collections.Frozen;
using MUnique.OpenMU.DataModel.Configuration;

/// <summary>
/// The least time between two casts of a skill by the same player (MU Volta).
/// Chaotic Diseier hit too often in PvP with a high attack speed, so it waits 0.5 s; the server accepts a cast
/// 50 ms early, so the network's jitter doesn't drop casts the client paced right. Sleep (and its master skill) waits
/// 10 s: its 5 s sleep plus the target's 5 s immunity.
/// </summary>
public static class SkillCooldowns
{
    /// <summary>
    /// The number of Chaotic Diseier (Dark Lord).
    /// </summary>
    public const short ChaoticDiseier = 238;

    /// <summary>
    /// The number of Sleep (Summoner).
    /// </summary>
    public const short Sleep = 219;

    /// <summary>
    /// The number of Sleep Strengthener (Summoner master skill that replaces Sleep).
    /// </summary>
    public const short SleepStrengthener = 454;

    /// <summary>
    /// How much earlier than its cooldown the server still accepts a cast.
    /// </summary>
    public static readonly TimeSpan Tolerance = TimeSpan.FromMilliseconds(50);

    private static readonly FrozenDictionary<short, TimeSpan> Cooldowns = new Dictionary<short, TimeSpan>
    {
        [ChaoticDiseier] = TimeSpan.FromMilliseconds(500),
        [Sleep] = TimeSpan.FromSeconds(10),
        [SleepStrengthener] = TimeSpan.FromSeconds(10),
    }.ToFrozenDictionary();

    /// <summary>
    /// Gets the cooldown of the skill; <see cref="TimeSpan.Zero"/> for none.
    /// </summary>
    /// <param name="skill">The skill.</param>
    /// <returns>The cooldown.</returns>
    public static TimeSpan Of(Skill skill) => Cooldowns.TryGetValue(skill.Number, out var cooldown) ? cooldown : TimeSpan.Zero;
}
