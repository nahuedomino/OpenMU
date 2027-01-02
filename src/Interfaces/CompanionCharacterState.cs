// <copyright file="CompanionCharacterState.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Interfaces;

using System.Text.Json.Serialization;

/// <summary>
/// What a character currently does.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<CompanionCharacterState>))]
public enum CompanionCharacterState
{
    /// <summary>
    /// The character isn't in the game.
    /// </summary>
    Offline,

    /// <summary>
    /// The character is in the game with a connected client.
    /// </summary>
    Playing,

    /// <summary>
    /// The character keeps leveling without a client.
    /// </summary>
    OfflineLeveling,
}
