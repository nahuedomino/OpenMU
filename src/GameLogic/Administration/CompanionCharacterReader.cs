// <copyright file="CompanionCharacterReader.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Administration;

using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.Offline;
using MUnique.OpenMU.Interfaces;

/// <summary>
/// Creates the view of a character for a companion app, from a player in the game or from the saved character.
/// </summary>
public static class CompanionCharacterReader
{
    private static readonly IReadOnlyDictionary<CompanionStat, AttributeDefinition> StatAttributes = new Dictionary<CompanionStat, AttributeDefinition>
    {
        [CompanionStat.Strength] = Stats.BaseStrength,
        [CompanionStat.Agility] = Stats.BaseAgility,
        [CompanionStat.Vitality] = Stats.BaseVitality,
        [CompanionStat.Energy] = Stats.BaseEnergy,
        [CompanionStat.Leadership] = Stats.BaseLeadership,
    };

    /// <summary>
    /// Gets the attribute of a stat.
    /// </summary>
    /// <param name="stat">The stat.</param>
    /// <returns>The attribute.</returns>
    public static AttributeDefinition GetAttribute(CompanionStat stat) => StatAttributes[stat];

    /// <summary>
    /// Reads a character which is in the game.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <returns>The character; <c>null</c>, if the player has none in the game world.</returns>
    public static CompanionCharacter? Read(Player player)
    {
        if (player.SelectedCharacter is not { } character
            || player.Attributes is not { } attributes
            || player.PlayerState.CurrentState is not { } state
            || state == PlayerState.CharacterSelection
            || state == PlayerState.Disconnected
            || state == PlayerState.Finished)
        {
            return null;
        }

        var offlinePlayer = player as OfflinePlayer;
        var saved = Read(character, player.GameContext.ExperienceTable);
        var position = player.Position;
        return saved with
        {
            State = offlinePlayer is null ? CompanionCharacterState.Playing : CompanionCharacterState.OfflineLeveling,
            MapNumber = player.CurrentMap?.Definition.Number ?? saved.MapNumber,
            MapName = player.CurrentMap?.Definition.Name.ToString() ?? saved.MapName,
            X = position.X,
            Y = position.Y,
            Health = (int)attributes[Stats.CurrentHealth],
            MaximumHealth = (int)attributes[Stats.MaximumHealth],
            OfflineLeveling = offlinePlayer is null
                ? null
                : new CompanionOfflineLeveling(offlinePlayer.StartTimestamp, offlinePlayer.GainedLevels, offlinePlayer.GainedExperience),
        };
    }

    /// <summary>
    /// Reads a saved character which isn't in the game.
    /// </summary>
    /// <param name="character">The character.</param>
    /// <param name="experienceTable">The experience table.</param>
    /// <returns>Its view.</returns>
    public static CompanionCharacter Read(Character character, long[] experienceTable)
        => new(
            character.Name,
            character.CharacterClass?.Name.ToString() ?? string.Empty,
            character.CharacterClass?.Number ?? 0,
            CompanionCharacterState.Offline,
            CharacterLevelEditor.GetLevel(character),
            CharacterLevelEditor.GetBarPercent(character, experienceTable),
            GetValue(character, Stats.MasterLevel),
            GetValue(character, Stats.Resets),
            character.LevelUpPoints,
            character.MasterLevelUpPoints,
            character.Inventory?.Money ?? 0,
            character.CurrentMap?.Number,
            character.CurrentMap?.Name.ToString(),
            character.PositionX,
            character.PositionY,
            null,
            null,
            ReadStats(character),
            null);

    private static IReadOnlyList<CompanionStatValue> ReadStats(Character character)
        => StatAttributes
            .Where(s => character.CharacterClass?.GetStatAttribute(s.Value) is { IncreasableByPlayer: true })
            .Select(s => new CompanionStatValue(s.Key, GetValue(character, s.Value), GetMaximum(character, s.Value)))
            .ToList();

    private static int? GetMaximum(Character character, AttributeDefinition attribute)
        => character.CharacterClass?.GetStatAttribute(attribute)?.Attribute?.MaximumValue is { } maximum ? (int)maximum : null;

    private static int GetValue(Character character, AttributeDefinition attribute)
        => (int)(character.Attributes.FirstOrDefault(a => attribute.Equals(a.Definition))?.Value ?? 0);
}
