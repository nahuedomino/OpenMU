// <copyright file="CharacterLevelFieldBuilderTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Components;

using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.Web.Shared.ComponentBuilders;

/// <summary>
/// Tests for <see cref="CharacterLevelFieldBuilder"/>.
/// </summary>
[TestFixture]
public class CharacterLevelFieldBuilderTests
{
    private readonly CharacterLevelFieldBuilder _builder = new();

    /// <summary>
    /// The experience of a character is edited as level and bar.
    /// </summary>
    [Test]
    public void MatchesCharacterExperience()
    {
        Assert.That(this._builder.CanBuildComponent(typeof(Character).GetProperty(nameof(Character.Experience))!), Is.True);
    }

    /// <summary>
    /// Other long properties, also on the character, keep the number field.
    /// </summary>
    [Test]
    public void IgnoresOtherLongProperties()
    {
        Assert.That(this._builder.CanBuildComponent(typeof(Character).GetProperty(nameof(Character.MasterExperience))!), Is.False);
    }
}
