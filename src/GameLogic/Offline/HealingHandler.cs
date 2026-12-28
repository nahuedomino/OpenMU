// <copyright file="HealingHandler.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Offline;

using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.MuHelper;
using MUnique.OpenMU.GameLogic.PlayerActions.ItemConsumeActions;
using MUnique.OpenMU.GameLogic.Views.World;
using MUnique.OpenMU.Interfaces;

/// <summary>
/// Handles health recovery for the offline player and their party.
/// </summary>
public sealed class HealingHandler
{
    /// <summary>
    /// The health potions the offline player drinks, best first. Also the shopping list a bot restocks
    /// from (see <c>BotShoppingHandler</c>): buying what it does not drink, or not buying what it does,
    /// is how a bot ends up starving next to a full merchant.
    /// </summary>
    internal static readonly ItemIdentifier[] HealthPotionPriority =
    [
        ItemConstants.LargeHealingPotion,
        ItemConstants.MediumHealingPotion,
        ItemConstants.SmallHealingPotion,
        ItemConstants.Apple,
    ];

    /// <summary>
    /// The mana potions the offline player drinks, best first. <see cref="HealthPotionPriority"/>.
    /// </summary>
    internal static readonly ItemIdentifier[] ManaPotionPriority =
    [
        ItemConstants.LargeManaPotion,
        ItemConstants.MediumManaPotion,
        ItemConstants.SmallManaPotion,
    ];

    /// <summary>
    /// The tiles a party member may stand beyond the support skill's range, like for the party buffs
    /// (see <see cref="BuffHandler"/>).
    /// </summary>
    internal const int SupportSkillRangeTolerance = 2;

    /// <summary>Drink a mana potion once mana falls below this share, so casters can keep casting.</summary>
    private const int ManaThresholdPercent = 30;

    private static readonly ItemConsumeAction ConsumeAction = new();

    private readonly OfflinePlayer _player;
    private readonly IMuHelperSettings? _config;
    private readonly CombatHandler? _combatHandler;

    /// <summary>The party member who is checked first for the next heal, so that everyone gets a turn.</summary>
    private int _nextPartyMemberIndex;

    /// <summary>
    /// Initializes a new instance of the <see cref="HealingHandler"/> class.
    /// </summary>
    /// <param name="player">The offline player.</param>
    /// <param name="config">The MU helper settings.</param>
    /// <param name="combatHandler">The combat handler, whose attacks take turns with the heals.</param>
    public HealingHandler(OfflinePlayer player, IMuHelperSettings? config, CombatHandler? combatHandler = null)
    {
        this._player = player;
        this._config = config;
        this._combatHandler = combatHandler;
    }

    /// <summary>
    /// Performs health recovery actions for the player and their party.
    /// </summary>
    /// <returns>
    /// <c>false</c>, if a heal is needed but has to wait until the last attack or cast is over. The other
    /// actions wait for it then, as in the MU Helper of the client.
    /// </returns>
    public async ValueTask<bool> PerformHealthRecoveryAsync()
    {
        if (this._config is null || this._player.Attributes is null)
        {
            return true;
        }

        if (this._player.Account?.IsBot == true)
        {
            await this.PerformBotHealingAsync().ConfigureAwait(false);
            return true;
        }

        // Potions never wait for anything.
        await this.UsePotionsAsync().ConfigureAwait(false);
        return await this.PerformHealCastAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// MU Volta: casts one heal like a connected player would: it costs mana, takes the time of a cast,
    /// and heals one character.
    /// </summary>
    private async ValueTask<bool> PerformHealCastAsync()
    {
        if (this._player.IsStunnedOrAsleep()
            || this.FindHealthHealSkill() is not { } healSkill
            || this.FindHealTarget(healSkill) is not { } target
            || !this._player.HasEnoughResources(healSkill))
        {
            return true;
        }

        if (this._combatHandler?.IsSwingInProgress == true)
        {
            return false;
        }

        if (await this._player.TryConsumeForSkillAsync(healSkill).ConfigureAwait(false))
        {
            this._combatHandler?.StartSwing(healSkill.Skill);
            await this.HealAsync(target, healSkill).ConfigureAwait(false);
        }

        return true;
    }

    private Player? FindHealTarget(SkillEntry healSkill)
    {
        if (this._config!.AutoHeal && this.IsHealthBelowThreshold(this._player, this._config.HealThresholdPercent))
        {
            return this._player;
        }

        if (!this._config.AutoHealParty || this._player.Party is not { } party)
        {
            return null;
        }

        var members = party.PartyList.OfType<Player>().ToList();
        for (var i = 0; i < members.Count; i++)
        {
            var index = (this._nextPartyMemberIndex + i) % members.Count;
            if (this.NeedsPartyHeal(members[index], healSkill))
            {
                this._nextPartyMemberIndex = this._combatHandler?.IsSwingInProgress == true ? index : index + 1;
                return members[index];
            }
        }

        return null;
    }

    private async ValueTask PerformBotHealingAsync()
    {
        var healSkill = this.FindHealthHealSkill();
        if (healSkill is not null
            && this._config!.AutoHeal
            && this.IsHealthBelowThreshold(this._player, this._config.HealThresholdPercent))
        {
            await this.HealAsync(this._player, healSkill).ConfigureAwait(false);
        }
        else
        {
            await this.UsePotionsAsync().ConfigureAwait(false);
        }

        if (healSkill is null || !this._config!.AutoHealParty || this._player.Party is not { } party)
        {
            return;
        }

        foreach (var member in party.PartyList.OfType<Player>())
        {
            if (this.NeedsPartyHeal(member, healSkill))
            {
                await this.HealAsync(member, healSkill).ConfigureAwait(false);
            }
        }
    }

    private async ValueTask HealAsync(Player target, SkillEntry healSkill)
    {
        await this._player.ForEachWorldObserverAsync<IShowSkillAnimationPlugIn>(
            p => p.ShowSkillAnimationAsync(this._player, target, healSkill.Skill!, true),
            includeThis: true).ConfigureAwait(false);
        await target.ApplyRegenerationAsync(this._player, healSkill).ConfigureAwait(false);
    }

    private async ValueTask UsePotionsAsync()
    {
        if (this._config!.UseHealPotion && this.IsHealthBelowThreshold(this._player, this._config.PotionThresholdPercent))
        {
            await this.UseHealthPotionAsync().ConfigureAwait(false);
            return;
        }

        if (this._config.UseManaPotion && this.IsManaBelowThreshold())
        {
            await this.UsePotionAsync(ManaPotionPriority).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Determines whether the party member needs a heal and is in reach.
    /// Like a player healing by hand, the skill's own reach counts, not the hunting range of the helper:
    /// a support character with a small hunting range would otherwise never heal anyone.
    /// </summary>
    private bool NeedsPartyHeal(Player member, SkillEntry healSkill)
        => member != this._player
           && member.IsActive()
           && member.CurrentMap == this._player.CurrentMap
           && this._player.IsInRange(member, healSkill.Skill!.Range + SupportSkillRangeTolerance)
           && this.IsHealthBelowThreshold(member, this._config!.HealPartyThresholdPercent);

    private bool IsManaBelowThreshold()
    {
        if (this._player.Attributes is not { } attributes)
        {
            return false;
        }

        double mana = attributes[Stats.CurrentMana];
        double maxMana = attributes[Stats.MaximumMana];
        return maxMana > 0 && (mana * 100.0 / maxMana) <= ManaThresholdPercent;
    }

    private async ValueTask PerformPartyHealingAsync()
    {
        if (!this._config!.AutoHealParty || this._player.Party is not { } party)
        {
            return;
        }

        var healSkill = this.FindHealthHealSkill();
        if (healSkill is null)
        {
            return;
        }

        // Like a player healing by hand, the skill's own reach counts, not the hunting range of the helper:
        // a support character with a small hunting range would otherwise never heal anyone.
        var healRange = healSkill.Skill!.Range + SupportSkillRangeTolerance;

        foreach (var member in party.PartyList.OfType<Player>())
        {
            if (member == this._player)
            {
                continue;
            }

            if (!member.IsActive()
                || member.CurrentMap != this._player.CurrentMap
                || !this._player.IsInRange(member, healRange))
            {
                continue;
            }

            if (this.IsHealthBelowThreshold(member, this._config.HealPartyThresholdPercent))
            {
                await this._player.ForEachWorldObserverAsync<IShowSkillAnimationPlugIn>(
                    p => p.ShowSkillAnimationAsync(this._player, member, healSkill.Skill!, true),
                    includeThis: true).ConfigureAwait(false);

                await member.ApplyRegenerationAsync(this._player, healSkill).ConfigureAwait(false);
            }
        }
    }

    private bool IsHealthBelowThreshold(IAttackable target, int thresholdPercent)
    {
        if (target.Attributes is not { } attributes)
        {
            return false;
        }

        double hp = attributes[Stats.CurrentHealth];
        double maxHp = attributes[Stats.MaximumHealth];
        return maxHp > 0 && (hp * 100.0 / maxHp) <= thresholdPercent;
    }

    private ValueTask UseHealthPotionAsync() => this.UsePotionAsync(HealthPotionPriority);

    private async ValueTask UsePotionAsync(ItemIdentifier[] priority)
    {
        if (this._player.Inventory is null)
        {
            return;
        }

        foreach (var identifier in priority)
        {
            var potion = this._player.Inventory.Items
                .FirstOrDefault(i => i.Definition?.Group == identifier.Group
                                     && i.Definition.Number == identifier.Number);
            if (potion is not null)
            {
                await ConsumeAction.HandleConsumeRequestAsync(
                    this._player, potion.ItemSlot, potion.ItemSlot, FruitUsage.Undefined).ConfigureAwait(false);
                return;
            }
        }
    }

    /// <summary>
    /// Finds the skill which restores health, e.g. the elf's Heal. Recovery is a regeneration skill as well,
    /// but restores the shield (SD) only: picking it because it comes first in the skill list made an elf
    /// cast it on herself on every tick while her health stayed low, so she never drank a potion either.
    /// </summary>
    private SkillEntry? FindHealthHealSkill()
    {
        return this._player.SkillList?.Skills.FirstOrDefault(s =>
            s.Skill is { SkillType: SkillType.Regeneration, MagicEffectDef: { } effect }
            && effect.PowerUpDefinitions.Any(p => p.TargetAttribute == Stats.CurrentHealth));
    }
}