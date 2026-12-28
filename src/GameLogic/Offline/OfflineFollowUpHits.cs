// <copyright file="OfflineFollowUpHits.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Offline;

using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.PlayerActions.Skills;
using MUnique.OpenMU.Pathfinding;

/// <summary>
/// MU Volta: the hits after the first one of an area skill which hits the same target several times per cast,
/// e.g. Flame, Evil Spirit, Triple Shot or Pollution. They are the same as in the <see cref="AreaSkillAttackAction"/>
/// of a connected player.
/// </summary>
/// <remarks>
/// The delayed hits are applied by the ticks of the offline session instead of own tasks, so they never overlap
/// with the other actions of the session.
/// </remarks>
internal sealed class OfflineFollowUpHits
{
    private const short PollutionSkillId = 225;
    private const short PhoenixShotSkillId = 270;

    /// <summary>The Lagul of Pollution hits every second for five more seconds.</summary>
    private const int PollutionRounds = 5;
    private const int PollutionRoundMilliseconds = 1000;

    /// <summary>The number of monsters around the target which are hit by every strike of Dragon Roar and Phoenix Shot.</summary>
    private const int CertainStreakNeighbors = 3;

    /// <summary>The maximum number of monsters around the target which are hit by every strike; beyond the certain ones with a chance of 50 %.</summary>
    private const int MaximumStreakNeighbors = 7;

    private readonly OfflinePlayer _player;
    private readonly Func<Monster, bool> _isAttackable;
    private readonly List<PendingRound> _pendingRounds = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="OfflineFollowUpHits"/> class.
    /// </summary>
    /// <param name="player">The offline player.</param>
    /// <param name="isAttackable">Determines whether the session may attack the monster.</param>
    public OfflineFollowUpHits(OfflinePlayer player, Func<Monster, bool> isAttackable)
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
    /// Gets the number of hits of each monster by the projectiles of a cast. It has to be determined before the first hit.
    /// </summary>
    /// <param name="skillEntry">The skill entry.</param>
    /// <param name="target">The target.</param>
    /// <param name="rotation">The rotation of the cast.</param>
    /// <returns>The number of hits; empty, if the skill doesn't shoot several projectiles.</returns>
    public IReadOnlyDictionary<IAttackable, int> GetProjectileHits(SkillEntry skillEntry, IAttackable target, byte rotation)
    {
        return skillEntry.Skill is { AreaSkillSettings: { UseFrustumFilter: true, ProjectileCount: > 1 } } skill
            ? AreaSkillAttackAction.CountProjectileHits(this._player, skillEntry, this.GetTargets(skill, target.Position, rotation, target.Id), rotation)
            : new Dictionary<IAttackable, int>();
    }

    /// <summary>
    /// Selects the monsters which are hit by every strike of a skill with several strikes per attack (Dragon Roar, Phoenix Shot):
    /// the target and some monsters around it.
    /// </summary>
    /// <param name="skill">The skill.</param>
    /// <param name="target">The target.</param>
    /// <param name="monsters">The monsters which are hit by the cast.</param>
    /// <returns>The monsters which are hit by every strike.</returns>
    public HashSet<Monster> SelectStreakTargets(Skill skill, IAttackable target, IReadOnlyCollection<Monster> monsters)
    {
        if (skill.NumberOfHitsPerAttack <= 1)
        {
            return [];
        }

        var range = skill.GetBaseSkill().Number == PhoenixShotSkillId ? 2 : 3;
        return monsters
            .Where(monster => !ReferenceEquals(monster, target) && monster.IsInRange(target.Position, range))
            .Take(MaximumStreakNeighbors)
            .Where((_, index) => index < CertainStreakNeighbors || Rand.NextRandomBool())
            .Concat(monsters.Where(monster => ReferenceEquals(monster, target)))
            .ToHashSet();
    }

    /// <summary>
    /// Applies the immediate further hits of a cast and schedules the delayed ones.
    /// </summary>
    /// <param name="skillEntry">The skill entry.</param>
    /// <param name="target">The target.</param>
    /// <param name="rotation">The rotation of the cast.</param>
    /// <param name="isCombo">If set to <c>true</c>, the cast completed a combo.</param>
    /// <param name="projectileHits">The result of <see cref="GetProjectileHits"/>.</param>
    public async ValueTask StartAsync(SkillEntry skillEntry, IAttackable target, byte rotation, bool isCombo, IReadOnlyDictionary<IAttackable, int> projectileHits)
    {
        foreach (var (hitTarget, hits) in projectileHits)
        {
            for (var hit = 2; hit <= hits && hitTarget is Monster monster && this._isAttackable(monster); hit++)
            {
                await monster.AttackByAsync(this._player, skillEntry, isCombo).ConfigureAwait(false);
            }
        }

        if (skillEntry.Skill is not { AreaSkillSettings: { } settings } skill || this._player.CurrentMap is not { } map)
        {
            return;
        }

        if (settings is not { UseFrustumFilter: true, ProjectileCount: > 1 })
        {
            for (var round = 1; round < settings.MaximumNumberOfHitsPerTarget; round++)
            {
                var delay = settings.DelayBetweenHits.TotalMilliseconds * round;
                await this.StartRoundAsync(new(skillEntry, target.Id, target.Position, rotation, isCombo, map, round, false, ToTicks(delay))).ConfigureAwait(false);
            }
        }

        if (skill.GetBaseSkill().Number == PollutionSkillId)
        {
            for (var round = 1; round <= PollutionRounds; round++)
            {
                await this.StartRoundAsync(new(skillEntry, target.Id, target.Position, rotation, false, map, round, true, ToTicks(PollutionRoundMilliseconds * round))).ConfigureAwait(false);
            }
        }
    }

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

        var monsters = this.GetTargets(skill, round.Center, round.Rotation, round.TargetId)
            .OfType<Monster>()
            .Where(this._isAttackable)
            .Take(settings.MaximumNumberOfHitsPerAttack > 0 ? settings.MaximumNumberOfHitsPerAttack : int.MaxValue)
            .ToList();
        foreach (var monster in monsters)
        {
            if (round.IsCertain || AreaSkillAttackAction.RollHitChance(settings, this._player.GetDistanceTo(monster), round.Number))
            {
                var damageFactor = round.IsCertain ? 1.0 : FollowUpHitDamage.Of(skill.Number, round.Number + 1);
                await monster.AttackByAsync(this._player, round.SkillEntry, round.IsCombo, damageFactor).ConfigureAwait(false);
            }
        }
    }

    private List<IAttackable> GetTargets(Skill skill, Point center, byte rotation, ushort targetId)
        => AreaSkillTargetSelector.GetTargets(this._player, center, skill, rotation, targetId).ToList();

    private sealed record PendingRound(SkillEntry SkillEntry, ushort TargetId, Point Center, byte Rotation, bool IsCombo, GameMap Map, int Number, bool IsCertain, int Ticks)
    {
        /// <summary>Gets or sets the number of ticks until the hits are applied.</summary>
        public int RemainingTicks { get; set; } = Ticks;
    }
}
