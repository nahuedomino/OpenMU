// <copyright file="CompanionOfflineLeveling.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Interfaces;

/// <summary>
/// The progress of an offline leveling session.
/// </summary>
/// <param name="StartedAtUtc">The time when it started.</param>
/// <param name="GainedLevels">The levels (or master levels) which the character gained since then.</param>
/// <param name="GainedExperience">The experience (normal and master) which the character gained since then.</param>
public sealed record CompanionOfflineLeveling(DateTime StartedAtUtc, int GainedLevels, long GainedExperience);
