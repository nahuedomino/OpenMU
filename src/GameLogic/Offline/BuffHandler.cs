// <copyright file="BuffHandler.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Offline;

using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.Bots;
using MUnique.OpenMU.GameLogic.MuHelper;
using MUnique.OpenMU.GameLogic.PlayerActions.Skills;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.GameLogic.Views.World;

/// <summary>
/// Handles buff application and management for the offline player.
/// </summary>
public sealed class BuffHandler
{
    private const int BuffSlotCount = 3;

    private static readonly TargetedSkillDefaultPlugin DefaultPlugin = new();

    private readonly OfflinePlayer _player;
    private readonly IMuHelperSettings? _config;

    private int _nextSlotIndex;
    private bool _buffTimerTriggered;

    /// <summary>
    /// A member joined the party: every buff is cast again on everyone once, as when the helper starts, even if the
    /// newcomer's buffs are still running and regardless of the "buff duration" options.
    /// </summary>
    private bool _memberJoinedRefresh;

    /// <summary>
    /// The names of the party members seen so far, to notice a newcomer.
    /// </summary>
    private HashSet<string> _partyMembersSeen = [];

    /// <summary>
    /// The buffs (skill and target) which were already cast again in the current periodic refresh.
    /// A refresh round recasts every configured buff on every target once, and ends with the first
    /// tick which has nothing left to cast.
    /// </summary>
    private readonly HashSet<(short Skill, IAttackable Target)> _refreshedThisRound = [];
    private DateTime? _nextPeriodicBuffTime;
    private IList<int>? _cachedAutoBuffIds;
    private int _cachedAutoBuffSkillCount = -1;

    /// <summary>
    /// The time since when a buff is missing and can't be paid.
    /// </summary>
    private DateTime? _buffMissingSince;

    /// <summary>
    /// Initializes a new instance of the <see cref="BuffHandler"/> class.
    /// </summary>
    /// <param name="player">The offline player.</param>
    /// <param name="config">The MU Helper configuration.</param>
    public BuffHandler(OfflinePlayer player, IMuHelperSettings? config)
    {
        this._player = player;
        this._config = config;
    }

    /// <summary>
    /// Gets the configured buff skill IDs from the settings. With <see cref="IMuHelperSettings.AutoSelectBuffs"/>
    /// enabled (server-side bots), the character's learned buff skills are used instead of the explicitly
    /// configured slots, so each class keeps its own buffs up without any per-character configuration.
    /// </summary>
    public IList<int> ConfiguredBuffIds
    {
        get
        {
            if (this._config is null)
            {
                return [];
            }

            if (this._config.AutoSelectBuffs && this._player.SkillList is { } skillList)
            {
                // The learned buffs only change when a new skill is learned, so the list is cached and
                // only rebuilt when the skill count changes - building it fresh with LINQ on every
                // 500ms tick of hundreds of bots was measurable CPU for no benefit.
                var skillCount = skillList.Skills.Count();
                if (this._cachedAutoBuffIds is null || skillCount != this._cachedAutoBuffSkillCount)
                {
                    var learnedBuffs = skillList.Skills
                        .Where(s => s.Skill is { SkillType: SkillType.Buff, MagicEffectDef: not null })
                        .Select(s => (int)s.Skill!.Number)
                        .OrderBy(n => n)
                        .Take(BuffSlotCount)
                        .ToList();

                    // Pad to the fixed slot count - the caller indexes all three slots; 0 means "slot empty".
                    while (learnedBuffs.Count < BuffSlotCount)
                    {
                        learnedBuffs.Add(0);
                    }

                    this._cachedAutoBuffIds = learnedBuffs;
                    this._cachedAutoBuffSkillCount = skillCount;
                }

                return this._cachedAutoBuffIds;
            }

            return [this._config.BuffSkill0Id, this._config.BuffSkill1Id, this._config.BuffSkill2Id];
        }
    }

    /// <summary>
    /// Gets a value indicating whether the character saves its mana and ability for a configured buff which
    /// is missing on itself or on a party member, and should therefore not attack for now.
    /// </summary>
    /// <remarks>
    /// MU Volta: the attack skills are often much cheaper than the buffs. Once a buff ran out, they spent the mana
    /// as fast as it recovered, so it was never cast again. The MU Helper of the client holds its attacks, too.
    /// </remarks>
    public bool IsSavingForBuff { get; private set; }

    /// <summary>
    /// Gets the longest time the attacks wait for the mana and ability of a missing buff, so that a character which
    /// can't save them up doesn't stand idle for good.
    /// </summary>
    internal TimeSpan MaximumBuffWait { get; init; } = TimeSpan.FromSeconds(60);

    /// <summary>
    /// Checks and applies buffs if configured and needed.
    /// </summary>
    /// <returns>True, if the loop can continue to the next step; False, if a buff was cast and the tick should end.</returns>
    public async ValueTask<bool> PerformBuffsAsync()
    {
        this.IsSavingForBuff = false;
        if (this._config is null)
        {
            return true;
        }

        var buffIds = this.ConfiguredBuffIds;
        if (buffIds.Count == 0)
        {
            return true;
        }

        // Like for a human player (see TargetedSkillDefaultPlugin), buffs can't be cast in the safezone,
        // except in mini games like Blood Castle.
        if (this._player.IsAtSafezone() && this._player.CurrentMiniGame is null)
        {
            return true;
        }

        // A stunned or sleeping player can't cast skills (see TargetedSkillDefaultPlugin).
        if (this._player.Attributes is not { } attributes
            || attributes[Stats.IsStunned] > 0
            || attributes[Stats.IsAsleep] > 0)
        {
            return true;
        }

        this.UpdatePeriodicBuffTimer();
        this.NoticeNewPartyMembers();

        if (this.GetMissingAmmunitionBuff(buffIds) is { } ammunitionBuff)
        {
            // It goes before the other buffs, which would spend the mana it needs.
            if (await this.TryApplySelfBuffAsync(ammunitionBuff).ConfigureAwait(false))
            {
                this._buffMissingSince = null;
                return false;
            }

            if (this.IsShortOfResourcesFor(ammunitionBuff) && this.CanStillWait())
            {
                this.IsSavingForBuff = true;
                return true;
            }
        }

        var isShortOfResources = false;
        for (int i = 0; i < BuffSlotCount; i++)
        {
            var slotIndex = (this._nextSlotIndex + i) % BuffSlotCount;
            int buffId = buffIds[slotIndex];
            if (buffId == 0)
            {
                continue;
            }

            var skillEntry = this._player.SkillList?.GetSkill((ushort)buffId);
            if (skillEntry?.Skill?.MagicEffectDef is null
                || !this.CanCast(skillEntry.Skill))
            {
                continue;
            }

            // The wait starts again after each missing buff, so it's also enough for a whole party.
            var endsWait = this._buffMissingSince is not null && this.IsBuffMissing(skillEntry);
            if (await this.TryApplyBuffAsync(skillEntry).ConfigureAwait(false))
            {
                if (endsWait)
                {
                    this._buffMissingSince = null;
                }

                this._nextSlotIndex = (slotIndex + 1) % BuffSlotCount;
                return false;
            }

            isShortOfResources |= this.IsShortOfResourcesFor(skillEntry) && this.IsBuffMissing(skillEntry);
        }

        if (isShortOfResources)
        {
            this.IsSavingForBuff = this.CanStillWait();
        }
        else
        {
            this._buffMissingSince = null;
        }

        this._nextSlotIndex = 0;
        this._buffTimerTriggered = false;
        this._memberJoinedRefresh = false;
        this._refreshedThisRound.Clear();
        return true;
    }

    /// <summary>
    /// Gets the configured buff which makes attacks free of ammunition, if the character currently
    /// spends ammunition and could cast it, but doesn't have its effect.
    /// </summary>
    private SkillEntry? GetMissingAmmunitionBuff(IList<int> buffIds)
    {
        if (this._player.Attributes?[Stats.AmmunitionConsumptionRate] is not > 0)
        {
            return null;
        }

        foreach (var buffId in buffIds)
        {
            if (buffId != 0
                && this._player.SkillList?.GetSkill((ushort)buffId) is { Skill: { MagicEffectDef: { } effect } skill } skillEntry
                && effect.PowerUpDefinitions.Any(p => p.TargetAttribute == Stats.AmmunitionConsumptionRate)
                && !this.IsEffectActive(this._player, skillEntry)
                && this.IsAllowedInMiniGame(skill, this._player)
                && this.CanCast(skill))
            {
                return skillEntry;
            }
        }

        return null;
    }

    /// <summary>
    /// Whether the buff ran out, or was never cast, on the character or a party member which it supports.
    /// A buff which is only due for its periodic refresh isn't missing.
    /// </summary>
    private bool IsBuffMissing(SkillEntry skillEntry)
    {
        if (this._config!.AutoSelectBuffs)
        {
            // Bots didn't choose their buffs, so they don't stop fighting for them.
            return false;
        }

        if (this.IsMissingOn(this._player, skillEntry))
        {
            return true;
        }

        return this._config is { SupportParty: true }
               && skillEntry.Skill!.Target != SkillTarget.ImplicitParty
               && !this.IsSelfOnlySkill(skillEntry)
               && this._player.Party is { } party
               && party.PartyList.OfType<IAttackable>().Any(member =>
                   member != this._player
                   && this.IsMissingOn(member, skillEntry)
                   && member.CheckSkillTargetRestrictions(this._player, skillEntry.Skill!));
    }

    private bool IsMissingOn(IAttackable target, SkillEntry skillEntry)
        => this.IsTargetReachable(target, skillEntry)
           && !this.IsEffectActive(target, skillEntry)
           && this.IsAllowedInMiniGame(skillEntry.Skill!, target);

    /// <summary>
    /// Whether the character has to recover mana or ability to cast the buff. That's not the case when its costs
    /// are above the maximum, because waiting wouldn't help then.
    /// </summary>
    private bool IsShortOfResourcesFor(SkillEntry skillEntry)
    {
        if (this._player.HasEnoughResources(skillEntry))
        {
            return false;
        }

        return skillEntry.Skill!.ConsumeRequirements.All(requirement =>
        {
            var maximum = requirement.Attribute == Stats.CurrentMana ? Stats.MaximumMana
                : requirement.Attribute == Stats.CurrentAbility ? Stats.MaximumAbility
                : requirement.Attribute!;
            return this._player.GetRequiredValue(requirement, skillEntry) <= this._player.Attributes![maximum];
        });
    }

    private bool CanStillWait()
    {
        this._buffMissingSince ??= DateTime.UtcNow;
        return DateTime.UtcNow - this._buffMissingSince < this.MaximumBuffWait;
    }

    /// <summary>
    /// Whether the character currently meets the skill's own requirements, and can therefore cast it
    /// at all. A character keeps its skills across a reset but not the level which unlocked them, so a
    /// veteran back at level 12 still owns Swell Life, which asks for level 120.
    /// <para>
    /// Skipping it here is what keeps the whole helper running. A buff which targets the party goes
    /// through the skill plugin, which refuses an unmet requirement deep inside and silently - and this
    /// handler reports it as applied regardless. The buff step then ends every tick believing it had
    /// just buffed, so the steps behind it, picking up loot and attacking, never ran at all: the
    /// character stood in the world doing nothing, for good.
    /// </para>
    /// </summary>
    /// <param name="skill">The skill to cast.</param>
    private bool CanCast(Skill skill)
        => BotProgression.MeetsRequirements(skill, attribute => this._player.Attributes?[attribute]);

    /// <summary>
    /// Attempts to apply the buff to self and, if applicable, to party members.
    /// </summary>
    /// <returns>True if a buff was applied and the tick should end.</returns>
    private async ValueTask<bool> TryApplyBuffAsync(SkillEntry skillEntry)
    {
        if (await this.TryApplySelfBuffAsync(skillEntry).ConfigureAwait(false))
        {
            return true;
        }

        if (this.IsSelfOnlySkill(skillEntry))
        {
            return false;
        }

        return await this.TryApplyPartyBuffAsync(skillEntry).ConfigureAwait(false);
    }

    /// <summary>
    /// Attempts to apply the buff to the player.
    /// For <see cref="SkillTarget.ImplicitParty"/> skills, delegates to the skill plugin
    /// which handles applying to all visible party members at once.
    /// </summary>
    /// <returns>True if the buff was applied.</returns>
    private async ValueTask<bool> TryApplySelfBuffAsync(SkillEntry skillEntry)
    {
        if (!this.NeedsBuff(this._player, skillEntry))
        {
            return false;
        }

        if (skillEntry.Skill?.Target == SkillTarget.ImplicitParty)
        {
            // The skill plugin refuses an unaffordable or forbidden cast silently. Reporting such a cast
            // as applied would end every tick in the buff step, so the helper would never heal, pick up
            // items or attack again. That's why the costs and the mini game are checked before, and the
            // effect after the cast.
            if (!this.IsAllowedInMiniGame(skillEntry.Skill, this._player)
                || !this._player.HasEnoughResources(skillEntry))
            {
                return false;
            }

            var strategy = this._player.GameContext.PlugInManager
                               .GetStrategy<short, ITargetedSkillPlugin>(skillEntry.Skill.Number)
                           ?? DefaultPlugin;

            await strategy.PerformSkillAsync(this._player, this._player, (ushort)skillEntry.Skill.Number).ConfigureAwait(false);
            if (!this.IsEffectActive(this._player, skillEntry))
            {
                return false;
            }

            // The skill buffs the whole party at once.
            this.MarkRefreshed(skillEntry, this._player);
            foreach (var member in this._player.Party?.PartyList.OfType<IAttackable>() ?? [])
            {
                this.MarkRefreshed(skillEntry, member);
            }

            return true;
        }

        // The effect is applied directly instead of through the skill plugin, so the restrictions
        // of the mini game and the costs (mana, ability) have to be checked here, just like the skill plugin would do.
        if (!this.IsAllowedInMiniGame(skillEntry.Skill!, this._player)
            || !await this._player.TryConsumeForSkillAsync(skillEntry).ConfigureAwait(false))
        {
            return false;
        }

        await this._player.ForEachWorldObserverAsync<IShowSkillAnimationPlugIn>(
            p => p.ShowSkillAnimationAsync(this._player, this._player, skillEntry.Skill!, true),
            includeThis: true).ConfigureAwait(false);
        await this._player.ApplyMagicEffectAsync(this._player, skillEntry).ConfigureAwait(false);
        this.MarkRefreshed(skillEntry, this._player);
        return true;
    }

    /// <summary>
    /// Attempts to apply the buff to the first party member that needs it.
    /// </summary>
    /// <returns>True if the buff was applied to a party member.</returns>
    private async ValueTask<bool> TryApplyPartyBuffAsync(SkillEntry skillEntry)
    {
        if (this._config is not { SupportParty: true } || this._player.Party is not { } party)
        {
            return false;
        }

        foreach (var member in party.PartyList.OfType<IAttackable>())
        {
            if (member == this._player)
            {
                continue;
            }

            if (!this.NeedsPartyBuff(member, skillEntry)
                || !member.CheckSkillTargetRestrictions(this._player, skillEntry.Skill!)
                || !this.IsAllowedInMiniGame(skillEntry.Skill!, member))
            {
                continue;
            }

            if (!await this._player.TryConsumeForSkillAsync(skillEntry).ConfigureAwait(false))
            {
                return false;
            }

            await (member as IObservable ?? this._player).ForEachWorldObserverAsync<IShowSkillAnimationPlugIn>(
                p => p.ShowSkillAnimationAsync(this._player, member, skillEntry.Skill!, true),
                includeThis: true).ConfigureAwait(false);
            await member.ApplyMagicEffectAsync(this._player, skillEntry).ConfigureAwait(false);
            this.MarkRefreshed(skillEntry, member);
            return true;
        }

        return false;
    }

    /// <summary>
    /// Determines whether the buff should be applied to the player.
    /// Returns true if the effect is not yet active, or if it is active
    /// and the periodic re-buff timer has triggered with <see cref="IMuHelperSettings.BuffOnDuration"/> enabled.
    /// </summary>
    private bool NeedsBuff(IAttackable target, SkillEntry skillEntry)
    {
        if (!this.IsTargetReachable(target, skillEntry))
        {
            return false;
        }

        if (!this.IsEffectActive(target, skillEntry))
        {
            return true;
        }

        return (this._config!.BuffOnDuration || this._memberJoinedRefresh) && this.IsDueForRefresh(target, skillEntry);
    }

    /// <summary>
    /// Determines whether the buff should be applied to a party member.
    /// Returns true if the effect is not yet active, or if it is active
    /// and the periodic re-buff timer has triggered with <see cref="IMuHelperSettings.BuffDurationForParty"/> enabled.
    /// </summary>
    private bool NeedsPartyBuff(IAttackable target, SkillEntry skillEntry)
    {
        if (!this.IsTargetReachable(target, skillEntry))
        {
            return false;
        }

        if (!this.IsEffectActive(target, skillEntry))
        {
            return true;
        }

        return (this._config!.BuffDurationForParty || this._memberJoinedRefresh) && this.IsDueForRefresh(target, skillEntry);
    }

    /// <summary>
    /// Determines whether the current mini game allows to cast the skill on the target,
    /// e.g. Chaos Castle doesn't allow to buff other players.
    /// </summary>
    private bool IsAllowedInMiniGame(Skill skill, IAttackable target)
    {
        return this._player.CurrentMiniGame is not { } miniGame
               || miniGame.IsSkillAllowed(skill, this._player, target);
    }

    private bool IsSelfOnlySkill(SkillEntry skillEntry)
    {
        if (skillEntry.Skill is not { } skill)
        {
            return true;
        }

        return skill.Target == SkillTarget.ImplicitPlayer
               || skill.TargetRestriction == SkillTargetRestriction.Self;
    }

    private bool IsTargetReachable(IAttackable target, SkillEntry skillEntry)
    {
        // The range only compares the coordinates, so a party member on another map could be in range, too.
        // Like a player buffing by hand, the skill's own reach counts, not the hunting range of the helper:
        // with a hunting range of 1, an offline elf buffed only the members standing right next to her.
        return target.IsActive()
               && target.CurrentMap == this._player.CurrentMap
               && (ReferenceEquals(target, this._player)
                   || this._player.IsInRange(target, (skillEntry.Skill?.Range ?? 0) + HealingHandler.SupportSkillRangeTolerance));
    }

    private bool IsEffectActive(IAttackable target, SkillEntry skillEntry)
    {
        var effectDef = skillEntry.Skill?.MagicEffectDef;
        if (effectDef is null)
        {
            return false;
        }

        return target.MagicEffectList.HasEffect(effectDef);
    }

    private bool IsDueForRefresh(IAttackable target, SkillEntry skillEntry)
        => (this._buffTimerTriggered || this._memberJoinedRefresh) && !this._refreshedThisRound.Contains((skillEntry.Skill!.Number, target));

    private void MarkRefreshed(SkillEntry skillEntry, IAttackable target)
    {
        if (this._buffTimerTriggered || this._memberJoinedRefresh)
        {
            this._refreshedThisRound.Add((skillEntry.Skill!.Number, target));
        }
    }

    private void NoticeNewPartyMembers()
    {
        if (this._config is not { SupportParty: true } || this._player.Party is not { } party)
        {
            this._partyMembersSeen.Clear();
            return;
        }

        var members = party.PartyList.Where(m => !ReferenceEquals(m, this._player)).Select(m => m.Name).ToHashSet();
        if (!members.IsSubsetOf(this._partyMembersSeen))
        {
            this._memberJoinedRefresh = true;
            this._refreshedThisRound.Clear();
        }

        this._partyMembersSeen = members;
    }

    private void UpdatePeriodicBuffTimer()
    {
        if (this._config is null || this._config.BuffCastIntervalSeconds <= 0)
        {
            return;
        }

        this._nextPeriodicBuffTime ??= DateTime.UtcNow.AddSeconds(this._config.BuffCastIntervalSeconds);

        if (DateTime.UtcNow >= this._nextPeriodicBuffTime)
        {
            this._buffTimerTriggered = true;
            this._nextPeriodicBuffTime = DateTime.UtcNow.AddSeconds(this._config.BuffCastIntervalSeconds);
        }
    }
}