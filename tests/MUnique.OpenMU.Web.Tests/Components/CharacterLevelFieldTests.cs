// <copyright file="CharacterLevelFieldTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Components;

using System.Linq.Expressions;
using System.Threading;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic.Administration;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.InMemory;
using MUnique.OpenMU.Web.Shared.Components.Form;
using MUnique.OpenMU.Web.Shared.Services;

/// <summary>
/// Tests for the <see cref="CharacterLevelField"/> component.
/// </summary>
[TestFixture]
public class CharacterLevelFieldTests
{
    private BunitContext _bunit = null!;
    private IContext _context = null!;
    private GameConfiguration _configuration = null!;
    private long[] _table = null!;

    /// <summary>
    /// Wires the services of the field.
    /// </summary>
    [SetUp]
    public void SetUp()
    {
        this._context = new InMemoryPersistenceContextProvider().CreateNewContext();
        this._configuration = this._context.CreateNew<GameConfiguration>();
        this._configuration.MaximumLevel = 400;
        this._table = CharacterLevelEditor.CreateExperienceTable(this._configuration);

        var source = new Mock<IDataSource<GameConfiguration>>();
        source.Setup(s => s.GetOwnerAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(this._configuration);
        this._bunit = new BunitContext();
        this._bunit.Services.AddSingleton(source.Object);
        this._bunit.Services.AddSingleton<IChangeNotificationService, ChangeNotificationService>();
        this._bunit.Services.AddLogging();
    }

    /// <summary>
    /// Releases the renderer and the context.
    /// </summary>
    [TearDown]
    public void TearDown()
    {
        this._bunit.Dispose();
        this._context.Dispose();
    }

    /// <summary>
    /// The field shows the level and the bar instead of the experience number.
    /// </summary>
    [Test]
    public void ShowsLevelAndBar()
    {
        var character = this.CreateCharacter(156);
        character.Experience = 39_589_258; // FLORO: level 156, a quarter of the bar

        var component = this.RenderField(character);

        component.WaitForAssertion(() => Assert.That(component.Find("#character-level").GetAttribute("value"), Is.EqualTo("156")));
        Assert.That(component.Find("#character-experience-bar").GetAttribute("value"), Is.EqualTo("24"));
        Assert.That(component.Find(".form-text").TextContent, Does.Contain("7 free points per level"));
    }

    /// <summary>
    /// Changing the level sets the experience, the level and the free points.
    /// </summary>
    [Test]
    public void ChangingTheLevelUpdatesTheCharacter()
    {
        var character = this.CreateCharacter(1);
        var component = this.RenderField(character);
        component.WaitForAssertion(() => Assert.That(component.Find("#character-level").HasAttribute("disabled"), Is.False));

        component.Find("#character-level").Change("200");

        Assert.That(CharacterLevelEditor.GetLevel(character), Is.EqualTo(200));
        Assert.That(character.Experience, Is.EqualTo(82_370_080));
        Assert.That(character.LevelUpPoints, Is.EqualTo(1393));

        component.Find("#character-experience-bar").Change("50");
        Assert.That(CharacterLevelEditor.GetLevel(character), Is.EqualTo(200));
        Assert.That(CharacterLevelEditor.GetBarPercent(character, this._table), Is.EqualTo(50));
        Assert.That(character.LevelUpPoints, Is.EqualTo(1393));
    }

    private Character CreateCharacter(int level)
    {
        var characterClass = this._context.CreateNew<CharacterClass>();
        characterClass.StatAttributes.Add(this._context.CreateNew<StatAttributeDefinition>(Stats.PointsPerLevelUp, 7f, false));
        var character = this._context.CreateNew<Character>();
        character.CharacterClass = characterClass;
        character.Attributes.Add(this._context.CreateNew<StatAttribute>(Stats.Level, (float)level));
        character.Attributes.Add(this._context.CreateNew<StatAttribute>(Stats.PointsPerLevelUp, 7f));
        character.Experience = this._table[level];
        return character;
    }

    private IRenderedComponent<EditForm> RenderField(Character character)
    {
        var expression = Expression.Lambda<Func<long>>(Expression.Property(Expression.Constant(character), nameof(Character.Experience)));
        return this._bunit.Render<EditForm>(parameters => parameters
            .Add(form => form.Model, character)
            .Add(form => form.ChildContent, (RenderFragment<EditContext>)(_ => builder =>
            {
                builder.OpenComponent<CascadingValue<IContext>>(0);
                builder.AddAttribute(1, nameof(CascadingValue<IContext>.Value), this._context);
                builder.AddAttribute(2, nameof(CascadingValue<IContext>.ChildContent), (RenderFragment)(inner =>
                {
                    inner.OpenComponent<CharacterLevelField>(0);
                    inner.AddAttribute(1, nameof(CharacterLevelField.Value), character.Experience);
                    inner.AddAttribute(2, nameof(CharacterLevelField.ValueExpression), expression);
                    inner.AddAttribute(3, nameof(CharacterLevelField.ValueChanged), EventCallback.Factory.Create<long>(this, value => character.Experience = value));
                    inner.CloseComponent();
                }));
                builder.CloseComponent();
            })));
    }
}
