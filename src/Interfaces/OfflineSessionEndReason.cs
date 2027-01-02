// <copyright file="OfflineSessionEndReason.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Interfaces;

using System.Text.Json.Serialization;

/// <summary>
/// Why an offline leveling session ended.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<OfflineSessionEndReason>))]
public enum OfflineSessionEndReason
{
    /// <summary>
    /// The reason isn't known.
    /// </summary>
    Unknown,

    /// <summary>
    /// The player logged in again, or an administrator ended the session. Nobody is notified about it.
    /// </summary>
    Requested,

    /// <summary>
    /// The character died.
    /// </summary>
    Died,

    /// <summary>
    /// The character couldn't pay the costs of the MU Helper anymore.
    /// </summary>
    OutOfMoney,

    /// <summary>
    /// The maximum duration was reached.
    /// </summary>
    MaximumDuration,
}
