// <copyright file="SkillReach.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Skills;

using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.Pathfinding;

/// <summary>
/// How far a player's skill reaches, enforced on the server (MU Volta): the skill range, one tile more while riding
/// the Dark Horse (the client adds the same), and one tile of slack because the server's positions trail the screen.
/// </summary>
public static class SkillReach
{
    /// <summary>
    /// The tiles the Dark Horse adds to a skill's range.
    /// </summary>
    public const int DarkHorseBonus = 1;

    /// <summary>
    /// The tiles allowed for positions which trail the client's screen.
    /// </summary>
    public const int LagSlack = 1;

    /// <summary>
    /// Gets the maximum distance of a target or an aimed point, including the slack.
    /// </summary>
    /// <param name="range">The skill range.</param>
    /// <param name="isRidingDarkHorse">If set to <c>true</c>, the player rides the Dark Horse.</param>
    /// <returns>The maximum distance.</returns>
    public static int GetMaximumDistance(int range, bool isRidingDarkHorse)
        => range + (isRidingDarkHorse ? DarkHorseBonus : 0) + LagSlack;

    /// <summary>
    /// Gets the maximum distance of a target or an aimed point of the player's skill, including the slack.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="skill">The skill.</param>
    /// <returns>The maximum distance.</returns>
    public static int GetMaximumDistance(Player player, Skill skill)
        => GetMaximumDistance(skill.Range, IsRidingDarkHorse(player));

    /// <summary>
    /// Determines whether the player rides the Dark Horse.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <returns><c>true</c>, if the Dark Horse is equipped.</returns>
    public static bool IsRidingDarkHorse(Player player) => player.Attributes?[Stats.IsHorseEquipped] > 0;

    /// <summary>
    /// Determines whether the skill hits around the point the client aims at, instead of around the caster.
    /// </summary>
    /// <param name="skill">The skill.</param>
    /// <returns><c>true</c>, if the skill hits around the aimed point.</returns>
    public static bool HitsAroundAimedPoint(Skill skill)
        => skill.AreaSkillSettings is { UseFrustumFilter: false } settings
           && (settings.UseTargetAreaFilter || settings.EffectRange > 0);

    /// <summary>
    /// Determines whether the aimed point of an area skill is within the player's reach.
    /// Skills which hit around the caster or in a frustum from it are bound by their range already.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="skill">The skill.</param>
    /// <param name="aimedPoint">The point the client aims at.</param>
    /// <returns><c>true</c>, if the point may be used.</returns>
    public static bool IsAimedPointInReach(Player player, Skill skill, Point aimedPoint)
        => !HitsAroundAimedPoint(skill) || player.IsInRange(aimedPoint, GetMaximumDistance(player, skill));
}
