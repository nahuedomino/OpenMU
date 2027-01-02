// <copyright file="CompanionStatRules.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Administration;

using MUnique.OpenMU.Interfaces;

/// <summary>
/// The rules for assigning level up points through a companion app, for characters in the game and saved ones.
/// </summary>
public static class CompanionStatRules
{
    /// <summary>
    /// Checks if the points can be assigned.
    /// </summary>
    /// <param name="character">The character.</param>
    /// <param name="stat">The stat.</param>
    /// <param name="amount">The amount of points.</param>
    /// <returns>The reason why not; <c>null</c>, if they can be assigned.</returns>
    public static CompanionStatOutcome? Check(CompanionCharacter character, CompanionStat stat, int amount)
    {
        if (character.Stats.FirstOrDefault(s => s.Stat == stat) is not { } value)
        {
            return CompanionStatOutcome.StatNotAvailable;
        }

        if (value.Value >= value.Maximum)
        {
            return CompanionStatOutcome.MaximumReached;
        }

        return character.FreePoints < amount ? CompanionStatOutcome.NotEnoughPoints : null;
    }

    /// <summary>
    /// Assigns the points to a saved character which isn't in the game.
    /// </summary>
    /// <param name="character">The character.</param>
    /// <param name="experienceTable">The experience table.</param>
    /// <param name="stat">The stat.</param>
    /// <param name="amount">The amount of points.</param>
    /// <returns>The result.</returns>
    public static CompanionStatResult Assign(Character character, long[] experienceTable, CompanionStat stat, ushort amount)
    {
        var before = CompanionCharacterReader.Read(character, experienceTable);
        if (Check(before, stat, amount) is { } refusal)
        {
            return new(refusal, 0, before);
        }

        var definition = CompanionCharacterReader.GetAttribute(stat);
        if (character.Attributes.FirstOrDefault(a => definition.Equals(a.Definition)) is not { } attribute)
        {
            return new(CompanionStatOutcome.StatNotAvailable, 0, before);
        }

        var value = before.Stats.First(s => s.Stat == stat);
        var assigned = value.Maximum is { } maximum ? Math.Min(amount, maximum - value.Value) : amount;
        attribute.Value += assigned;
        character.LevelUpPoints -= assigned;
        return new(CompanionStatOutcome.Assigned, assigned, CompanionCharacterReader.Read(character, experienceTable));
    }
}
