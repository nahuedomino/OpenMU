// <copyright file="BuffHandlerTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests.Offline;

using Moq;
using NUnit.Framework;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.MiniGames;
using MUnique.OpenMU.GameLogic.MuHelper;
using MUnique.OpenMU.GameLogic.Offline;
using MUnique.OpenMU.GameServer.RemoteView.MuHelper;
using MUnique.OpenMU.Pathfinding;

/// <summary>
/// Tests for <see cref="BuffHandler"/>.
/// </summary>
[TestFixture]
public class BuffHandlerTests
{
    private IGameContext _gameContext = null!;

    /// <summary>
    /// Sets up a fresh game context before each test.
    /// </summary>
    [SetUp]
    public void SetUp()
    {
        this._gameContext = GameContextTestHelper.CreateGameContext();
    }

    /// <summary>
    /// Tests that <see cref="BuffHandler.PerformBuffsAsync"/> returns true immediately
    /// when no buff skills are configured.
    /// </summary>
    [Test]
    public async ValueTask ReturnsTrueWhenNoBuffsConfiguredAsync()
    {
        // Arrange
        var player = await this.CreateOfflinePlayerAsync().ConfigureAwait(false);
        var config = new MuHelperSettings
        {
            BuffSkill0Id = 0,
            BuffSkill1Id = 0,
            BuffSkill2Id = 0,
        };

        var handler = new BuffHandler(player, config);

        // Act
        var result = await handler.PerformBuffsAsync().ConfigureAwait(false);

        // Assert
        Assert.That(result, Is.True);
    }

    /// <summary>
    /// Tests that <see cref="BuffHandler.PerformBuffsAsync"/> returns true when config is null.
    /// </summary>
    [Test]
    public async ValueTask ReturnsTrueWhenConfigNullAsync()
    {
        // Arrange
        var player = await this.CreateOfflinePlayerAsync().ConfigureAwait(false);
        var handler = new BuffHandler(player, null);

        // Act
        var result = await handler.PerformBuffsAsync().ConfigureAwait(false);

        // Assert
        Assert.That(result, Is.True);
    }

    /// <summary>
    /// Tests that a self buff isn't applied when the player can't pay its mana costs,
    /// like it's the case when a human player casts it.
    /// </summary>
    [Test]
    public async ValueTask SelfBuffIsNotAppliedWithoutEnoughManaAsync()
    {
        var player = await this.CreateOfflinePlayerAsync().ConfigureAwait(false);
        var skill = await AddSelfBuffSkillAsync(player, manaCost: 20).ConfigureAwait(false);
        player.Attributes![Stats.CurrentHealth] = 100;
        player.Attributes[Stats.CurrentMana] = 10;
        var handler = new BuffHandler(player, new MuHelperSettings { BuffSkill0Id = skill.Number, HuntingRange = 5 });

        var result = await handler.PerformBuffsAsync().ConfigureAwait(false);

        Assert.That(result, Is.True);
        Assert.That(player.MagicEffectList.HasEffect(skill.MagicEffectDef!), Is.False);
        Assert.That(player.Attributes[Stats.CurrentMana], Is.EqualTo(10));
    }

    /// <summary>
    /// Tests that a self buff consumes its mana costs when it's applied.
    /// </summary>
    [Test]
    public async ValueTask SelfBuffConsumesManaAsync()
    {
        var player = await this.CreateOfflinePlayerAsync().ConfigureAwait(false);
        var skill = await AddSelfBuffSkillAsync(player, manaCost: 20).ConfigureAwait(false);
        player.Attributes![Stats.CurrentHealth] = 100;
        player.Attributes[Stats.CurrentMana] = 30;
        var handler = new BuffHandler(player, new MuHelperSettings { BuffSkill0Id = skill.Number, HuntingRange = 5 });

        try
        {
            var result = await handler.PerformBuffsAsync().ConfigureAwait(false);

            Assert.That(result, Is.False);
            Assert.That(player.MagicEffectList.HasEffect(skill.MagicEffectDef!), Is.True);
            Assert.That(player.Attributes[Stats.CurrentMana], Is.EqualTo(10));
        }
        finally
        {
            await player.MagicEffectList.ClearAllEffectsAsync().ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Without the mana for Infinity Arrow, the character saves for it: it holds its attacks, and the other
    /// buffs don't spend the mana either.
    /// </summary>
    [Test]
    public async ValueTask SavesForTheMissingAmmunitionBuffAsync()
    {
        var (player, infinityArrow, otherBuff) = await this.CreateArcherAsync(mana: 30).ConfigureAwait(false);
        var handler = new BuffHandler(player, new MuHelperSettings { BuffSkill0Id = otherBuff.Number, BuffSkill1Id = infinityArrow.Number });

        var result = await handler.PerformBuffsAsync().ConfigureAwait(false);

        Assert.That(result, Is.True);
        Assert.That(handler.IsSavingForBuff, Is.True);
        Assert.That(player.Attributes![Stats.CurrentMana], Is.EqualTo(30));
        Assert.That(player.MagicEffectList.HasEffect(otherBuff.MagicEffectDef!), Is.False);
    }

    /// <summary>
    /// As soon as the mana is there, Infinity Arrow is cast before the other buffs, which are saved for afterwards.
    /// </summary>
    [Test]
    public async ValueTask CastsTheAmmunitionBuffFirstOnceAffordableAsync()
    {
        var (player, infinityArrow, otherBuff) = await this.CreateArcherAsync(mana: 30).ConfigureAwait(false);
        var handler = new BuffHandler(player, new MuHelperSettings { BuffSkill0Id = otherBuff.Number, BuffSkill1Id = infinityArrow.Number });

        try
        {
            await handler.PerformBuffsAsync().ConfigureAwait(false);
            player.Attributes![Stats.CurrentMana] = 55;
            var result = await handler.PerformBuffsAsync().ConfigureAwait(false);

            Assert.That(result, Is.False);
            Assert.That(player.MagicEffectList.HasEffect(infinityArrow.MagicEffectDef!), Is.True);
            Assert.That(player.Attributes[Stats.CurrentMana], Is.EqualTo(5));

            await handler.PerformBuffsAsync().ConfigureAwait(false);
            Assert.That(handler.IsSavingForBuff, Is.True, "The other buff is still missing");
        }
        finally
        {
            await player.MagicEffectList.ClearAllEffectsAsync().ConfigureAwait(false);
        }
    }

    /// <summary>
    /// A character which can't save up the mana in time goes on attacking instead of standing idle.
    /// </summary>
    [Test]
    public async ValueTask StopsSavingAfterTheMaximumWaitAsync()
    {
        var (player, infinityArrow, _) = await this.CreateArcherAsync(mana: 30).ConfigureAwait(false);
        var handler = new BuffHandler(player, new MuHelperSettings { BuffSkill0Id = infinityArrow.Number })
        {
            MaximumBuffWait = TimeSpan.Zero,
        };

        await handler.PerformBuffsAsync().ConfigureAwait(false);

        Assert.That(handler.IsSavingForBuff, Is.False);
    }

    /// <summary>
    /// Every class saves for its missing buff, but not for one whose level it doesn't have or whose costs it can never pay.
    /// </summary>
    /// <param name="manaCost">The mana costs of the buff.</param>
    /// <param name="requiredLevel">The level which the buff requires.</param>
    /// <param name="isSaving">Whether the attacks should wait for the buff.</param>
    [TestCase(20, 0, true)]
    [TestCase(20, 400, false)]
    [TestCase(1000000, 0, false)]
    public async ValueTask SavesForAnyMissingBuffWhichCanBePaidAsync(int manaCost, int requiredLevel, bool isSaving)
    {
        var player = await this.CreateOfflinePlayerAsync().ConfigureAwait(false);
        var skill = await AddSelfBuffSkillAsync(player, manaCost).ConfigureAwait(false);
        skill.Requirements.Add(new Persistence.BasicModel.AttributeRequirement { Attribute = Stats.Level, MinimumValue = requiredLevel });
        player.Attributes![Stats.CurrentHealth] = 100;
        player.Attributes[Stats.CurrentMana] = 10;
        Assert.That(player.Attributes[Stats.MaximumMana], Is.GreaterThanOrEqualTo(20).And.LessThan(1000000));
        var handler = new BuffHandler(player, new MuHelperSettings { BuffSkill0Id = skill.Number });

        await handler.PerformBuffsAsync().ConfigureAwait(false);

        Assert.That(handler.IsSavingForBuff, Is.EqualTo(isSaving));
    }

    /// <summary>
    /// A buff which is still active is only refreshed by the timer, the attacks don't wait for that.
    /// </summary>
    [Test]
    public async ValueTask DoesNotSaveForTheRefreshOfAnActiveBuffAsync()
    {
        var player = await this.CreateOfflinePlayerAsync().ConfigureAwait(false);
        var skill = await AddSelfBuffSkillAsync(player, manaCost: 20).ConfigureAwait(false);
        player.Attributes![Stats.CurrentHealth] = 100;
        player.Attributes[Stats.CurrentMana] = 30;
        var handler = new BuffHandler(player, new MuHelperSettings { BuffSkill0Id = skill.Number, BuffOnDuration = true, BuffCastIntervalSeconds = 1 });

        try
        {
            Assert.That(await handler.PerformBuffsAsync().ConfigureAwait(false), Is.False);
            await Task.Delay(1100).ConfigureAwait(false);
            await handler.PerformBuffsAsync().ConfigureAwait(false);

            Assert.That(player.Attributes[Stats.CurrentMana], Is.EqualTo(10));
            Assert.That(handler.IsSavingForBuff, Is.False);
        }
        finally
        {
            await player.MagicEffectList.ClearAllEffectsAsync().ConfigureAwait(false);
        }
    }

    /// <summary>
    /// A buff which is missing on a party member holds the attacks as well, unless the party isn't supported.
    /// </summary>
    /// <param name="supportParty">Whether the party is supported.</param>
    [TestCase(true)]
    [TestCase(false)]
    public async ValueTask SavesForTheMissingBuffOfAPartyMemberAsync(bool supportParty)
    {
        var player = await this.CreateOfflinePlayerAsync().ConfigureAwait(false);
        var member = await PlayerTestHelper.CreatePlayerAsync(this._gameContext).ConfigureAwait(false);
        var skill = await AddSelfBuffSkillAsync(player, manaCost: 20, SkillTarget.Explicit).ConfigureAwait(false);
        player.Attributes![Stats.CurrentHealth] = 100;
        player.Attributes[Stats.CurrentMana] = 30;
        var map = CreateMap(1);
        player.SetCurrentMapSilently(map);
        member.SetCurrentMapSilently(map);
        member.Position = player.Position;
        player.IsAlive = true;
        member.IsAlive = true;
        var party = this._gameContext.PartyManager.CreateParty();
        await party.AddAsync(player).ConfigureAwait(false);
        await party.AddAsync(member).ConfigureAwait(false);
        var handler = new BuffHandler(player, new MuHelperSettings { BuffSkill0Id = skill.Number, SupportParty = supportParty });

        try
        {
            Assert.That(await handler.PerformBuffsAsync().ConfigureAwait(false), Is.False);
            await handler.PerformBuffsAsync().ConfigureAwait(false);

            Assert.That(member.MagicEffectList.HasEffect(skill.MagicEffectDef!), Is.False);
            Assert.That(handler.IsSavingForBuff, Is.EqualTo(supportParty));
        }
        finally
        {
            await player.MagicEffectList.ClearAllEffectsAsync().ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Tests that a buff isn't cast while the player is stunned or asleep,
    /// like it's the case when a human player casts it.
    /// </summary>
    /// <param name="stateAttributeName">The name of the attribute of the state.</param>
    [TestCase(nameof(Stats.IsStunned))]
    [TestCase(nameof(Stats.IsAsleep))]
    public async ValueTask BuffIsNotAppliedWhileIncapacitatedAsync(string stateAttributeName)
    {
        var stateAttribute = stateAttributeName == nameof(Stats.IsStunned) ? Stats.IsStunned : Stats.IsAsleep;
        var player = await this.CreateOfflinePlayerAsync().ConfigureAwait(false);
        var skill = await AddSelfBuffSkillAsync(player, manaCost: 20).ConfigureAwait(false);
        player.Attributes![Stats.CurrentHealth] = 100;
        player.Attributes[Stats.CurrentMana] = 30;
        player.Attributes.AddElement(new AttributeSystem.ConstantElement(1), stateAttribute);
        var handler = new BuffHandler(player, new MuHelperSettings { BuffSkill0Id = skill.Number, HuntingRange = 5 });

        var result = await handler.PerformBuffsAsync().ConfigureAwait(false);

        Assert.That(result, Is.True);
        Assert.That(player.MagicEffectList.HasEffect(skill.MagicEffectDef!), Is.False);
        Assert.That(player.Attributes[Stats.CurrentMana], Is.EqualTo(30));
    }

    /// <summary>
    /// Tests that a buff isn't cast when the current mini game doesn't allow the skill,
    /// like it's the case when a human player casts it.
    /// </summary>
    [Test]
    public async ValueTask BuffIsNotAppliedWhenMiniGameDisallowsItAsync()
    {
        var player = await this.CreateOfflinePlayerAsync().ConfigureAwait(false);
        var skill = await AddSelfBuffSkillAsync(player, manaCost: 20).ConfigureAwait(false);
        player.Attributes![Stats.CurrentHealth] = 100;
        player.Attributes[Stats.CurrentMana] = 30;
        var miniGame = this.CreateMiniGameMock();
        miniGame.Setup(g => g.IsSkillAllowed(It.IsAny<Skill>(), It.IsAny<Player>(), It.IsAny<IAttackable>())).Returns(false);
        player.CurrentMiniGame = miniGame.Object;
        var handler = new BuffHandler(player, new MuHelperSettings { BuffSkill0Id = skill.Number, HuntingRange = 5 });

        try
        {
            var result = await handler.PerformBuffsAsync().ConfigureAwait(false);

            Assert.That(result, Is.True);
            Assert.That(player.MagicEffectList.HasEffect(skill.MagicEffectDef!), Is.False);
            Assert.That(player.Attributes[Stats.CurrentMana], Is.EqualTo(30));
            miniGame.Verify(g => g.IsSkillAllowed(skill, player, player), Times.Once);
        }
        finally
        {
            player.CurrentMiniGame = null;
        }
    }

    /// <summary>
    /// Tests that an unaffordable buff which targets the party is reported as not applied,
    /// so that the helper continues with healing, picking up items and attacking.
    /// </summary>
    [Test]
    public async ValueTask UnaffordablePartyBuffLetsTheLoopContinueAsync()
    {
        var player = await this.CreateOfflinePlayerAsync().ConfigureAwait(false);
        var skill = await AddSelfBuffSkillAsync(player, manaCost: 20, SkillTarget.ImplicitParty).ConfigureAwait(false);
        player.Attributes![Stats.CurrentHealth] = 100;
        player.Attributes[Stats.CurrentMana] = 10;
        var handler = new BuffHandler(player, new MuHelperSettings { BuffSkill0Id = skill.Number, HuntingRange = 5 });

        var result = await handler.PerformBuffsAsync().ConfigureAwait(false);

        Assert.That(result, Is.True);
        Assert.That(player.MagicEffectList.HasEffect(skill.MagicEffectDef!), Is.False);
        Assert.That(player.Attributes[Stats.CurrentMana], Is.EqualTo(10));
    }

    /// <summary>
    /// Tests that a party member gets buffed when it's on the same map, and not when it's on another map
    /// at the same coordinates.
    /// </summary>
    /// <param name="sameMap">Whether the party member is on the same map.</param>
    [TestCase(true)]
    [TestCase(false)]
    public async ValueTask PartyMemberIsOnlyBuffedOnTheSameMapAsync(bool sameMap)
    {
        var player = await this.CreateOfflinePlayerAsync().ConfigureAwait(false);
        var member = await PlayerTestHelper.CreatePlayerAsync(this._gameContext).ConfigureAwait(false);
        var skill = await AddSelfBuffSkillAsync(player, manaCost: 20, SkillTarget.Explicit).ConfigureAwait(false);
        player.Attributes![Stats.CurrentHealth] = 100;
        player.Attributes[Stats.CurrentMana] = 50;
        var map = CreateMap(1);
        player.SetCurrentMapSilently(map);
        member.SetCurrentMapSilently(sameMap ? map : CreateMap(2));
        player.Position = new Point(100, 100);
        member.Position = new Point(100, 100);
        player.IsAlive = true;
        member.IsAlive = true;
        var party = this._gameContext.PartyManager.CreateParty();
        await party.AddAsync(player).ConfigureAwait(false);
        await party.AddAsync(member).ConfigureAwait(false);
        var handler = new BuffHandler(player, new MuHelperSettings { BuffSkill0Id = skill.Number, HuntingRange = 5, SupportParty = true });

        try
        {
            // The first cast buffs the player itself, the second one the party member.
            Assert.That(await handler.PerformBuffsAsync().ConfigureAwait(false), Is.False);
            var result = await handler.PerformBuffsAsync().ConfigureAwait(false);

            Assert.That(result, Is.EqualTo(!sameMap));
            Assert.That(member.MagicEffectList.HasEffect(skill.MagicEffectDef!), Is.EqualTo(sameMap));
            Assert.That(player.Attributes[Stats.CurrentMana], Is.EqualTo(sameMap ? 10 : 30));
        }
        finally
        {
            await player.MagicEffectList.ClearAllEffectsAsync().ConfigureAwait(false);
            await member.MagicEffectList.ClearAllEffectsAsync().ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Tests that the periodic refresh ("Buff Duration" with a casting interval) recasts the active buffs
    /// on the player and on every party member before they run out, not only the first one.
    /// </summary>
    [Test]
    public async ValueTask PeriodicRefreshRecastsActiveBuffsOnThePlayerAndThePartyAsync()
    {
        var player = await this.CreateOfflinePlayerAsync().ConfigureAwait(false);
        var member = await PlayerTestHelper.CreatePlayerAsync(this._gameContext).ConfigureAwait(false);
        var skill = await AddSelfBuffSkillAsync(player, manaCost: 10, SkillTarget.Explicit).ConfigureAwait(false);
        player.Attributes![Stats.CurrentHealth] = 100;
        player.Attributes[Stats.CurrentMana] = 100;
        var map = CreateMap(1);
        player.SetCurrentMapSilently(map);
        member.SetCurrentMapSilently(map);
        player.Position = new Point(100, 100);
        member.Position = new Point(101, 100);
        player.IsAlive = true;
        member.IsAlive = true;
        var party = this._gameContext.PartyManager.CreateParty();
        await party.AddAsync(player).ConfigureAwait(false);
        await party.AddAsync(member).ConfigureAwait(false);
        var settings = new MuHelperSettings
        {
            BuffSkill0Id = skill.Number,
            HuntingRange = 5,
            SupportParty = true,
            BuffOnDuration = true,
            BuffDurationForParty = true,
            BuffCastIntervalSeconds = 1,
        };
        var handler = new BuffHandler(player, settings);

        try
        {
            // The missing buffs: the player, then the member; then nothing is left to cast.
            Assert.That(await handler.PerformBuffsAsync().ConfigureAwait(false), Is.False);
            Assert.That(await handler.PerformBuffsAsync().ConfigureAwait(false), Is.False);
            Assert.That(await handler.PerformBuffsAsync().ConfigureAwait(false), Is.True);
            Assert.That(player.Attributes[Stats.CurrentMana], Is.EqualTo(80));

            await Task.Delay(1100).ConfigureAwait(false);

            // The interval has passed: both buffs are still active, and both are cast again, once.
            Assert.That(await handler.PerformBuffsAsync().ConfigureAwait(false), Is.False);
            Assert.That(await handler.PerformBuffsAsync().ConfigureAwait(false), Is.False);
            Assert.That(await handler.PerformBuffsAsync().ConfigureAwait(false), Is.True);
            Assert.That(player.Attributes[Stats.CurrentMana], Is.EqualTo(60));
        }
        finally
        {
            await player.MagicEffectList.ClearAllEffectsAsync().ConfigureAwait(false);
            await member.MagicEffectList.ClearAllEffectsAsync().ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Tests that a member who joins the party is buffed right away, even with its buff still running and without the
    /// "buff duration" options: the whole party gets every buff again once, as when the helper starts.
    /// </summary>
    [Test]
    public async ValueTask MemberWhoJoinsIsBuffedRightAwayAsync()
    {
        var player = await this.CreateOfflinePlayerAsync().ConfigureAwait(false);
        var member = await PlayerTestHelper.CreatePlayerAsync(this._gameContext).ConfigureAwait(false);
        var newcomer = await PlayerTestHelper.CreatePlayerAsync(this._gameContext).ConfigureAwait(false);
        var skill = await AddSelfBuffSkillAsync(player, manaCost: 10, SkillTarget.Explicit).ConfigureAwait(false);
        player.Attributes![Stats.CurrentHealth] = 100;
        player.Attributes[Stats.CurrentMana] = 100;
        player.SelectedCharacter!.Name = "Elf";
        member.SelectedCharacter!.Name = "Member";
        newcomer.SelectedCharacter!.Name = "Newcomer";
        var map = CreateMap(1);
        foreach (var p in new Player[] { player, member, newcomer })
        {
            p.SetCurrentMapSilently(map);
            p.Position = new Point(100, 100);
            p.IsAlive = true;
        }

        var party = this._gameContext.PartyManager.CreateParty();
        await party.AddAsync(player).ConfigureAwait(false);
        await party.AddAsync(member).ConfigureAwait(false);
        var handler = new BuffHandler(player, new MuHelperSettings { BuffSkill0Id = skill.Number, HuntingRange = 5, SupportParty = true });

        try
        {
            while (!await handler.PerformBuffsAsync().ConfigureAwait(false))
            {
            }

            Assert.That(player.Attributes[Stats.CurrentMana], Is.EqualTo(80));
            Assert.That(await handler.PerformBuffsAsync().ConfigureAwait(false), Is.True);

            // The newcomer's buff is still running (cast by someone else).
            await newcomer.MagicEffectList.AddEffectAsync(new MagicEffect(TimeSpan.FromSeconds(60), skill.MagicEffectDef!)).ConfigureAwait(false);
            await party.AddAsync(newcomer).ConfigureAwait(false);

            var casts = 0;
            while (!await handler.PerformBuffsAsync().ConfigureAwait(false))
            {
                casts++;
            }

            Assert.That(casts, Is.EqualTo(3));
            Assert.That(player.Attributes[Stats.CurrentMana], Is.EqualTo(50));
            Assert.That(await handler.PerformBuffsAsync().ConfigureAwait(false), Is.True);
        }
        finally
        {
            foreach (var p in new Player[] { player, member, newcomer })
            {
                await p.MagicEffectList.ClearAllEffectsAsync().ConfigureAwait(false);
            }
        }
    }

    /// <summary>
    /// Tests that a party member is buffed within the skill's reach (3 + 2 tiles) even with a hunting range of 1,
    /// as a player would buff by hand; with a hunting range of 1 an offline elf buffed only her neighbours.
    /// </summary>
    /// <param name="distance">The distance of the member in tiles.</param>
    /// <param name="buffed">Whether the member is expected to be buffed.</param>
    [TestCase(5, true)]
    [TestCase(6, false)]
    public async ValueTask PartyMemberIsBuffedWithinTheSkillRangeAsync(int distance, bool buffed)
    {
        var player = await this.CreateOfflinePlayerAsync().ConfigureAwait(false);
        var member = await PlayerTestHelper.CreatePlayerAsync(this._gameContext).ConfigureAwait(false);
        var skill = await AddSelfBuffSkillAsync(player, manaCost: 10, SkillTarget.Explicit).ConfigureAwait(false);
        player.Attributes![Stats.CurrentHealth] = 100;
        player.Attributes[Stats.CurrentMana] = 100;
        var map = CreateMap(1);
        player.SetCurrentMapSilently(map);
        member.SetCurrentMapSilently(map);
        player.Position = new Point(100, 100);
        member.Position = new Point((byte)(100 + distance), 100);
        player.IsAlive = true;
        member.IsAlive = true;
        var party = this._gameContext.PartyManager.CreateParty();
        await party.AddAsync(player).ConfigureAwait(false);
        await party.AddAsync(member).ConfigureAwait(false);
        var handler = new BuffHandler(player, new MuHelperSettings { BuffSkill0Id = skill.Number, HuntingRange = 1, SupportParty = true });

        try
        {
            Assert.That(await handler.PerformBuffsAsync().ConfigureAwait(false), Is.False);
            Assert.That(await handler.PerformBuffsAsync().ConfigureAwait(false), Is.EqualTo(!buffed));
            Assert.That(member.MagicEffectList.HasEffect(skill.MagicEffectDef!), Is.EqualTo(buffed));
        }
        finally
        {
            await player.MagicEffectList.ClearAllEffectsAsync().ConfigureAwait(false);
            await member.MagicEffectList.ClearAllEffectsAsync().ConfigureAwait(false);
        }
    }

    private static GameMap CreateMap(short number)
    {
        return new GameMap(new Persistence.BasicModel.GameMapDefinition { Number = number }, TimeSpan.FromMinutes(1), 8);
    }

    private async ValueTask<(OfflinePlayer Player, Skill InfinityArrow, Skill OtherBuff)> CreateArcherAsync(int mana, bool usesAmmunition = true)
    {
        var player = await this.CreateOfflinePlayerAsync().ConfigureAwait(false);
        var otherBuff = await AddSelfBuffSkillAsync(player, manaCost: 20).ConfigureAwait(false);
        var infinityArrow = await AddInfinityArrowAsync(player).ConfigureAwait(false);
        player.Attributes![Stats.CurrentHealth] = 100;
        player.Attributes[Stats.CurrentMana] = mana;
        if (usesAmmunition)
        {
            player.Attributes.AddElement(new AttributeSystem.ConstantElement(1), Stats.AmmunitionConsumptionRate);
        }

        return (player, infinityArrow, otherBuff);
    }

    /// <summary>
    /// Adds a buff like Infinity Arrow, which costs 50 mana and makes attacks free of ammunition.
    /// </summary>
    /// <param name="player">The player who learns it.</param>
    internal static async ValueTask<Skill> AddInfinityArrowAsync(OfflinePlayer player)
    {
        var effect = new Persistence.BasicModel.MagicEffectDefinition
        {
            Number = 77,
            Duration = new Persistence.BasicModel.PowerUpDefinitionValue { ConstantValue = { Value = 600 } },
        };
        var boost = new Persistence.BasicModel.PowerUpDefinitionValue();
        boost.ConstantValue.Value = 0;
        boost.ConstantValue.AggregateType = AttributeSystem.AggregateType.Multiplicate;
        effect.PowerUpDefinitions.Add(new Persistence.BasicModel.PowerUpDefinition { TargetAttribute = Stats.AmmunitionConsumptionRate, Boost = boost });
        var skill = new Persistence.BasicModel.Skill
        {
            Number = 77,
            SkillType = SkillType.Buff,
            Target = SkillTarget.ImplicitPlayer,
            MagicEffectDef = effect,
        };
        skill.ConsumeRequirements.Add(new Persistence.BasicModel.AttributeRequirement { Attribute = Stats.CurrentMana, MinimumValue = 50 });
        player.Attributes!.AddElement(new AttributeSystem.ConstantElement(100), Stats.MaximumMana);
        await player.SkillList!.AddLearnedSkillAsync(skill).ConfigureAwait(false);
        return skill;
    }

    private static async ValueTask<Skill> AddSelfBuffSkillAsync(OfflinePlayer player, int manaCost, SkillTarget target = SkillTarget.ImplicitPlayer)
    {
        var magicEffect = new Persistence.BasicModel.MagicEffectDefinition
        {
            Number = 200,
            Duration = new Persistence.BasicModel.PowerUpDefinitionValue { ConstantValue = { Value = 60 } },
        };
        var skill = new Persistence.BasicModel.Skill
        {
            Number = 200,
            SkillType = SkillType.Buff,
            Target = target,
            Range = 3,
            MagicEffectDef = magicEffect,
        };
        skill.ConsumeRequirements.Add(new Persistence.BasicModel.AttributeRequirement { Attribute = Stats.CurrentMana, MinimumValue = manaCost });
        await player.SkillList!.AddLearnedSkillAsync(skill).ConfigureAwait(false);
        return skill;
    }

    private Mock<MiniGameContext> CreateMiniGameMock()
    {
        var mapDefinition = new Persistence.BasicModel.GameMapDefinition { Number = 0 };
        var definition = new Persistence.BasicModel.MiniGameDefinition
        {
            Type = MiniGameType.ChaosCastle,
            Entrance = new Persistence.BasicModel.ExitGate { Map = mapDefinition },
        };
        var mapInitializer = new Mock<IMapInitializer>();
        mapInitializer.Setup(m => m.CreateGameMap(It.IsAny<GameMapDefinition>()))
            .Returns<GameMapDefinition>(map => new GameMap(map, TimeSpan.FromMinutes(1), 16));
        return new Mock<MiniGameContext>(
            new MiniGameMapKey(mapDefinition.Number, definition.GameLevel, string.Empty),
            definition,
            this._gameContext,
            mapInitializer.Object);
    }

    private async ValueTask<OfflinePlayer> CreateOfflinePlayerAsync()
    {
        return await PlayerTestHelper.CreateOfflineLevelingPlayerAsync(this._gameContext).ConfigureAwait(false);
    }

}
