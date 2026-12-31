// <copyright file="DiscordLinkRewardPostgreSqlTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using System.Threading;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using MUnique.OpenMU.Discord;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.EntityFramework;
using MUnique.OpenMU.Persistence.EntityFramework.Model;

/// <summary>
/// Exercises concurrent grants of the <see cref="DiscordLinkReward"/> against PostgreSQL.
/// Set OPENMU_TEST_POSTGRES to a disposable test database connection string to run it.
/// Only a uniquely named table owned by this fixture is created and removed.
/// </summary>
[TestFixture]
[NonParallelizable]
public class DiscordLinkRewardPostgreSqlTest
{
    private const int AttemptCount = 6;
    private static readonly string TableName = "DiscordLinkReward_" + Guid.NewGuid().ToString("N");
    private string _connectionString = string.Empty;

    /// <summary>
    /// Creates the isolated table when a test database is configured.
    /// </summary>
    [OneTimeSetUp]
    public async Task SetUpAsync()
    {
        this._connectionString = Environment.GetEnvironmentVariable("OPENMU_TEST_POSTGRES") ?? string.Empty;
        if (string.IsNullOrEmpty(this._connectionString))
        {
            Assert.Ignore("Set OPENMU_TEST_POSTGRES to run the PostgreSQL tests of the link reward.");
        }

        await using var context = this.CreateDbContext();
        await context.Database.ExecuteSqlRawAsync(context.Database.GenerateCreateScript()).ConfigureAwait(false);
    }

    /// <summary>
    /// Removes only the table created by this fixture.
    /// </summary>
    [OneTimeTearDown]
    public async Task TearDownAsync()
    {
        if (!string.IsNullOrEmpty(this._connectionString))
        {
            await using var context = this.CreateDbContext();
            using var commandBuilder = new NpgsqlCommandBuilder();
            var dropTableSql = "DROP TABLE IF EXISTS " + commandBuilder.QuoteIdentifier(TableName);
            await context.Database.ExecuteSqlRawAsync(dropTableSql).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Tests that one Discord user who links several accounts at the same time gets the reward once,
    /// although all attempts checked it before any of them saved.
    /// </summary>
    [Test]
    public async Task ConcurrentLinksOfOneUserAreRewardedOnceAsync()
    {
        const ulong userId = 42;
        var results = await this.GrantConcurrentlyAsync(_ => (Guid.NewGuid(), userId)).ConfigureAwait(false);

        Assert.That(results.Count(result => result == DiscordLinkRewardResult.Granted), Is.EqualTo(1));
        Assert.That(results.Count(result => result == DiscordLinkRewardResult.UserAlreadyRewarded), Is.EqualTo(AttemptCount - 1));
        await using var verify = this.CreateDbContext();
        var grants = await verify.Set<CashShopCoinGrant>().AsNoTracking().Where(grant => grant.Reference == "discord-link-user:42").ToListAsync().ConfigureAwait(false);
        Assert.That(grants.Select(grant => (grant.Amount, grant.AppliedAt)), Is.EqualTo(new[] { (300, (DateTime?)null) }));
    }

    /// <summary>
    /// Tests that one account which is linked by several Discord users at the same time gets the reward once.
    /// The attempts which lose don't leave a grant behind, so their users can still get it for another account.
    /// </summary>
    [Test]
    public async Task ConcurrentLinksOfOneAccountAreRewardedOnceAsync()
    {
        var accountId = Guid.NewGuid();
        var results = await this.GrantConcurrentlyAsync(index => (accountId, 100 + (ulong)index)).ConfigureAwait(false);

        Assert.That(results.Count(result => result == DiscordLinkRewardResult.Granted), Is.EqualTo(1));
        Assert.That(results.Count(result => result == DiscordLinkRewardResult.AccountAlreadyRewarded), Is.EqualTo(AttemptCount - 1));
        await using var verify = this.CreateDbContext();
        var amounts = await verify.Set<CashShopCoinGrant>().AsNoTracking().Where(grant => grant.AccountId == accountId).Select(grant => grant.Amount).ToListAsync().ConfigureAwait(false);
        Assert.That(amounts, Is.EquivalentTo(new[] { 300, 0 }));
    }

    private async Task<DiscordLinkRewardResult[]> GrantConcurrentlyAsync(Func<int, (Guid AccountId, ulong UserId)> getLink)
    {
        using var allChecked = new Barrier(AttemptCount);
        return await Task.WhenAll(Enumerable.Range(0, AttemptCount).Select(index => Task.Run(async () =>
        {
            var contextCount = 0;
            var reward = new DiscordLinkReward(
                () =>
                {
                    // The first context checks for a previous reward, and the second one saves the new one.
                    if (++contextCount == 2)
                    {
                        Assert.That(allChecked.SignalAndWait(TimeSpan.FromSeconds(20)), Is.True);
                    }

                    return new PlayerContext(this.CreateDbContext(), new RepositoryProvider(NullLoggerFactory.Instance, null, new ContextStack()), NullLogger<PlayerContext>.Instance);
                },
                300);
            var (accountId, userId) = getLink(index);
            return await reward.GrantAsync(accountId, userId).ConfigureAwait(false);
        }))).ConfigureAwait(false);
    }

    private GrantDbContext CreateDbContext() => new(new DbContextOptionsBuilder<GrantDbContext>().UseNpgsql(this._connectionString).Options);

    private sealed class GrantDbContext(DbContextOptions<GrantDbContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var grants = modelBuilder.Entity<CashShopCoinGrant>();
            grants.ToTable(TableName, "public");
            grants.HasKey(grant => grant.Id);
            grants.HasIndex(grant => grant.Reference).IsUnique();
        }
    }
}
