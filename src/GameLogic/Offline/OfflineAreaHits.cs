// <copyright file="OfflineAreaHits.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Offline;

using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.PlayerActions.Skills;
using MUnique.OpenMU.Pathfinding;

/// <summary>
/// MU Volta: the hits of an area skill of an offline session: which monsters are hit, and the further hits of skills
/// which hit the same target several times per cast, e.g. Flame, Evil Spirit, Triple Shot or Pollution. They are the
/// same as in the <see cref="AreaSkillAttackAction"/> of a connected player.
/// </summary>
/// <remarks>
/// The delayed hits are applied by the ticks of the offline session instead of own tasks, so they never overlap
/// with the other actions of the session.
/// </remarks>
internal sealed class OfflineAreaHits
{
    private const short PollutionSkillId = 225;
    private const short HellfireSkillId = 10;
    private const short EarthshakeSkillId = 62;
    private const short LightningShockSkillId = 230;

    /// <summary>The Lagul of Pollution hits every second for five more seconds.</summary>
    private const int PollutionRounds = 5;
    private const int PollutionRoundMilliseconds = 1000;

    private readonly OfflinePlayer _player;
    private readonly Func<Monster, bool> _isAttackable;
    private readonly List<PendingRound> _pendingRounds = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="OfflineAreaHits"/> class.
    /// </summary>
    /// <param name="player">The offline player.</param>
    /// <param name="isAttackable">Determines whether the session may attack the monster.</param>
    public OfflineAreaHits(OfflinePlayer player, Func<Monster, bool> isAttackable)
    {
        this._player = player;
        this._isAttackable = isAttackable;
    }

    /// <summary>
    /// Gets a value indicating whether delayed hits have to be applied now.
    /// </summary>
    public bool IsAnyDue => this._pendingRounds.Exists(round => round.RemainingTicks <= 0);

    /// <summary>
    /// Lets one tick of <see cref="ClientSwingTime.TickMilliseconds"/> pass.
    /// </summary>
    public void AdvanceTick() => this._pendingRounds.ForEach(round => round.RemainingTicks--);

    /// <summary>
    /// Applies the delayed hits which are due.
    /// </summary>
    public async ValueTask ApplyDueHitsAsync()
    {
        var dueRounds = this._pendingRounds.Where(round => round.RemainingTicks <= 0).ToList();
        this._pendingRounds.RemoveAll(round => round.RemainingTicks <= 0);
        foreach (var round in dueRounds)
        {
            await this.ApplyRoundAsync(round).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Gets the monsters which are hit by a cast right away, selected like for a connected player, with their number of hits.
    /// </summary>
    /// <param name="skillEntry">The skill entry.</param>
    /// <param name="target">The target.</param>
    /// <param name="rotation">The rotation of the cast.</param>
    /// <returns>The monsters with their number of hits; more than one hit only by several projectiles.</returns>
    public IReadOnlyCollection<(Monster Monster, int Hits)> GetFirstHits(SkillEntry skillEntry, IAttackable target, byte rotation)
    {
        if (skillEntry.Skill is not { } skill)
        {
            return [];
        }

        var monsters = this.GetMonsters(skill, this.GetAreaCenter(skill, target), rotation, target.Id);
        if (IsShootingSeveralProjectiles(skill))
        {
            return AreaSkillAttackAction.CountProjectileHits(this._player, skillEntry, monsters, rotation)
                .Select(entry => ((Monster)entry.Key, entry.Value))
                .ToList();
        }

        return monsters.Take(GetMaximumHits(skill)).Select(monster => (monster, 1)).ToList();
    }

    /// <summary>
    /// Gets the point which the client sends as center of the area: its own position for the skills which are cast
    /// around the caster, otherwise the position of the target.
    /// </summary>
    /// <param name="skill">The skill.</param>
    /// <param name="target">The target.</param>
    /// <returns>The center of the area.</returns>
    public Point GetAreaCenter(Skill skill, IAttackable target)
        => skill.GetBaseSkill().Number is HellfireSkillId or EarthshakeSkillId or LightningShockSkillId
            ? this._player.Position
            : target.Position;

    /// <summary>
    /// Schedules the further hits of a cast; those without a delay are applied immediately.
    /// </summary>
    /// <param name="skillEntry">The skill entry.</param>
    /// <param name="target">The target.</param>
    /// <param name="rotation">The rotation of the cast.</param>
    /// <param name="isCombo">If set to <c>true</c>, the cast completed a combo.</param>
    public async ValueTask StartAsync(SkillEntry skillEntry, IAttackable target, byte rotation, bool isCombo)
    {
        if (skillEntry.Skill is not { AreaSkillSettings: { } settings } skill || this._player.CurrentMap is not { } map)
        {
            return;
        }

        var center = this.GetAreaCenter(skill, target);
        if (!IsShootingSeveralProjectiles(skill))
        {
            for (var round = 1; round < settings.MaximumNumberOfHitsPerTarget; round++)
            {
                var delay = settings.DelayBetweenHits.TotalMilliseconds * round;
                await this.StartRoundAsync(new(skillEntry, target.Id, center, rotation, isCombo, map, round, false, ToTicks(delay))).ConfigureAwait(false);
            }
        }

        if (skill.GetBaseSkill().Number == PollutionSkillId)
        {
            for (var round = 1; round <= PollutionRounds; round++)
            {
                await this.StartRoundAsync(new(skillEntry, target.Id, center, rotation, false, map, round, true, ToTicks(PollutionRoundMilliseconds * round))).ConfigureAwait(false);
            }
        }
    }

    private static bool IsShootingSeveralProjectiles(Skill skill)
        => skill.AreaSkillSettings is { UseFrustumFilter: true, ProjectileCount: > 1 };

    private static int GetMaximumHits(Skill skill)
        => skill.AreaSkillSettings is { MaximumNumberOfHitsPerAttack: > 0 } settings ? settings.MaximumNumberOfHitsPerAttack : int.MaxValue;

    private static int ToTicks(double milliseconds) => (int)(milliseconds / ClientSwingTime.TickMilliseconds);

    private async ValueTask StartRoundAsync(PendingRound round)
    {
        if (round.RemainingTicks > 0)
        {
            this._pendingRounds.Add(round);
        }
        else
        {
            await this.ApplyRoundAsync(round).ConfigureAwait(false);
        }
    }

    private async ValueTask ApplyRoundAsync(PendingRound round)
    {
        if (!this._player.IsAlive
            || !ReferenceEquals(this._player.CurrentMap, round.Map)
            || this._player.IsAtSafezone()
            || round.SkillEntry.Skill is not { AreaSkillSettings: { } settings } skill)
        {
            return;
        }

        var monsters = this.GetMonsters(skill, round.Center, round.Rotation, round.TargetId).Take(GetMaximumHits(skill)).ToList();
        foreach (var monster in monsters)
        {
            if (round.IsCertain || AreaSkillAttackAction.RollHitChance(settings, this._player.GetDistanceTo(monster), round.Number))
            {
                var damageFactor = round.IsCertain ? 1.0 : FollowUpHitDamage.Of(skill.Number, round.Number + 1);
                await AreaSkillAttackAction.ApplySkillAsync(this._player, round.SkillEntry, monster, round.Center, round.IsCombo, damageFactor).ConfigureAwait(false);
            }
        }
    }

    private List<Monster> GetMonsters(Skill skill, Point center, byte rotation, ushort targetId)
        => AreaSkillTargetSelector.GetTargets(this._player, center, skill, rotation, targetId)
            .OfType<Monster>()
            .Where(this._isAttackable)
            .ToList();

    private sealed record PendingRound(SkillEntry SkillEntry, ushort TargetId, Point Center, byte Rotation, bool IsCombo, GameMap Map, int Number, bool IsCertain, int Ticks)
    {
        /// <summary>Gets or sets the number of ticks until the hits are applied.</summary>
        public int RemainingTicks { get; set; } = Ticks;
    }
}
