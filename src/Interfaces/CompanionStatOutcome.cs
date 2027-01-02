// <copyright file="CompanionStatOutcome.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Interfaces;

using System.Text.Json.Serialization;

/// <summary>
/// The outcome of assigning level up points.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<CompanionStatOutcome>))]
public enum CompanionStatOutcome
{
    /// <summary>
    /// The points were assigned.
    /// </summary>
    Assigned,

    /// <summary>
    /// The character has fewer free points.
    /// </summary>
    NotEnoughPoints,

    /// <summary>
    /// The stat already has its maximum value.
    /// </summary>
    MaximumReached,

    /// <summary>
    /// The class of the character doesn't have this stat.
    /// </summary>
    StatNotAvailable,

    /// <summary>
    /// The stat has another value than the player saw, e.g. because the same request was sent twice.
    /// </summary>
    ValueChanged,

    /// <summary>
    /// The character is in a mini game, where points can't be assigned in bulk, like with the chat commands.
    /// </summary>
    InMiniGame,

    /// <summary>
    /// The account is logged in, but not with this character in the game world, e.g. at the character selection.
    /// Its characters are loaded there, so a change in the database would be overwritten.
    /// </summary>
    Busy,
}
