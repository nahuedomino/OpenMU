// <copyright file="PlayerCompanionOperationsTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Api;

using System.Threading;
using Moq;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.AdminAuth;
using MUnique.OpenMU.Persistence.InMemory;
using MUnique.OpenMU.Web.AdminPanel.Operations;
using MUnique.OpenMU.Web.Tests.Mcp;

/// <summary>
/// Tests for the <see cref="PlayerCompanionOperations"/>.
/// </summary>
[TestFixture]
public class PlayerCompanionOperationsTests
{
    private InMemoryPersistenceContextProvider _persistence = null!;
    private Mock<ILoginServer> _login = null!;
    private Mock<IGameServer> _server = null!;
    private InMemoryAdminAuditRepository _audit = null!;
    private PlayerCompanionOperations _operations = null!;
    private GameConfiguration _configuration = null!;
    private string _role = AdminRoles.Companion;

    /// <summary>
    /// Sets up the accounts hero and other with one character each, which aren't in the game.
    /// </summary>
    [SetUp]
    public async Task SetUpAsync()
    {
        this._role = AdminRoles.Companion;
        this._persistence = new InMemoryPersistenceContextProvider();
        this._audit = new InMemoryAdminAuditRepository();
        this._configuration = new Persistence.BasicModel.GameConfiguration { MaximumLevel = 400 };
        var configurations = new Mock<IDataSource<GameConfiguration>>();
        configurations.Setup(s => s.GetOwnerAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(this._configuration);
        this._login = new Mock<ILoginServer>();
        this._login.Setup(l => l.TryReserveAccountAsync("hero", It.Is<int>(id => id > byte.MaxValue))).ReturnsAsync(true);
        this._server = new Mock<IGameServer>();
        this._server.As<IPlayerCompanionServer>();
        var servers = new Mock<IServerProvider>();
        servers.Setup(s => s.Servers).Returns([this._server.Object]);
        this._operations = new PlayerCompanionOperations(
            servers.Object,
            this._persistence,
            configurations.Object,
            this._login.Object,
            AdminOperationTestServices.CreateExecutor("api", this._audit, () => new AdminActor("website", "website", "api", [this._role])));

        using var context = this.CreateContext();
        CreateAccount(context, "hero", "Hero");
        CreateAccount(context, "other", "Other");
        await context.SaveChangesAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Tests that the points of a saved character are assigned under a reservation of its account, and audited.
    /// </summary>
    [Test]
    public async Task AssignsToSavedCharacterAsync()
    {
        var result = await this.AssignAsync("Hero", 40).ConfigureAwait(false);
        var account = await this._operations.GetAsync("hero", CancellationToken.None).ConfigureAwait(false);

        Assert.That(result!.Outcome, Is.EqualTo(CompanionStatOutcome.Assigned));
        var character = account!.Characters.Single();
        Assert.That(character.FreePoints, Is.EqualTo(60));
        Assert.That(character.Stats.Single().Value, Is.EqualTo(68));
        Assert.That(character.State, Is.EqualTo(CompanionCharacterState.Offline));
        Assert.That(account.IsBusy, Is.False);
        this._login.Verify(l => l.ReleaseAccountReservationAsync("hero", It.IsAny<int>()), Times.Once);
    }

    /// <summary>
    /// Tests that the character of another account is never changed.
    /// </summary>
    [Test]
    public async Task CharacterOfOtherAccountIsNotFoundAsync()
    {
        Assert.That(await this.AssignAsync("Other", 10).ConfigureAwait(false), Is.Null);

        var other = await this._operations.GetAsync("other", CancellationToken.None).ConfigureAwait(false);
        Assert.That(other!.Characters.Single().FreePoints, Is.EqualTo(100));
    }

    /// <summary>
    /// Tests that nothing is saved when the account is logged in.
    /// </summary>
    [Test]
    public async Task LoggedInAccountIsBusyAsync()
    {
        this._login.Setup(l => l.TryReserveAccountAsync("hero", It.IsAny<int>())).ReturnsAsync(false);

        Assert.That((await this.AssignAsync("Hero", 10).ConfigureAwait(false))!.Outcome, Is.EqualTo(CompanionStatOutcome.Busy));
        await this.AssertUnchangedAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Tests that nothing is saved when an offline leveling session starts just before the reservation.
    /// The login server doesn't know such a session, so the reservation succeeds.
    /// </summary>
    [Test]
    public async Task OfflineSessionStartedMeanwhileIsBusyAsync()
    {
        this._server.As<IPlayerCompanionServer>()
            .SetupSequence(s => s.GetCompanionSessionAsync("hero", It.IsAny<CancellationToken>()))
            .ReturnsAsync((CompanionSession?)null)
            .ReturnsAsync(new CompanionSession(null))
            .ReturnsAsync((CompanionSession?)null);

        Assert.That((await this.AssignAsync("Hero", 10).ConfigureAwait(false))!.Outcome, Is.EqualTo(CompanionStatOutcome.Busy));
        await this.AssertUnchangedAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Tests that a character in the game is changed by its server and not in the database.
    /// </summary>
    [Test]
    public async Task CharacterInGameIsChangedByServerAsync()
    {
        var server = this._server.As<IPlayerCompanionServer>();
        server.Setup(s => s.GetCompanionSessionAsync("hero", It.IsAny<CancellationToken>())).ReturnsAsync(new CompanionSession(null));
        server.Setup(s => s.AssignCompanionStatAsync("hero", "Hero", CompanionStat.Strength, 10, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CompanionStatResult(CompanionStatOutcome.Assigned, 10));

        Assert.That((await this.AssignAsync("Hero", 10).ConfigureAwait(false))!.Assigned, Is.EqualTo(10));
        this._login.Verify(l => l.TryReserveAccountAsync(It.IsAny<string>(), It.IsAny<int>()), Times.Never);
        var account = await this._operations.GetAsync("hero", CancellationToken.None).ConfigureAwait(false);
        Assert.That(account!.IsBusy, Is.True);
        Assert.That(account.Characters.Single().FreePoints, Is.EqualTo(100));
    }

    /// <summary>
    /// Tests that other limited roles aren't allowed, and that the companion role doesn't include them.
    /// </summary>
    [Test]
    public void OnlyCompanionRoleIsAllowed()
    {
        this._role = AdminRoles.CashShop;
        Assert.ThrowsAsync<AdminOperationException>(async () => await this.AssignAsync("Hero", 10).ConfigureAwait(false));
        Assert.ThrowsAsync<AdminOperationException>(async () => await this._operations.GetAsync("hero", CancellationToken.None).ConfigureAwait(false));
        Assert.That(AdminRoles.GetEffectiveRoles(AdminRoles.Companion), Is.EqualTo(new[] { AdminRoles.Companion }));
    }

    private static void CreateAccount(IPlayerContext context, string loginName, string characterName)
    {
        var account = context.CreateNew<Account>();
        account.LoginName = loginName;
        var character = context.CreateNew<Character>();
        character.Name = characterName;
        character.LevelUpPoints = 100;
        character.CharacterClass = new Persistence.BasicModel.CharacterClass { Name = "Dark Knight" };
        character.CharacterClass.StatAttributes.Add(new Persistence.BasicModel.StatAttributeDefinition { Attribute = Stats.BaseStrength, BaseValue = 28, IncreasableByPlayer = true });
        character.Attributes.Add(context.CreateNew<StatAttribute>(Stats.BaseStrength, 28f));
        account.Characters.Add(character);
    }

    private IPlayerContext CreateContext() => this._persistence.CreateNewPlayerContext(this._configuration);

    private ValueTask<CompanionStatResult?> AssignAsync(string characterName, ushort amount)
        => this._operations.AssignStatAsync("hero", characterName, CompanionStat.Strength, amount, null, CancellationToken.None);

    private async Task AssertUnchangedAsync()
    {
        var account = await this._operations.GetAsync("hero", CancellationToken.None).ConfigureAwait(false);
        Assert.That(account!.Characters.Single().FreePoints, Is.EqualTo(100));
    }
}
