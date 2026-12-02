// <copyright file="AttackPrevention.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

using System.ComponentModel;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Asks the <see cref="IAttackPreventionPlugIn"/>s whether an attack or damage is prevented.
/// </summary>
public static class AttackPrevention
{
    /// <summary>
    /// Determines whether a plugin prevents the attacker from damaging the defender.
    /// </summary>
    /// <param name="plugInManager">The plugin manager, if available.</param>
    /// <param name="attacker">The attacker.</param>
    /// <param name="defender">The defender.</param>
    /// <returns><c>true</c>, if the damage is prevented; otherwise, <c>false</c>.</returns>
    public static bool IsPrevented(PlugInManager? plugInManager, IAttacker attacker, IAttackable defender)
    {
        if (plugInManager?.GetPlugInPoint<IAttackPreventionPlugIn>() is not { } plugInPoint)
        {
            return false;
        }

        var eventArgs = new CancelEventArgs();
        plugInPoint.CheckAttack(attacker, defender, eventArgs);
        return eventArgs.Cancel;
    }

    /// <summary>
    /// Determines whether the attacker may not damage or push the target: for a player target the same checks as
    /// <see cref="Player.IsHostileActionPrevented"/> (safezone, attack restriction and prevention plugins, disabled
    /// PvP), for other targets the <see cref="IAttackPreventionPlugIn"/>s. MU Volta: e.g. party members aren't hit by
    /// area skills, so they must neither block projectiles nor be pushed away.
    /// </summary>
    /// <param name="plugInManager">The plugin manager, if available.</param>
    /// <param name="attacker">The attacker.</param>
    /// <param name="target">The target.</param>
    /// <returns><c>true</c>, if the attacker may not damage the target; otherwise, <c>false</c>.</returns>
    public static bool IsHostileActionPrevented(PlugInManager? plugInManager, IAttacker attacker, IAttackable target)
    {
        return target is Player player
            ? player.IsHostileActionPrevented(attacker)
            : IsPrevented(plugInManager, attacker, target);
    }
}
