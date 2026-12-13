// <copyright file="CharacterLevelField.razor.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Shared.Components.Form;

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq.Expressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic.Administration;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Web.Shared.Services;

/// <summary>
/// Shows the experience of a character as its level and the filled part of the experience bar (MU Volta, 2026-12-13).
/// Changing them sets the level attribute, the experience and the free level up points together.
/// </summary>
public partial class CharacterLevelField : InputBase<long>
{
    private Character? _character;

    private long[]? _experienceTable;

    private int _maximumLevel = 400;

    /// <summary>
    /// Gets or sets the label.
    /// </summary>
    [Parameter]
    public string? Label { get; set; }

    /// <summary>
    /// Gets or sets the persistence context.
    /// </summary>
    [CascadingParameter]
    public IContext PersistenceContext { get; set; } = null!;

    [Inject]
    private IDataSource<GameConfiguration> GameConfigurationSource { get; set; } = null!;

    [Inject]
    private IChangeNotificationService NotificationService { get; set; } = null!;

    private int MaximumLevel => this._maximumLevel;

    private int Level => this._character is { } character ? CharacterLevelEditor.GetLevel(character) : 1;

    private int BarPercent => this._character is { } character && this._experienceTable is { } table
        ? CharacterLevelEditor.GetBarPercent(character, table)
        : 0;

    private int PointsPerLevel => (int)(this._character?.Attributes.FirstOrDefault(a => Stats.PointsPerLevelUp.Equals(a.Definition))?.Value
        ?? this._character?.CharacterClass?.StatAttributes.FirstOrDefault(a => Stats.PointsPerLevelUp.Equals(a.Attribute))?.BaseValue
        ?? 0);

    /// <inheritdoc />
    protected override async Task OnInitializedAsync()
    {
        await base.OnInitializedAsync().ConfigureAwait(true);
        var configuration = await this.GameConfigurationSource.GetOwnerAsync().ConfigureAwait(true);
        this._maximumLevel = configuration.MaximumLevel;
        this._experienceTable = CharacterLevelEditor.CreateExperienceTable(configuration);
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        base.OnParametersSet();

        // The value expression is created by the component builder: () => character.Experience.
        this._character = this.ValueExpression?.Body is MemberExpression { Expression: ConstantExpression { Value: Character character } }
            ? character
            : null;
    }

    /// <inheritdoc />
    protected override bool TryParseValueFromString(string? value, out long result, [NotNullWhen(false)] out string? validationErrorMessage)
    {
        if (long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out result))
        {
            validationErrorMessage = null;
            return true;
        }

        validationErrorMessage = Properties.Resources.InvalidNumber;
        return false;
    }

    private void OnLevelChanged(object? value)
    {
        if (TryGetNumber(value) is { } level)
        {
            this.Apply(level, this.BarPercent);
        }
    }

    private void OnBarChanged(object? value)
    {
        if (TryGetNumber(value) is { } percent)
        {
            this.Apply(this.Level, percent);
        }
    }

    private void Apply(int level, int barPercent)
    {
        if (this._character is not { } character || this._experienceTable is not { } table)
        {
            return;
        }

        CharacterLevelEditor.SetLevel(this.PersistenceContext, character, level, barPercent, table, this._maximumLevel);

        // Experience is this field's value; the free points and the attributes are shown by other fields of the form.
        this.CurrentValue = character.Experience;
        this.NotificationService.NotifyChange(character, nameof(Character.LevelUpPoints));
        this.NotificationService.NotifyChange(character, nameof(Character.Attributes));
    }

    private static int? TryGetNumber(object? value)
        => int.TryParse(value?.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) ? number : null;
}
