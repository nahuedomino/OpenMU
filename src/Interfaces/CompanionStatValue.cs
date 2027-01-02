// <copyright file="CompanionStatValue.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Interfaces;

/// <summary>
/// The value of a stat, without the bonuses of items and buffs.
/// </summary>
/// <param name="Stat">The stat.</param>
/// <param name="Value">The value.</param>
/// <param name="Maximum">The maximum value, if there is one.</param>
public sealed record CompanionStatValue(CompanionStat Stat, int Value, int? Maximum);
