// <copyright file="CharacterLevelEditor.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Administration;

using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.Persistence;

/// <summary>
/// Sets the level of a stored (offline) character the way a game master thinks about it: a level and how far the
/// experience bar of that level is filled. The experience and the free level up points follow from it.
/// </summary>
/// <remarks>
/// The level is a stat attribute of its own; the experience only fills the bar between this level and the next one.
/// That's why changing only the experience in the admin panel doesn't change the level (MU Volta, 2026-12-13).
/// </remarks>
public static class CharacterLevelEditor
{
    /// <summary>
    /// Creates the experience table of the configuration: the entry at index L is the experience a character
    /// has when it reaches level L.
    /// </summary>
    /// <param name="configuration">The game configuration.</param>
    /// <returns>The experience table.</returns>
    public static long[] CreateExperienceTable(GameConfiguration configuration)
        => GameContext.CreateExpTable(configuration.ExperienceFormula ?? GameContext.DefaultExperienceFormula, configuration.MaximumLevel);

    /// <summary>
    /// Gets the level of the character.
    /// </summary>
    /// <param name="character">The character.</param>
    /// <returns>The level; 1 if the character has no level attribute yet.</returns>
    public static int GetLevel(Character character)
        => FindAttribute(character, Stats.Level) is { } level ? (int)level.Value : 1;

    /// <summary>
    /// Gets how far the experience bar of the current level is filled.
    /// </summary>
    /// <param name="character">The character.</param>
    /// <param name="experienceTable">The experience table.</param>
    /// <returns>The filled part in percent, 0 to 99.</returns>
    public static int GetBarPercent(Character character, long[] experienceTable)
    {
        var level = GetLevel(character);
        if (level < 1 || level + 1 >= experienceTable.Length)
        {
            return 0;
        }

        var start = experienceTable[level];
        var range = experienceTable[level + 1] - start;
        if (range <= 0)
        {
            return 0;
        }

        return (int)Math.Clamp((character.Experience - start) * 100 / range, 0, 99);
    }

    /// <summary>
    /// Sets the level and the filled part of the experience bar, and adds (or removes) the level up points of the
    /// gained (or lost) levels. Free points never go below 0; points which were already spent on stats stay.
    /// </summary>
    /// <param name="context">The persistence context, to create the level attribute if the character has none.</param>
    /// <param name="character">The character.</param>
    /// <param name="level">The new level, 1 to the maximum level.</param>
    /// <param name="barPercent">The filled part of the experience bar, 0 to 99.</param>
    /// <param name="experienceTable">The experience table.</param>
    /// <param name="maximumLevel">The maximum level of the configuration.</param>
    /// <returns>The added level up points; negative if points were removed.</returns>
    public static int SetLevel(IContext context, Character character, int level, int barPercent, long[] experienceTable, int maximumLevel)
    {
        level = Math.Clamp(level, 1, Math.Min(maximumLevel, experienceTable.Length - 2));
        barPercent = Math.Clamp(barPercent, 0, 99);

        var oldLevel = GetLevel(character);
        if (FindAttribute(character, Stats.Level) is { } levelAttribute)
        {
            levelAttribute.Value = level;
        }
        else
        {
            var definition = character.CharacterClass?.StatAttributes.FirstOrDefault(a => Stats.Level.Equals(a.Attribute))?.Attribute ?? Stats.Level;
            character.Attributes.Add(context.CreateNew<StatAttribute>(definition, level));
        }

        var start = experienceTable[level];
        var range = experienceTable[level + 1] - start;
        // Rounded up, so that reading the bar back gives the same percent.
        character.Experience = start + (((range * barPercent) + 99) / 100);

        var pointsPerLevel = (int)(FindAttribute(character, Stats.PointsPerLevelUp)?.Value
            ?? character.CharacterClass?.StatAttributes.FirstOrDefault(a => Stats.PointsPerLevelUp.Equals(a.Attribute))?.BaseValue
            ?? 0);
        var oldPoints = character.LevelUpPoints;
        character.LevelUpPoints = Math.Max(0, oldPoints + ((level - oldLevel) * pointsPerLevel));
        return character.LevelUpPoints - oldPoints;
    }

    private static StatAttribute? FindAttribute(Character character, AttributeDefinition definition)
        => character.Attributes.FirstOrDefault(a => definition.Equals(a.Definition));
}
