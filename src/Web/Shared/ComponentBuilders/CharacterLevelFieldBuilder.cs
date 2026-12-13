// <copyright file="CharacterLevelFieldBuilder.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Shared.ComponentBuilders;

using System.Reflection;
using Microsoft.AspNetCore.Components.Rendering;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.Web.Shared.Components.Form;
using MUnique.OpenMU.Web.Shared.Services;

/// <summary>
/// A <see cref="IComponentBuilder"/> which shows <see cref="Character.Experience"/> as a level and an experience bar
/// (MU Volta, 2026-12-13): game masters set a level, not an experience number.
/// </summary>
public class CharacterLevelFieldBuilder : BaseComponentBuilder, IComponentBuilder
{
    /// <inheritdoc/>
    public int BuildComponent(object model, PropertyInfo propertyInfo, RenderTreeBuilder builder, int currentIndex, IChangeNotificationService notificationService)
        => this.BuildField<long, CharacterLevelField>(model, propertyInfo, builder, currentIndex, notificationService);

    /// <inheritdoc/>
    public bool CanBuildComponent(PropertyInfo propertyInfo)
        => propertyInfo.Name == nameof(Character.Experience)
           && propertyInfo.PropertyType == typeof(long)
           && propertyInfo.DeclaringType is { } type
           && typeof(Character).IsAssignableFrom(type);
}
