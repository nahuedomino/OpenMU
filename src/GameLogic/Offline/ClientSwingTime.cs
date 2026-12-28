// <copyright file="ClientSwingTime.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Offline;

using MUnique.OpenMU.GameLogic.Attributes;

/// <summary>
/// MU Volta: calculates how long the MU Helper of a connected game client waits between two attacks,
/// so that an offline session doesn't attack faster than the same character does while connected.
/// </summary>
/// <remarks>
/// The helper of the client looks for its next action every <see cref="TickMilliseconds"/> and doesn't attack
/// before the animation of the previous attack ended. The animation of a skill has a number of keys (player.bmd)
/// which are played with a speed that grows with the attack or magic speed (<c>SetAttackSpeed</c> of the client).
/// The client's reduced factors for speeds above 454 are not reproduced; the interval is at or near one tick there.
/// </remarks>
internal static class ClientSwingTime
{
    /// <summary>The interval in which the MU Helper of the client looks for its next action.</summary>
    public const int TickMilliseconds = 250;

    /// <summary>The reference frame of the client's animations, 25 frames per second.</summary>
    private const double ReferenceFrameMilliseconds = 40;

    private const byte PetItemGroup = 13;

    private static readonly Swing WeaponSwing = new(7, 0.25, 0.004, SpeedSource.Attack);
    private static readonly Swing BowSwing = new(7, 0.30, 0.004, SpeedSource.Attack);
    private static readonly Swing FistSwing = new(7, 0.60, 0.004, SpeedSource.Attack);
    private static readonly Swing FenrirMagicSwing = new(7, 0.37, 0.002, SpeedSource.Magic);
    private static readonly Swing DarkLordStrike = new(7, 0.25, 0.004, SpeedSource.Attack);

    private enum SpeedSource
    {
        None,

        Attack,

        Magic,
    }

    private enum Mount
    {
        None,

        Uniria,

        Dinorant,

        DarkHorse,

        Fenrir,
    }

    /// <summary>
    /// Gets the number of ticks (of <see cref="TickMilliseconds"/>) between the start of the attack and the start of the next one.
    /// </summary>
    /// <param name="player">The attacking player.</param>
    /// <param name="skill">The used skill, or <c>null</c> for a regular attack.</param>
    /// <returns>The number of ticks, at least one.</returns>
    public static int GetTicks(Player player, Skill? skill)
        => Math.Max(1, (int)Math.Ceiling(GetMilliseconds(player, skill) / TickMilliseconds));

    /// <summary>
    /// Gets the duration of the attack animation.
    /// </summary>
    /// <param name="player">The attacking player.</param>
    /// <param name="skill">The used skill, or <c>null</c> for a regular attack.</param>
    /// <returns>The duration in milliseconds.</returns>
    public static double GetMilliseconds(Player player, Skill? skill)
    {
        var swing = GetSwing(player, skill);
        var speed = swing.Source switch
        {
            SpeedSource.Attack => player.Attributes?[Stats.AttackSpeed] ?? 0,
            SpeedSource.Magic => player.Attributes?[Stats.MagicSpeed] ?? 0,
            _ => 0,
        };

        return ReferenceFrameMilliseconds * swing.Keys / (swing.BaseSpeed + (Math.Max(0, speed) * swing.SpeedFactor));
    }

    private static Swing GetSwing(Player player, Skill? skill)
    {
        if (skill is null)
        {
            return GetRegularSwing(player);
        }

        var mount = GetMount(player);
        var isMounted = mount is not Mount.None;
        switch (skill.GetBaseSkill().Number)
        {
            // Falling Slash, Lunge, Uppercut, Cyclone, Slash
            case >= 19 and <= 23 when mount is Mount.Fenrir:
                return FenrirMagicSwing;
            case 19:
                return new(8, 0.30, 0.004, SpeedSource.Attack);
            case 20 or 22:
                return new(7, 0.30, 0.004, SpeedSource.Attack);
            case 21:
                return new(7, 0.27, 0.004, SpeedSource.Attack);
            case 23:
                return new(7, 0.24, 0.004, SpeedSource.Attack);

            // Twisting Slash, Fire Slash
            case 41 or 55:
                return new(13, 0.24, 0.004, SpeedSource.Attack);

            // Rageful Blow and Strike of Destruction don't depend on the attack speed
            case 42:
                return new(11, 0.38, 0, SpeedSource.None);
            case 232:
                return new(11, 0.30, 0, SpeedSource.None);

            // Death Stab
            case 43:
                return WeaponSwing;

            // Crescent Moon Slash, Fire Breath
            case 44 or 49:
                return new(7, 0.30, 0.004, SpeedSource.Attack);

            // Impale
            case 47:
                return mount is Mount.Fenrir ? WeaponSwing : new(9, 0.30, 0.004, SpeedSource.Attack);

            // Power Slash
            case 56:
                return mount is Mount.Fenrir ? FenrirMagicSwing : WeaponSwing;

            // Spiral Slash
            case 57:
                return new(11, 0.40, 0.004, SpeedSource.Attack);

            // Mana Rays
            case 73:
                return new(7, 0.20, 0.004, SpeedSource.Attack);

            // Flame Strike, Gigantic Storm
            case 236:
                return new(14, 0.69, 0.002, SpeedSource.Magic);
            case 237:
                return new(13, 0.55, 0.004, SpeedSource.Magic);

            // Hellfire, Aqua Beam, Inferno
            case 10:
                return new(18, 0.50, 0.002, SpeedSource.Magic);
            case 12:
                return new(13, 0.40, 0.002, SpeedSource.Magic);
            case 14:
                return new(13, 0.60, 0.002, SpeedSource.Magic);

            // Triple Shot, Starfall, Ice Arrow, Penetration, Multi-Shot
            case 24 or 46 or 51 or 52 or 235:
                return BowSwing;

            // Force, Fire Burst, Force Wave, Fire Blast, Fire Scream, Chaotic Diseier
            case 60 or 61 or 66 or 74 or 78 or 238:
                return mount switch
                {
                    Mount.None => DarkLordStrike,
                    Mount.Fenrir => new(7, 0.20, 0.004, SpeedSource.Attack),
                    _ => new(6, 0.20, 0.004, SpeedSource.Attack),
                };

            // Earthshake
            case 62:
                return new(11, 0.30, 0, SpeedSource.None);

            // Electric Spike: a Dark Lord plays two of the keys at half speed.
            case 65:
                return mount switch
                {
                    Mount.DarkHorse => new(9, 0.40, 0.002, SpeedSource.Magic),
                    Mount.Fenrir => new(10, 0.40, 0.002, SpeedSource.Magic),
                    _ => new(15, 0.40, 0.002, SpeedSource.Magic),
                };

            // Drain Life, Chain Lightning
            case 214:
                return new(isMounted ? 7 : 6, 0.25, 0.002, SpeedSource.Magic);
            case 215:
                return isMounted ? new(4, 0.15, 0.002, SpeedSource.Magic) : new(5, 0.25, 0.002, SpeedSource.Magic);

            // Explosion, Requiem, Pollution
            case >= 223 and <= 225:
                return new(11, 0.25, 0, SpeedSource.None);

            // Lightning Shock
            case 230:
                return new(11, 0.35, 0.002, SpeedSource.Magic);

            // Killing Blow, Beast Uppercut, Chain Drive, Dark Side, Dragon Roar, Dragon Slasher, Phoenix Shot
            case 260:
                return new(12, 0.40, 0.002, SpeedSource.Attack);
            case 261 or 265 or 270:
                return new(10, 0.40, 0.002, SpeedSource.Attack);
            case 262:
                return new(15, 0.40, 0.002, SpeedSource.Attack);
            case 263:
                return new(13, 0.30, 0.002, SpeedSource.Attack);
            case 264:
                return new(10, 0.30, 0.002, SpeedSource.Attack);
            default:
                return skill.DamageType is DamageType.Wizardry or DamageType.Curse || skill.SkillType is SkillType.Regeneration
                    ? GetMagicSwing(player, mount)
                    : GetRegularSwing(player);
        }
    }

    private static Swing GetMagicSwing(Player player, Mount mount)
    {
        return mount switch
        {
            Mount.Uniria or Mount.Dinorant => new(7, 0.30, 0.002, SpeedSource.Magic),
            Mount.Fenrir => FenrirMagicSwing,
            _ when IsFemale(player) => new(6, 0.25, 0.004, SpeedSource.Magic),
            _ => new(6, 0.29, 0.002, SpeedSource.Magic),
        };
    }

    private static Swing GetRegularSwing(Player player)
    {
        if (player.Attributes is { } attributes
            && (attributes[Stats.IsBowEquipped] > 0 || attributes[Stats.IsCrossBowEquipped] > 0))
        {
            return BowSwing;
        }

        var hasWeapon = player.Inventory?.GetItem(InventoryConstants.LeftHandSlot) is not null
                        || player.Inventory?.GetItem(InventoryConstants.RightHandSlot) is not null;
        return hasWeapon || GetMount(player) is not Mount.None ? WeaponSwing : FistSwing;
    }

    /// <summary>
    /// Elves and Summoners cast with another animation than the male classes.
    /// </summary>
    private static bool IsFemale(Player player)
        => player.SelectedCharacter?.CharacterClass?.Number is (>= 8 and <= 11) or (>= 20 and <= 23);

    private static Mount GetMount(Player player)
    {
        if (player.Inventory?.GetItem(InventoryConstants.PetSlot) is not { Durability: > 0, Definition: { Group: PetItemGroup } definition })
        {
            return Mount.None;
        }

        return definition.Number switch
        {
            2 => Mount.Uniria,
            3 => Mount.Dinorant,
            4 => Mount.DarkHorse,
            37 => Mount.Fenrir,
            _ => Mount.None,
        };
    }

    /// <summary>
    /// An attack animation of the client.
    /// </summary>
    /// <param name="Keys">The number of animation keys.</param>
    /// <param name="BaseSpeed">The number of keys which are played per reference frame without any attack or magic speed.</param>
    /// <param name="SpeedFactor">The additional keys per reference frame for each point of speed.</param>
    /// <param name="Source">The speed which counts.</param>
    private readonly record struct Swing(int Keys, double BaseSpeed, double SpeedFactor, SpeedSource Source);
}
