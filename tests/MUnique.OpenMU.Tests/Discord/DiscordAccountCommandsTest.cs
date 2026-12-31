// <copyright file="DiscordAccountCommandsTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests.Discord;

using System.Globalization;
using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.Discord;
using MUnique.OpenMU.GameLogic.AccountLinking;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.InMemory;

/// <summary>
/// Tests for the <see cref="DiscordAccountCommands"/>.
/// </summary>
[TestFixture]
public class DiscordAccountCommandsTest
{
    private InMemoryPersistenceContextProvider _persistence = null!;
    private AccountLinkService _service = null!;
    private DiscordAccountCommands _commands = null!;
    private Guid _accountId;

    /// <summary>
    /// Sets up an account.
    /// </summary>
    [SetUp]
    public async Task SetUpAsync()
    {
        var persistence = this._persistence = new InMemoryPersistenceContextProvider();
        this._service = new AccountLinkService(() => persistence.CreateNewPlayerContext(new GameConfiguration()));
        this._commands = new DiscordAccountCommands(this._service, CultureInfo.GetCultureInfo("en"), NullLogger<DiscordAccountCommands>.Instance);
        using var context = persistence.CreateNewPlayerContext(new GameConfiguration());
        var account = context.CreateNew<Account>();
        account.LoginName = "hero";
        await context.SaveChangesAsync().ConfigureAwait(false);
        this._accountId = account.GetId();
    }

    /// <summary>
    /// Tests that linking with a code links the user and gives it the role, and that unlinking removes it again.
    /// </summary>
    [Test]
    public async Task LinkAndUnlinkAsync()
    {
        var code = await this._service.CreateCodeAsync(this._accountId, AccountLinkService.DiscordProvider, "Hero").ConfigureAwait(false);

        var linkAnswer = await this._commands.ExecuteAsync("link", code, 42, "hero").ConfigureAwait(false);
        var unlinkAnswer = await this._commands.ExecuteAsync("unlink", null, 42, "hero").ConfigureAwait(false);

        Assert.That(linkAnswer.Embed.Description, Does.StartWith("Your Discord user is linked to your game account now. You appear as **Hero**"));
        Assert.That(linkAnswer.RoleChanges, Is.EqualTo(new[] { new DiscordRoleChange(42, true) }));
        Assert.That(unlinkAnswer.Embed.Description, Is.EqualTo("Your Discord user isn't linked to a game account anymore."));
        Assert.That(unlinkAnswer.RoleChanges, Is.EqualTo(new[] { new DiscordRoleChange(42, false) }));
    }

    /// <summary>
    /// Tests the answer to an invalid code.
    /// </summary>
    [Test]
    public async Task InvalidCodeIsRejectedAsync()
    {
        var answer = await this._commands.ExecuteAsync("link", "WRONG-CODE", 42, "hero").ConfigureAwait(false);

        Assert.That(answer.Embed.Description, Does.StartWith("The code is invalid or expired."));
        Assert.That(answer.RoleChanges, Is.Empty);
    }

    /// <summary>
    /// Tests that the previous user of the account loses the role, when another user links the account.
    /// </summary>
    [Test]
    public async Task PreviousUserLosesRoleAsync()
    {
        var firstCode = await this._service.CreateCodeAsync(this._accountId, AccountLinkService.DiscordProvider, "Hero").ConfigureAwait(false);
        await this._commands.ExecuteAsync("link", firstCode, 42, "hero").ConfigureAwait(false);
        var secondCode = await this._service.CreateCodeAsync(this._accountId, AccountLinkService.DiscordProvider, "Hero").ConfigureAwait(false);

        var answer = await this._commands.ExecuteAsync("link", secondCode, 43, "new").ConfigureAwait(false);

        Assert.That(answer.RoleChanges, Is.EqualTo(new[] { new DiscordRoleChange(43, true), new DiscordRoleChange(42, false) }));
    }

    /// <summary>
    /// Tests the answers for a user who isn't linked.
    /// </summary>
    [Test]
    public async Task NotLinkedUserAsync()
    {
        var unlinkAnswer = await this._commands.ExecuteAsync("unlink", null, 42, "hero").ConfigureAwait(false);
        var characterAnswer = await this._commands.ExecuteAsync("character", "Hero", 42, "hero").ConfigureAwait(false);

        Assert.That(unlinkAnswer.Embed.Description, Does.StartWith("Your Discord user isn't linked to a game account."));
        Assert.That(characterAnswer.Embed.Description, Is.EqualTo(unlinkAnswer.Embed.Description));
    }

    /// <summary>
    /// Tests that linking grants the reward once, also after unlinking and linking again.
    /// </summary>
    [Test]
    public async Task LinkRewardIsGrantedOncePerAccountAsync()
    {
        var first = await this.LinkWithRewardAsync(this._accountId, 42).ConfigureAwait(false);
        await this._commands.ExecuteAsync("unlink", null, 42, "hero").ConfigureAwait(false);
        var sameUser = await this.LinkWithRewardAsync(this._accountId, 42).ConfigureAwait(false);
        var otherUser = await this.LinkWithRewardAsync(this._accountId, 43).ConfigureAwait(false);

        Assert.That(first, Does.EndWith("¡Ganaste **300 Goblin Points**! Te llegan en el juego en un minuto."));
        Assert.That(sameUser, Does.EndWith("Esta cuenta del juego ya recibió la recompensa por vincularse."));
        Assert.That(otherUser, Does.EndWith("Esta cuenta del juego ya recibió la recompensa por vincularse."));
        var pending = await this.GetPendingGrantsAsync(this._accountId).ConfigureAwait(false);
        Assert.That(pending.Select(grant => (grant.CoinType, grant.Amount, grant.Reason)), Is.EqualTo(new[] { (CashShopCoinType.GoblinPoints, 300, "Discord") }));
    }

    /// <summary>
    /// Tests that a Discord user gets the reward only for the first linked account.
    /// </summary>
    [Test]
    public async Task LinkRewardIsGrantedOncePerUserAsync()
    {
        var otherAccountId = await this.CreateAccountAsync("other").ConfigureAwait(false);
        await this.LinkWithRewardAsync(this._accountId, 42).ConfigureAwait(false);

        var second = await this.LinkWithRewardAsync(otherAccountId, 42).ConfigureAwait(false);
        var pendingAfterSecond = await this.GetPendingGrantsAsync(otherAccountId).ConfigureAwait(false);
        await this.LinkWithRewardAsync(otherAccountId, 43).ConfigureAwait(false);

        Assert.That(second, Does.EndWith("Tu usuario de Discord ya recibió la recompensa por vincularse, con otra cuenta del juego."));
        Assert.That(pendingAfterSecond, Is.Empty);
        Assert.That(await this.GetPendingGrantsAsync(otherAccountId).ConfigureAwait(false), Has.Count.EqualTo(1));
    }

    /// <summary>
    /// Tests that somebody who isn't a member of the Discord server is linked, but gets the reward only after joining and linking again.
    /// </summary>
    [Test]
    public async Task LinkRewardRequiresMembershipAsync()
    {
        var notMember = await this.LinkWithRewardAsync(this._accountId, 42, false).ConfigureAwait(false);
        var pendingBefore = await this.GetPendingGrantsAsync(this._accountId).ConfigureAwait(false);
        var member = await this.LinkWithRewardAsync(this._accountId, 42).ConfigureAwait(false);

        Assert.That(notMember, Does.Contain("Únete al servidor de Discord del juego"));
        Assert.That(pendingBefore, Is.Empty);
        Assert.That(member, Does.Contain("¡Ganaste **300 Goblin Points**!"));
    }

    /// <summary>
    /// Tests that there is neither a reward nor a text about it for other commands, invalid codes and without configured reward.
    /// </summary>
    [Test]
    public async Task NoLinkRewardAsync()
    {
        var rewarding = this.CreateRewardingCommands(300);
        var invalid = await rewarding.ExecuteAsync("link", "WRONG-CODE", 42, "hero").ConfigureAwait(false);
        Assert.That(await rewarding.AddLinkRewardAsync(invalid, 42, () => ValueTask.FromResult(true)).ConfigureAwait(false), Is.SameAs(invalid));

        var code = await this._service.CreateCodeAsync(this._accountId, AccountLinkService.DiscordProvider, "Hero").ConfigureAwait(false);
        var linked = await rewarding.ExecuteAsync("link", code, 42, "hero").ConfigureAwait(false);
        Assert.That(await this.CreateRewardingCommands(0).AddLinkRewardAsync(linked, 42, () => ValueTask.FromResult(true)).ConfigureAwait(false), Is.SameAs(linked));
        Assert.That(await this._commands.AddLinkRewardAsync(linked, 42, () => ValueTask.FromResult(true)).ConfigureAwait(false), Is.SameAs(linked));
        Assert.That(await this.GetPendingGrantsAsync(this._accountId).ConfigureAwait(false), Is.Empty);
    }

    /// <summary>
    /// Tests that the account stays linked when the membership can't be checked, and that the answer tells to try it again.
    /// </summary>
    [Test]
    public async Task FailedLinkRewardIsReportedAsync()
    {
        var commands = this.CreateRewardingCommands(300);
        var code = await this._service.CreateCodeAsync(this._accountId, AccountLinkService.DiscordProvider, "Hero").ConfigureAwait(false);
        var linked = await commands.ExecuteAsync("link", code, 42, "hero").ConfigureAwait(false);

        var answer = await commands.AddLinkRewardAsync(linked, 42, () => throw new TimeoutException()).ConfigureAwait(false);

        Assert.That(answer.Embed.Description, Does.EndWith("No se pudieron entregar los 300 Goblin Points. Vincula tu cuenta otra vez más tarde."));
        Assert.That(await commands.IsLinkedAsync(42).ConfigureAwait(false), Is.True);
    }

    private DiscordAccountCommands CreateRewardingCommands(int goblinPoints)
    {
        var reward = new DiscordLinkReward(() => this._persistence.CreateNewPlayerContext(new GameConfiguration()), goblinPoints);
        return new DiscordAccountCommands(this._service, CultureInfo.GetCultureInfo("es"), NullLogger<DiscordAccountCommands>.Instance, reward);
    }

    private async Task<string> LinkWithRewardAsync(Guid accountId, ulong userId, bool isMember = true)
    {
        var commands = this.CreateRewardingCommands(300);
        var code = await this._service.CreateCodeAsync(accountId, AccountLinkService.DiscordProvider, "Hero").ConfigureAwait(false);
        var answer = await commands.ExecuteAsync("link", code, userId, "hero").ConfigureAwait(false);
        return (await commands.AddLinkRewardAsync(answer, userId, () => ValueTask.FromResult(isMember)).ConfigureAwait(false)).Embed.Description;
    }

    private async Task<IReadOnlyList<CashShopCoinGrant>> GetPendingGrantsAsync(Guid accountId)
    {
        using var context = this._persistence.CreateNewPlayerContext(new GameConfiguration());
        return await context.GetPendingCashShopCoinGrantsAsync(accountId).ConfigureAwait(false);
    }

    private async Task<Guid> CreateAccountAsync(string loginName)
    {
        using var context = this._persistence.CreateNewPlayerContext(new GameConfiguration());
        var account = context.CreateNew<Account>();
        account.LoginName = loginName;
        await context.SaveChangesAsync().ConfigureAwait(false);
        return account.GetId();
    }
}
