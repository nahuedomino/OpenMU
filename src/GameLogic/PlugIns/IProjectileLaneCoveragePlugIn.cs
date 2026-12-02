// <copyright file="IProjectileLaneCoveragePlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlugIns;

using System.Runtime.InteropServices;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Decides whether a target of a multi-projectile skill (e.g. Triple Shot) is close enough to be hit by every
/// projectile, not only by the ones whose lane covers it. The key is the skill number.
/// </summary>
[Guid("3E8C1B57-6A2D-4F90-B4E1-9D7C2A05F318")]
[PlugInPoint("Projectile lane coverage", "Decides whether a target of a multi-projectile skill is close enough to be hit by every projectile.")]
public interface IProjectileLaneCoveragePlugIn : IStrategyPlugIn<short>
{
    /// <summary>
    /// Determines whether every projectile of the attack can hit the target. The target is already inside the
    /// skill's frustum.
    /// </summary>
    /// <param name="attacker">The attacker.</param>
    /// <param name="target">The target.</param>
    /// <param name="distance">The euclidean distance between attacker and target, in tiles.</param>
    /// <returns><c>true</c>, if every projectile can hit the target; otherwise the projectile lanes decide.</returns>
    bool IsCoveredByAllProjectiles(Player attacker, IAttackable target, double distance);
}
