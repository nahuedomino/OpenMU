// <copyright file="EditAccountReloadTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Pages;

using System.Threading;
using Bunit;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Web.AdminPanel.Pages;
using MUnique.OpenMU.Web.Shared.Components.Modal;
using MUnique.OpenMU.Web.Shared.Components.Toast;
using MUnique.OpenMU.Web.Shared.Services;
using MUnique.OpenMU.Web.Tests.NetworkAnalyzer;

/// <summary>
/// The account data source is shared by all sessions of the admin panel, while the game changes the accounts in the
/// database. Every opened account page has to load the current data.
/// </summary>
[TestFixture]
public sealed class EditAccountReloadTests
{
    private static readonly Guid FirstId = new("00000000-0000-0000-0000-000000000001");

    private static readonly Guid SecondId = new("00000000-0000-0000-0000-000000000002");

    /// <summary>
    /// Another account is loaded in a new context. In the context of the first account, an item which was traded
    /// between both accounts would be tracked twice and the page could not be loaded.
    /// </summary>
    [Test]
    public async Task OtherAccountIsLoadedInNewContextAsync()
    {
        await using var fixture = new Fixture();
        await fixture.OpenAndCloseAsync(FirstId, "first1").ConfigureAwait(false);
        await fixture.OpenAndCloseAsync(SecondId, "second2").ConfigureAwait(false);

        fixture.Contexts[0].Verify(c => c.Dispose(), Times.Once);
        fixture.Contexts[0].Verify(c => c.GetByIdAsync<Account>(SecondId, It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>
    /// Opening the same account again shows what the game saved in the meantime.
    /// </summary>
    [Test]
    public async Task ReopenedAccountIsLoadedAgainAsync()
    {
        await using var fixture = new Fixture();
        await fixture.OpenAndCloseAsync(FirstId, "first1").ConfigureAwait(false);
        await fixture.OpenAndCloseAsync(FirstId, "first2").ConfigureAwait(false);
    }

    /// <summary>
    /// Opening an account doesn't discard the pending changes of another open page.
    /// </summary>
    [Test]
    public async Task PendingChangesOfOtherPageAreKeptAsync()
    {
        await using var fixture = new Fixture();
        fixture.Open(FirstId, "first1");
        fixture.Contexts[0].SetupGet(c => c.HasChanges).Returns(true);

        fixture.Open(SecondId, "second1");

        fixture.Contexts[0].Verify(c => c.Dispose(), Times.Never);
        Assert.That(fixture.Contexts, Has.Count.EqualTo(1));
    }

    /// <summary>
    /// The account page without its form, which shows the login name of the loaded account.
    /// </summary>
    public sealed class AccountPage : EditAccount
    {
        /// <inheritdoc />
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.AddContent(0, (this.Model as Account)?.LoginName);
        }
    }

    private sealed class Fixture : IAsyncDisposable
    {
        private readonly BunitContext _context = new();

        private readonly AccountDataSource _source;

        public Fixture()
        {
            var provider = new Mock<IPersistenceContextProvider>();
            provider.Setup(p => p.CreateNewPlayerContext(It.IsAny<GameConfiguration>())).Returns(this.CreateContext);
            var configurationSource = new Mock<IDataSource<GameConfiguration>>();
            configurationSource.Setup(s => s.GetOwnerAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(new GameConfiguration());
            this._source = new AccountDataSource(NullLogger<AccountDataSource>.Instance, provider.Object, configurationSource.Object);

            this._context.Services.AddSingleton<IDataSource<Account>>(this._source);
            this._context.Services.AddSingleton(configurationSource.Object);
            this._context.Services.AddSingleton(provider.Object);
            this._context.Services.AddSingleton(Mock.Of<IToastService>());
            this._context.Services.AddSingleton<IModalService>(new TestModalService(true));
            this._context.Services.AddSingleton<LoadingOverlayService>();
            this._context.Services.AddSingleton<NavigationHistory>();
            this._context.Services.AddSingleton<IChangeNotificationService, ChangeNotificationService>();
        }

        /// <summary>
        /// Gets the created contexts. Accounts which are loaded by the n-th context have a login name which ends with n.
        /// </summary>
        public List<Mock<IPlayerContext>> Contexts { get; } = [];

        public IRenderedComponent<AccountPage> Open(Guid accountId, string expectedLoginName)
        {
            var page = this._context.Render<AccountPage>(p => p
                .Add(e => e.AccountId, accountId)
                .Add(e => e.Id, accountId)
                .Add(e => e.TypeString, typeof(Account).FullName!));
            page.WaitForState(() => page.Markup.Length > 0);
            Assert.That(page.Markup, Is.EqualTo(expectedLoginName));
            return page;
        }

        public async Task OpenAndCloseAsync(Guid accountId, string expectedLoginName)
        {
            var page = this.Open(accountId, expectedLoginName);
            await page.Instance.DisposeAsync().ConfigureAwait(false);
        }

        public async ValueTask DisposeAsync()
        {
            await this._context.DisposeAsync().ConfigureAwait(false);
            this._source.Dispose();
        }

        private IPlayerContext CreateContext()
        {
            var context = new Mock<IPlayerContext>();
            this.Contexts.Add(context);
            var number = this.Contexts.Count;
            context.Setup(c => c.GetByIdAsync<Account>(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((Guid id, CancellationToken _) => new MUnique.OpenMU.Persistence.BasicModel.Account
                {
                    Id = id,
                    LoginName = (id == FirstId ? "first" : "second") + number,
                });
            return context.Object;
        }
    }
}
