// <copyright file="IElementalEffectChancePlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlugIns;

using System.Runtime.InteropServices;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Changes the chance that a player's skill applies its elemental effect (e.g. the freeze of Ice Arrow) to a target.
/// The key is the skill number.
/// </summary>
[Guid("9A41D7E3-2C58-4B06-8F1D-6E3B0C92A475")]
[PlugInPoint("Elemental effect chance", "Changes the chance that a player's skill applies its elemental effect to a target.")]
public interface IElementalEffectChancePlugIn : IStrategyPlugIn<short>
{
    /// <summary>
    /// Gets the chance that the elemental effect of the skill is applied to the target.
    /// </summary>
    /// <param name="attacker">The attacker.</param>
    /// <param name="target">The target.</param>
    /// <param name="defaultChance">The chance OpenMU would use, from 0 to 1 (1 / (resistance + 1)).</param>
    /// <returns>The chance to use, from 0 to 1.</returns>
    double GetChance(IAttacker attacker, IAttackable target, double defaultChance);
}
