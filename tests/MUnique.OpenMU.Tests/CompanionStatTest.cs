// <copyright file="CompanionStatTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using System.Threading;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Administration;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.Interfaces;

/// <summary>
/// Tests for <see cref="GameServerCompanion"/> and <see cref="CompanionStatRules"/>.
/// </summary>
[TestFixture]
public class CompanionStatTest
{
    private const string LoginName = "hero";
    private const string CharacterName = "Hero";

    private IGameContext _gameContext = null!;
    private Player _player = null!;
    private GameServerCompanion _companion = null!;

    /// <summary>
    /// Sets up a player in the game with 100 free points.
    /// </summary>
    [SetUp]
    public async Task SetUpAsync()
    {
        this._gameContext = GameContextTestHelper.CreateGameContext();
        this._player = await PlayerTestHelper.CreatePlayerAsync(this._gameContext).ConfigureAwait(false);
        this._player.Account!.LoginName = LoginName;
        this._player.SelectedCharacter!.Name = CharacterName;
        this._player.SelectedCharacter.LevelUpPoints = 100;
        await this._gameContext.AddPlayerAsync(this._player).ConfigureAwait(false);
        this._companion = new GameServerCompanion(this._gameContext);
    }

    /// <summary>
    /// Tests that the points of a playing character are assigned.
    /// </summary>
    [Test]
    public async Task AssignsWhilePlayingAsync()
    {
        var before = this.GetStrength(await this.GetCharacterAsync().ConfigureAwait(false));

        var result = await this.AssignAsync(CompanionStat.Strength, 30).ConfigureAwait(false);

        Assert.That(result.Outcome, Is.EqualTo(CompanionStatOutcome.Assigned));
        Assert.That(result.Assigned, Is.EqualTo(30));
        Assert.That(this.GetStrength(result.Character!), Is.EqualTo(before + 30));
        Assert.That(result.Character!.FreePoints, Is.EqualTo(70));
        Assert.That(result.Character.State, Is.EqualTo(CompanionCharacterState.Playing));
        Assert.That(this._player.Attributes![Stats.BaseStrength], Is.EqualTo(before + 30));
        Assert.That(this._player.SelectedCharacter!.LevelUpPoints, Is.EqualTo(70));
    }

    /// <summary>
    /// Tests that refused assignments don't change anything.
    /// </summary>
    /// <param name="stat">The stat.</param>
    /// <param name="amount">The amount.</param>
    /// <param name="expected">The expected outcome.</param>
    [TestCase(CompanionStat.Strength, 101, CompanionStatOutcome.NotEnoughPoints)]
    [TestCase(CompanionStat.Leadership, 1, CompanionStatOutcome.StatNotAvailable)]
    public async Task RefusalsChangeNothingAsync(CompanionStat stat, int amount, CompanionStatOutcome expected)
    {
        var before = this.GetStrength(await this.GetCharacterAsync().ConfigureAwait(false));

        var result = await this.AssignAsync(stat, (ushort)amount).ConfigureAwait(false);

        Assert.That(result.Outcome, Is.EqualTo(expected));
        Assert.That(this._player.SelectedCharacter!.LevelUpPoints, Is.EqualTo(100));
        Assert.That(this.GetStrength(await this.GetCharacterAsync().ConfigureAwait(false)), Is.EqualTo(before));
    }

    /// <summary>
    /// Tests that the same request sent twice, e.g. by a double tap, is only assigned once.
    /// </summary>
    [Test]
    public async Task RepeatedRequestIsAssignedOnceAsync()
    {
        var before = this.GetStrength(await this.GetCharacterAsync().ConfigureAwait(false));

        var first = await this.AssignAsync(CompanionStat.Strength, 10, before).ConfigureAwait(false);
        var second = await this.AssignAsync(CompanionStat.Strength, 10, before).ConfigureAwait(false);

        Assert.That(first.Outcome, Is.EqualTo(CompanionStatOutcome.Assigned));
        Assert.That(second.Outcome, Is.EqualTo(CompanionStatOutcome.ValueChanged));
        Assert.That(this._player.SelectedCharacter!.LevelUpPoints, Is.EqualTo(90));
    }

    /// <summary>
    /// Tests that another character than the played one can't be changed, because it's loaded by the session.
    /// </summary>
    [Test]
    public async Task OtherCharacterIsBusyAsync()
    {
        var result = await this._companion.AssignCompanionStatAsync(LoginName, "Other", CompanionStat.Strength, 1, null, CancellationToken.None).ConfigureAwait(false);

        Assert.That(result.Outcome, Is.EqualTo(CompanionStatOutcome.Busy));
    }

    /// <summary>
    /// Tests that an account at the character selection has a session, but no character.
    /// </summary>
    [Test]
    public async Task CharacterSelectionIsBusyAsync()
    {
        await this._player.PlayerState.TryAdvanceToAsync(PlayerState.CharacterSelection).ConfigureAwait(false);

        var session = await this._companion.GetCompanionSessionAsync(LoginName, CancellationToken.None).ConfigureAwait(false);
        var result = await this.AssignAsync(CompanionStat.Strength, 1).ConfigureAwait(false);

        Assert.That(session, Is.EqualTo(new CompanionSession(null)));
        Assert.That(result.Outcome, Is.EqualTo(CompanionStatOutcome.Busy));
    }

    /// <summary>
    /// Tests that an unknown account has no session.
    /// </summary>
    [Test]
    public async Task UnknownAccountHasNoSessionAsync()
    {
        Assert.That(await this._companion.GetCompanionSessionAsync("nobody", CancellationToken.None).ConfigureAwait(false), Is.Null);
    }

    /// <summary>
    /// Tests that an offline leveling character is found although nobody is connected, and that points can be assigned.
    /// </summary>
    [Test]
    public async Task AssignsWhileOfflineLevelingAsync()
    {
        await this._gameContext.RemovePlayerAsync(this._player).ConfigureAwait(false);
        var offlinePlayer = await PlayerTestHelper.CreateOfflineLevelingPlayerAsync(this._gameContext).ConfigureAwait(false);
        offlinePlayer.Account!.LoginName = LoginName;
        offlinePlayer.SelectedCharacter!.Name = CharacterName;
        offlinePlayer.SelectedCharacter.LevelUpPoints = 10;
        this._gameContext.OfflinePlayerManager.TryAdd(LoginName, offlinePlayer);

        var result = await this.AssignAsync(CompanionStat.Energy, 10).ConfigureAwait(false);

        Assert.That(result.Outcome, Is.EqualTo(CompanionStatOutcome.Assigned));
        Assert.That(result.Character!.State, Is.EqualTo(CompanionCharacterState.OfflineLeveling));
        Assert.That(result.Character.OfflineLeveling, Is.Not.Null);
        Assert.That(result.Character.FreePoints, Is.Zero);
    }

    /// <summary>
    /// Tests that a saved character gets only the points up to the maximum, and keeps the others.
    /// </summary>
    [Test]
    public void SavedCharacterStopsAtMaximum()
    {
        var character = this._player.SelectedCharacter!;
        var strength = character.CharacterClass!.GetStatAttribute(Stats.BaseStrength)!;
        var current = this.GetStrength(CompanionCharacterReader.Read(character, []));
        var maximum = new AttributeSystem.AttributeDefinition(Stats.BaseStrength.Id, "Base Strength", string.Empty) { MaximumValue = current + 5 };
        character.CharacterClass.StatAttributes.Remove(strength);
        character.CharacterClass.StatAttributes.Add(new DataModel.Configuration.StatAttributeDefinition(maximum, 28, true));

        var result = CompanionStatRules.Assign(character, [], CompanionStat.Strength, 50, null);
        var again = CompanionStatRules.Assign(character, [], CompanionStat.Strength, 50, null);

        Assert.That(result.Assigned, Is.EqualTo(5));
        Assert.That(result.Character!.FreePoints, Is.EqualTo(95));
        Assert.That(again.Outcome, Is.EqualTo(CompanionStatOutcome.MaximumReached));
        Assert.That(character.LevelUpPoints, Is.EqualTo(95));
    }

    private int GetStrength(CompanionCharacter character) => character.Stats.Single(s => s.Stat == CompanionStat.Strength).Value;

    private async ValueTask<CompanionCharacter> GetCharacterAsync()
        => (await this._companion.GetCompanionSessionAsync(LoginName, CancellationToken.None).ConfigureAwait(false))!.Character!;

    private ValueTask<CompanionStatResult> AssignAsync(CompanionStat stat, ushort amount, int? expectedValue = null)
        => this._companion.AssignCompanionStatAsync(LoginName, CharacterName, stat, amount, expectedValue, CancellationToken.None);
}
