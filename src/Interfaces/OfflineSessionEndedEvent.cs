// <copyright file="OfflineSessionEndedEvent.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Interfaces;

/// <summary>
/// An offline leveling session of a player ended by itself.
/// </summary>
/// <param name="ServerId">The identifier of the game server.</param>
/// <param name="TimestampUtc">The timestamp, in UTC.</param>
/// <param name="LoginName">The login name of the account.</param>
/// <param name="CharacterName">The name of the character.</param>
/// <param name="Reason">The reason.</param>
/// <param name="Duration">How long the session lasted.</param>
/// <param name="Level">The level of the character, including its master level.</param>
/// <param name="GainedLevels">The gained levels, including master levels.</param>
public sealed record OfflineSessionEndedEvent(byte ServerId, DateTime TimestampUtc, string LoginName, string CharacterName, OfflineSessionEndReason Reason, TimeSpan Duration, int Level, int GainedLevels)
    : GameEvent(ServerId, TimestampUtc);
