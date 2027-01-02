// <copyright file="CompanionStat.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Interfaces;

using System.Text.Json.Serialization;

/// <summary>
/// The stats to which a player can assign free level up points.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<CompanionStat>))]
public enum CompanionStat
{
    /// <summary>
    /// The strength.
    /// </summary>
    Strength,

    /// <summary>
    /// The agility.
    /// </summary>
    Agility,

    /// <summary>
    /// The vitality.
    /// </summary>
    Vitality,

    /// <summary>
    /// The energy.
    /// </summary>
    Energy,

    /// <summary>
    /// The leadership (command), which only some classes have.
    /// </summary>
    Leadership,
}
