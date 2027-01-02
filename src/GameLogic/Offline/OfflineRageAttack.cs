// <copyright file="OfflineRageAttack.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Offline;

using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic.PlayerActions.Skills;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.GameLogic.Views.World;

/// <summary>
/// MU Volta: the rage attacks of an offline session (Beast Uppercut, Chain Drive, Dark Side, Dragon Slasher),
/// with the same messages and hits as the ones of a connected player.
/// The client of a connected fighter starts the swing with a rage attack request and then sends the hits while the
/// animation plays: two skill requests for Beast Uppercut and Chain Drive, one for Dragon Slasher, and one range
/// request for Dark Side. The observers only show the swing because of the first message.
/// </summary>
internal sealed class OfflineRageAttack
{
    private const short BeastUppercutSkillId = 261;
    private const short DragonSlasherSkillId = 265;

    private static readonly TargetedSkillDefaultPlugin DefaultPlugin = new();

    private readonly OfflinePlayer _player;
    private readonly RageSkillAttackAction _rangeAttackAction = new();
    private readonly List<PendingHits> _pendingHits = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="OfflineRageAttack"/> class.
    /// </summary>
    /// <param name="player">The offline player.</param>
    public OfflineRageAttack(OfflinePlayer player)
    {
        this._player = player;
    }

    /// <summary>
    /// Gets a value indicating whether delayed hits have to be applied now.
    /// </summary>
    public bool IsAnyDue => this._pendingHits.Exists(hits => hits.RemainingTicks <= 0);

    /// <summary>
    /// Determines whether the client uses the skill with a rage attack request.
    /// </summary>
    /// <param name="skill">The skill.</param>
    /// <returns><c>true</c>, if it's a rage attack; otherwise, <c>false</c>.</returns>
    public static bool IsRageAttack(Skill skill)
        => skill.GetBaseSkill().Number is BeastUppercutSkillId
            or RageSkillAttackAction.ChainDriveNumber
            or RageSkillAttackAction.DarkSideNumber
            or DragonSlasherSkillId;

    /// <summary>
    /// Lets one tick of <see cref="ClientSwingTime.TickMilliseconds"/> pass.
    /// </summary>
    public void AdvanceTick() => this._pendingHits.ForEach(hits => hits.RemainingTicks--);

    /// <summary>
    /// Attacks the target: shows the swing, applies the first hits and schedules the second ones.
    /// </summary>
    /// <param name="target">The target.</param>
    /// <param name="skillEntry">The skill entry.</param>
    public async ValueTask PerformAsync(IAttackable target, SkillEntry skillEntry)
    {
        if (skillEntry.Skill is not { } skill || this._player.CurrentMap is not { } map)
        {
            return;
        }

        var skillId = (ushort)skill.Number;
        await this._player.ForEachWorldObserverAsync<IShowRageAttackPlugIn>(
            p => p.ShowAttackAsync(this._player, target, skillId),
            includeThis: true).ConfigureAwait(false);

        var baseSkillId = skill.GetBaseSkill().Number;
        if (baseSkillId == RageSkillAttackAction.DarkSideNumber)
        {
            await this._rangeAttackAction.AttackAsync(this._player, target.Id, skillId).ConfigureAwait(false);
            return;
        }

        await RageSkillAttackAction.TryDashToTargetAsync(this._player, target, skillEntry).ConfigureAwait(false);
        await this.HitAsync(target, skillId).ConfigureAwait(false);

        if (GetSecondHitsShare(baseSkillId) is { } share)
        {
            var delay = ClientSwingTime.GetMilliseconds(this._player, skill) * share;
            this._pendingHits.Add(new(target, skillId, map, Math.Max(1, (int)(delay / ClientSwingTime.TickMilliseconds))));
        }
    }

    /// <summary>
    /// Applies the delayed hits which are due.
    /// </summary>
    public async ValueTask ApplyDueHitsAsync()
    {
        var dueHits = this._pendingHits.Where(hits => hits.RemainingTicks <= 0).ToList();
        this._pendingHits.RemoveAll(hits => hits.RemainingTicks <= 0);
        foreach (var hits in dueHits)
        {
            if (this._player.IsAlive && ReferenceEquals(this._player.CurrentMap, hits.Map))
            {
                await this.HitAsync(hits.Target, hits.SkillId).ConfigureAwait(false);
            }
        }
    }

    /// <summary>
    /// Gets the time between the two skill requests of the client as share of the whole animation: it sends them at
    /// the keys 3 and 7 of 10 (Beast Uppercut) and 3 and 12 of 15 (Chain Drive), see its <c>InitConsecutiveState</c>.
    /// </summary>
    private static double? GetSecondHitsShare(short baseSkillId)
        => baseSkillId switch
        {
            BeastUppercutSkillId => 4.0 / 10,
            RageSkillAttackAction.ChainDriveNumber => 9.0 / 15,
            _ => null,
        };

    /// <summary>
    /// Hits like one skill request of the client, which costs the mana and AG of the skill and checks the target again.
    /// </summary>
    private async ValueTask HitAsync(IAttackable target, ushort skillId)
    {
        var strategy = this._player.GameContext.PlugInManager.GetStrategy<short, ITargetedSkillPlugin>((short)skillId)
            ?? DefaultPlugin;
        await strategy.PerformSkillAsync(this._player, target, skillId).ConfigureAwait(false);
    }

    private sealed record PendingHits(IAttackable Target, ushort SkillId, GameMap Map, int Ticks)
    {
        /// <summary>Gets or sets the number of ticks until the hits are applied.</summary>
        public int RemainingTicks { get; set; } = Ticks;
    }
}
