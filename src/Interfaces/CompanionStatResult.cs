// <copyright file="CompanionStatResult.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Interfaces;

/// <summary>
/// The result of assigning level up points.
/// </summary>
/// <param name="Outcome">The outcome.</param>
/// <param name="Assigned">The assigned points, which are fewer than requested when the stat reached its maximum.</param>
/// <param name="Character">The character after the change, if it's known.</param>
public sealed record CompanionStatResult(CompanionStatOutcome Outcome, int Assigned = 0, CompanionCharacter? Character = null);
