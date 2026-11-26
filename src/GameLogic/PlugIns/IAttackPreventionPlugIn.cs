// <copyright file="IAttackPreventionPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlugIns;

using System.ComponentModel;
using System.Runtime.InteropServices;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Plugins which can prevent any attacker (player, pet, summon or monster) from damaging any target
/// (player or monster), including poison, bleeding and reflected damage.
/// </summary>
[Guid("4E7B2D91-3C58-4A0F-B6E2-9D1A8C5F7342")]
[PlugInPoint("Attack prevention", "Plugins which can prevent any attacker from damaging a player or monster, e.g. while a player leaves the game.")]
public interface IAttackPreventionPlugIn
{
    /// <summary>
    /// Checks if the attacker may damage the defender.
    /// </summary>
    /// <param name="attacker">The attacker: a player, a pet or summon, or a monster.</param>
    /// <param name="defender">The attacked object.</param>
    /// <param name="eventArgs">The event args. A plugin sets <see cref="CancelEventArgs.Cancel"/> to prevent the damage.</param>
    void CheckAttack(IAttacker attacker, IAttackable defender, CancelEventArgs eventArgs);
}
