// <copyright file="RageSkillAttackAction.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Skills;

using System.Runtime.CompilerServices;
using MUnique.OpenMU.GameLogic.Views;
using MUnique.OpenMU.GameLogic.Views.World;
using MUnique.OpenMU.Pathfinding;

/// <summary>
/// Action for rage attacks.
/// </summary>
public class RageSkillAttackAction
{
    /// <summary>
    /// The maximum number of targets per attack.
    /// </summary>
    public const int MaximumTargetsPerAttack = 5;

    /// <summary>
    /// The number of tiles the explicit target may be farther away than the skill range.
    /// The client decides the range on its own view of the positions, which can lag a tile
    /// or two behind the server (moving monsters, walking player). It is an empirical margin
    /// for that drift, not a value taken from the original game.
    /// </summary>
    public const byte RangeTolerance = 2;

    /// <summary>
    /// The number of hits per target.
    /// </summary>
    public const int HitsPerTarget = 2;

    /// <summary>
    /// The number of hits of Dark Side against a player (MU Volta, 2026-12-05).
    /// A duel log (2026-12-05 03:58-05:02 CET) showed Dark Side at about 300 damage per cast against Dragon Roar's
    /// 730 (2 hits of 211 vs. 2-4 hits of 271). User's choice: 4 hits against players, monsters keep 2.
    /// </summary>
    public const int DarkSideHitsAgainstPlayers = 4;

    /// <summary>
    /// The skill number of Dark Side.
    /// </summary>
    public const short DarkSideNumber = 263;

    /// <summary>
    /// The skill number of the Dark Side Strengthener (master skill).
    /// </summary>
    public const short DarkSideStrengthenerNumber = 559;

    /// <summary>
    /// The skill number of Chain Drive.
    /// </summary>
    public const short ChainDriveNumber = 262;

    /// <summary>
    /// The skill number of the Chain Drive Strengthener (master skill).
    /// </summary>
    public const short ChainDriveStrengthenerNumber = 558;

    /// <summary>
    /// The minimum time between two dashes of the same player. The Chain Drive animation is longer,
    /// so a normal fighter never hits it; it stops repeated requests from moving a player around for free,
    /// because the cast request doesn't consume mana itself.
    /// </summary>
    public static readonly TimeSpan MinimumDashInterval = TimeSpan.FromMilliseconds(500);

    private static readonly ConditionalWeakTable<Player, StrongBox<DateTime>> LastDashes = new();

    /// <summary>
    /// Determines whether the skill dashes the fighter next to its target before the hits, like Chain Drive.
    /// </summary>
    /// <param name="skillNumber">The skill number.</param>
    /// <returns><c>true</c> if the skill dashes to the target; otherwise, <c>false</c>.</returns>
    public static bool DashesToTarget(short skillNumber) => skillNumber is ChainDriveNumber or ChainDriveStrengthenerNumber;

    /// <summary>
    /// Gets the tile where a dash from <paramref name="from"/> to <paramref name="target"/> lands:
    /// the tile next to the target which is nearest to the fighter, so it ends up in front of the target.
    /// </summary>
    /// <param name="from">The fighter's position.</param>
    /// <param name="target">The target's position.</param>
    /// <param name="canLandOn">Whether the fighter can stand on a tile.</param>
    /// <returns>The landing tile, or <c>null</c> if the fighter is already next to the target or no tile next to it fits.</returns>
    public static Point? GetDashLanding(Point from, Point target, Func<Point, bool> canLandOn)
    {
        if (Math.Abs(from.X - target.X) <= 1 && Math.Abs(from.Y - target.Y) <= 1)
        {
            return null;
        }

        var candidates = new List<Point>(8);
        for (int dx = -1; dx <= 1; dx++)
        {
            for (int dy = -1; dy <= 1; dy++)
            {
                var x = target.X + dx;
                var y = target.Y + dy;
                if ((dx == 0 && dy == 0) || x is < 0 or > byte.MaxValue || y is < 0 or > byte.MaxValue)
                {
                    continue;
                }

                candidates.Add(new Point((byte)x, (byte)y));
            }
        }

        foreach (var candidate in candidates.OrderBy(c => c.EuclideanDistanceSquaredTo(from)).ThenBy(c => c.X).ThenBy(c => c.Y))
        {
            if (canLandOn(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    /// <summary>
    /// Dashes the player next to the target if the skill does that (Chain Drive), before its hits.
    /// The player is moved instantly on the server; the game clients of the player and the observers
    /// slide the character from where it's drawn to the new tile.
    /// </summary>
    /// <param name="player">The attacking player.</param>
    /// <param name="target">The explicit target.</param>
    /// <param name="skillEntry">The used skill.</param>
    /// <returns><c>true</c> if the player dashed; otherwise, <c>false</c>.</returns>
    /// <remarks>
    /// The cast request itself doesn't consume mana and AG (the hits do), but the player needs to have them,
    /// so the dash can't be used for free movement.
    /// </remarks>
    public static async ValueTask<bool> TryDashToTargetAsync(Player player, IAttackable target, SkillEntry skillEntry)
    {
        if (skillEntry.Skill is not { } skill
            || !DashesToTarget(skill.Number)
            || player.CurrentMap is not { } map
            || target.CurrentMap != map
            || !target.IsActive()
            || player.IsTeleporting
            || !target.IsInRange(player.Position, skill.Range + RangeTolerance))
        {
            return false;
        }

        if (!player.CanConsumeForSkill(skillEntry)
            || !await AttackActionValidator.CanAttackAsync(player, skill).ConfigureAwait(false))
        {
            return false;
        }

        var now = DateTime.UtcNow;
        var lastDash = LastDashes.GetValue(player, _ => new StrongBox<DateTime>(DateTime.MinValue));
        if (now - lastDash.Value < MinimumDashInterval)
        {
            return false;
        }

        var from = player.Position;
        var terrain = map.Terrain;
        var landing = GetDashLanding(
            from,
            target.Position,
            p => terrain.WalkMap[p.X, p.Y] && !terrain.SafezoneMap[p.X, p.Y] && terrain.HasLineOfSight(from, p));
        if (landing is null)
        {
            return false;
        }

        lastDash.Value = now;
        await player.MoveAsync(landing.Value).ConfigureAwait(false);
        return true;
    }

    /// <summary>
    /// Selects the targets of a rage attack: the explicit target first, then the
    /// nearest other monsters around the <paramref name="searchCenter"/>.
    /// </summary>
    /// <param name="player">The attacking player.</param>
    /// <param name="explicitTarget">The explicit target, if any.</param>
    /// <param name="searchCenter">The point around which the additional targets are searched.</param>
    /// <param name="candidates">The attackables in range of the <paramref name="searchCenter"/>.</param>
    /// <returns>The selected targets, at most <see cref="MaximumTargetsPerAttack"/>.</returns>
    public static List<IAttackable> SelectTargets(IAttackable player, IAttackable? explicitTarget, Point searchCenter, IEnumerable<IAttackable> candidates)
    {
        var targets = new List<IAttackable>(MaximumTargetsPerAttack);
        if (explicitTarget is not null)
        {
            targets.Add(explicitTarget);
        }

        targets.AddRange(
            candidates
                .Where(t => t != explicitTarget && t != player)
                .Where(t => t is not Player)
                .OrderBy(t => t.GetDistanceTo(searchCenter))
                .Take(MaximumTargetsPerAttack - targets.Count));
        return targets;
    }

    /// <summary>
    /// Attacks the target with a rage skill.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="explicitTargetId">The explicit target identifier.</param>
    /// <param name="skillId">The skill identifier.</param>
    public async ValueTask AttackAsync(Player player, ushort explicitTargetId, ushort skillId)
    {
        if (player.CurrentMap is not { } map)
        {
            // The player is changing the map, e.g. by a warp.
            return;
        }

        var explicitTarget = player.GetObject(explicitTargetId) as IAttackable;
        if (player.SkillList is null || player.SkillList.GetSkill(skillId) is not { Skill: { } usedSkill } skill)
        {
            return;
        }

        if (explicitTarget is not null && !explicitTarget.IsActive())
        {
            explicitTarget = null;
        }

        if (explicitTarget is not null && !explicitTarget.IsInRange(player.Position, usedSkill.Range + RangeTolerance))
        {
            if (explicitTarget is not ISupportWalk { IsWalking: true })
            {
                await player.InvokeViewPlugInAsync<IObjectMovedPlugIn>(p => p.ObjectMovedAsync(explicitTarget, MoveType.Instant)).ConfigureAwait(false);
            }

            explicitTarget = null;
        }

        // The additional targets are searched around the explicit target, so the skill also hits
        // a group of monsters when the fighter attacks it from the maximum distance.
        var searchCenter = explicitTarget?.Position ?? player.Position;
        var targets = SelectTargets(
            player,
            explicitTarget,
            searchCenter,
            map.GetAttackablesInRange(searchCenter, usedSkill.Range).Where(t => t.IsActive()));

        await player.InvokeViewPlugInAsync<IShowRageAttackRangePlugIn>(p => p.ShowRageAttackRangeAsync(skillId, targets)).ConfigureAwait(false);

        if (!targets.Any())
        {
            return;
        }

        if (!await AttackActionValidator.CanAttackAsync(player, usedSkill).ConfigureAwait(false))
        {
            return;
        }

        // Enough mana, AG etc? Validated last, like the other skill actions, so a rejected attack doesn't consume resources.
        if (!await player.TryConsumeForSkillAsync(skill).ConfigureAwait(false))
        {
            return;
        }

        if (explicitTarget is null)
        {
            await player.ForEachWorldObserverAsync<IShowRageAttackPlugIn>(p => p.ShowAttackAsync(player, targets.First(), skillId), true).ConfigureAwait(false);
        }

        bool isCombo = false;
        if (player.ComboState is { } comboState)
        {
            isCombo = await comboState.RegisterSkillAsync(skill.Skill).ConfigureAwait(false);
            if (isCombo)
            {
                await player.ForEachWorldObserverAsync<IShowSkillAnimationPlugIn>(p => p.ShowComboAnimationAsync(player, explicitTarget), true).ConfigureAwait(false);
            }
        }

        _ = this.RunAttacksAsync(player, skill, targets, isCombo);
    }

    /// <summary>
    /// Gets the number of hits of a rage skill on one target.
    /// </summary>
    /// <param name="skillNumber">The number of the skill.</param>
    /// <param name="targetIsPlayer">Whether the target is a player.</param>
    /// <returns>The number of hits.</returns>
    public static int GetHitsPerTarget(short skillNumber, bool targetIsPlayer)
        => targetIsPlayer && skillNumber is DarkSideNumber or DarkSideStrengthenerNumber
            ? DarkSideHitsAgainstPlayers
            : HitsPerTarget;

    private async ValueTask RunAttacksAsync(Player player, SkillEntry skill, List<IAttackable> targets, bool isCombo)
    {
        try
        {
            var skillNumber = skill.Skill?.Number ?? 0;
            var hits = targets.Select(t => GetHitsPerTarget(skillNumber, t is Player)).ToList();
            var rounds = hits.Count > 0 ? hits.Max() : 0;
            for (int i = 0; i < rounds; i++)
            {
                await Task.Delay(200).ConfigureAwait(false);
                for (int t = 0; t < targets.Count; t++)
                {
                    if (i < hits[t])
                    {
                        await targets[t].AttackByAsync(player, skill, isCombo).ConfigureAwait(false);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            player.Logger.LogError(ex, "Error running rage attack.");
        }
    }
}