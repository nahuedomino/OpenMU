// <copyright file="CompanionCharacter.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Interfaces;

/// <summary>
/// The state of a character, as its player sees it in a companion app.
/// </summary>
/// <param name="Name">The name.</param>
/// <param name="ClassName">The name of the character class.</param>
/// <param name="ClassNumber">The number of the character class.</param>
/// <param name="State">What the character currently does.</param>
/// <param name="Level">The level.</param>
/// <param name="LevelPercent">How far the experience bar of the level is filled, 0 to 99.</param>
/// <param name="MasterLevel">The master level.</param>
/// <param name="Resets">The resets.</param>
/// <param name="FreePoints">The free level up points.</param>
/// <param name="MasterPoints">The free master level up points.</param>
/// <param name="Money">The money in the inventory.</param>
/// <param name="MapNumber">The number of the map.</param>
/// <param name="MapName">The name of the map.</param>
/// <param name="X">The horizontal position.</param>
/// <param name="Y">The vertical position.</param>
/// <param name="Health">The current health; <c>null</c>, when the character isn't in the game.</param>
/// <param name="MaximumHealth">The maximum health; <c>null</c>, when the character isn't in the game.</param>
/// <param name="Stats">The stats to which points can be assigned.</param>
/// <param name="OfflineLeveling">The offline leveling session, if there is one.</param>
public sealed record CompanionCharacter(
    string Name,
    string ClassName,
    byte ClassNumber,
    CompanionCharacterState State,
    int Level,
    int LevelPercent,
    int MasterLevel,
    int Resets,
    int FreePoints,
    int MasterPoints,
    int Money,
    short? MapNumber,
    string? MapName,
    byte X,
    byte Y,
    int? Health,
    int? MaximumHealth,
    IReadOnlyList<CompanionStatValue> Stats,
    CompanionOfflineLeveling? OfflineLeveling);
