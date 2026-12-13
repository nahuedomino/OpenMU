// <copyright file="CharacterLevelEditorTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic.Administration;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.InMemory;

/// <summary>
/// Tests for <see cref="CharacterLevelEditor"/>.
/// </summary>
[TestFixture]
public class CharacterLevelEditorTest
{
    private IContext _context = null!;
    private long[] _table = null!;

    /// <summary>
    /// Sets up a context and the experience table of the default formula (maximum level 400).
    /// </summary>
    [SetUp]
    public void SetUp()
    {
        this._context = new InMemoryPersistenceContextProvider().CreateNewContext();
        var configuration = this._context.CreateNew<GameConfiguration>();
        configuration.MaximumLevel = 400;
        this._table = CharacterLevelEditor.CreateExperienceTable(configuration);
    }

    /// <summary>
    /// Disposes the context.
    /// </summary>
    [TearDown]
    public void TearDown() => this._context.Dispose();

    /// <summary>
    /// The table gives the experience at which a level is reached; level 200 is the value pala's characters got.
    /// </summary>
    [Test]
    public void ExperienceTableMatchesTheFormula()
    {
        Assert.That(this._table[1], Is.EqualTo(0));
        Assert.That(this._table[200], Is.EqualTo(82_370_080));
        Assert.That(this._table[156], Is.EqualTo(39_401_000));
    }

    /// <summary>
    /// Setting a level sets the level attribute, the experience of the bar and adds the points of the gained levels.
    /// </summary>
    [Test]
    public void SetLevelSetsExperienceAndAddsPoints()
    {
        var character = this.CreateCharacter(level: 1, pointsPerLevel: 7);

        var added = CharacterLevelEditor.SetLevel(this._context, character, 200, 50, this._table, 400);

        Assert.That(CharacterLevelEditor.GetLevel(character), Is.EqualTo(200));
        Assert.That(character.Experience, Is.EqualTo(this._table[200] + ((this._table[201] - this._table[200]) / 2)));
        Assert.That(CharacterLevelEditor.GetBarPercent(character, this._table), Is.EqualTo(50));
        Assert.That(added, Is.EqualTo(1393));
        Assert.That(character.LevelUpPoints, Is.EqualTo(1393));
    }

    /// <summary>
    /// Lowering the level removes the points of the lost levels, but never below zero (spent points stay spent).
    /// </summary>
    [Test]
    public void LoweringTheLevelRemovesFreePointsDownToZero()
    {
        var character = this.CreateCharacter(level: 100, pointsPerLevel: 5);
        character.LevelUpPoints = 30;

        CharacterLevelEditor.SetLevel(this._context, character, 95, 0, this._table, 400);
        Assert.That(character.LevelUpPoints, Is.EqualTo(5));

        CharacterLevelEditor.SetLevel(this._context, character, 50, 0, this._table, 400);
        Assert.That(character.LevelUpPoints, Is.EqualTo(0));
        Assert.That(character.Experience, Is.EqualTo(this._table[50]));
    }

    /// <summary>
    /// Out of range inputs are clamped to level 1..maximum and bar 0..99.
    /// </summary>
    [Test]
    public void InputsAreClamped()
    {
        var character = this.CreateCharacter(level: 10, pointsPerLevel: 5);

        CharacterLevelEditor.SetLevel(this._context, character, 999, 150, this._table, 400);
        Assert.That(CharacterLevelEditor.GetLevel(character), Is.EqualTo(400));
        Assert.That(CharacterLevelEditor.GetBarPercent(character, this._table), Is.EqualTo(99));

        CharacterLevelEditor.SetLevel(this._context, character, 0, -5, this._table, 400);
        Assert.That(CharacterLevelEditor.GetLevel(character), Is.EqualTo(1));
        Assert.That(character.Experience, Is.EqualTo(0));
    }

    /// <summary>
    /// A character without a level attribute gets one.
    /// </summary>
    [Test]
    public void MissingLevelAttributeIsCreated()
    {
        var character = this._context.CreateNew<Character>();

        CharacterLevelEditor.SetLevel(this._context, character, 20, 0, this._table, 400);

        Assert.That(character.Attributes.Single(a => Stats.Level.Equals(a.Definition)).Value, Is.EqualTo(20));
    }

    private Character CreateCharacter(int level, int pointsPerLevel)
    {
        var characterClass = this._context.CreateNew<CharacterClass>();
        characterClass.StatAttributes.Add(this._context.CreateNew<StatAttributeDefinition>(Stats.Level, 1f, false));
        characterClass.StatAttributes.Add(this._context.CreateNew<StatAttributeDefinition>(Stats.PointsPerLevelUp, (float)pointsPerLevel, false));
        var character = this._context.CreateNew<Character>();
        character.CharacterClass = characterClass;
        character.Attributes.Add(this._context.CreateNew<StatAttribute>(Stats.Level, (float)level));
        character.Attributes.Add(this._context.CreateNew<StatAttribute>(Stats.PointsPerLevelUp, (float)pointsPerLevel));
        character.Experience = this._table[level];
        return character;
    }
}
