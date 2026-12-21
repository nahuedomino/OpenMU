// <copyright file="EventSchedule.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameServer.MessageHandler.MuVolta;

using System.Buffers.Binary;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Reflection;
using System.Text;
using MUnique.OpenMU.GameLogic.PlugIns.PeriodicTasks;

/// <summary>
/// An event in the schedule which the client shows on the H key: its name, how long it runs and when it starts.
/// </summary>
/// <param name="Name">The name.</param>
/// <param name="Duration">How long one run lasts.</param>
/// <param name="StartsUtc">The starts within the schedule's window, in UTC; the first may be in the past while it runs.</param>
/// <param name="Bosses">The bosses of the run going on (MU Volta invasions); null without one.</param>
public sealed record ScheduledEvent(string Name, TimeSpan Duration, IReadOnlyList<DateTime> StartsUtc, BossStatus? Bosses = null);

/// <summary>
/// The bosses of an invasion's run going on: the client shows "3 of 5 left" while some live and "killed by
/// &lt;player&gt;" once all are dead.
/// </summary>
/// <param name="Alive">The bosses alive.</param>
/// <param name="Total">The bosses spawned.</param>
/// <param name="LastKiller">The player who killed the last dead boss; null while none died.</param>
public sealed record BossStatus(int Alive, int Total, string? LastKiller);

/// <summary>
/// The schedule of the periodic events (Blood Castle, Devil Square, Happy Hour, invasions...) for the client's
/// event window, and the packet which carries it.
/// </summary>
/// <remarks>
/// Request (client): C1 04 FA 02. Response: C2, length (2 bytes, big endian), FA 02, event count; per event: name
/// length (1 byte) and UTF-8 name, duration in minutes (2 bytes, little endian), start count (1 byte) and per start
/// the seconds from now (4 bytes, little endian, signed; negative while the event runs). Then, per event in the same
/// order, its boss status (clients before 2026-12-21 stop reading after the events): 0 = none, or 1 followed by the
/// bosses alive (1 byte), the bosses spawned (1 byte) and the last killer's name length (1 byte, 0 = none) and UTF-8
/// name.
/// </remarks>
public static class EventSchedule
{
    /// <summary>The packet code of the request and the response.</summary>
    public const byte Code = 0xFA;

    /// <summary>The sub code of the request and the response.</summary>
    public const byte SubCode = 0x02;

    /// <summary>How far ahead the starts are listed.</summary>
    public static readonly TimeSpan Window = TimeSpan.FromHours(24);

    private const int MaximumEvents = 32;
    private const int MaximumStartsPerEvent = 48;
    private const int MaximumNameBytes = 48;
    private const int MaximumKillerNameBytes = 32;

    private static readonly Dictionary<string, string> Names = new()
    {
        ["BloodCastleStartPlugIn"] = "Blood Castle",
        ["ChaosCastleStartPlugIn"] = "Chaos Castle",
        ["DevilSquareStartPlugIn"] = "Devil Square",
        ["IllusionTempleStartPlugIn"] = "Illusion Temple",
        ["KanturuStartPlugIn"] = "Kanturu",
        ["HappyHourPlugIn"] = "Happy Hour",
        ["WanderingMerchantsPlugIn"] = "Wandering Merchants",
    };

    /// <summary>
    /// Gets the starts of a timetable within the window, including the run which is going on now.
    /// </summary>
    /// <param name="configuration">The event's configuration.</param>
    /// <param name="utcNow">The current time, in UTC.</param>
    /// <param name="serverTimeZone">The time zone of the timetable.</param>
    /// <returns>The starts, in UTC, in order.</returns>
    public static IReadOnlyList<DateTime> GetStarts(PeriodicTaskConfiguration configuration, DateTime utcNow, TimeZoneInfo serverTimeZone)
    {
        var starts = new List<DateTime>();
        var end = utcNow + Window;

        // From one run back, so that a run which is going on now is listed, too.
        var from = utcNow - configuration.TaskDuration - TimeSpan.FromTicks(1);
        while (starts.Count < MaximumStartsPerEvent
               && configuration.GetNextStartUtc(from, serverTimeZone) is { } start
               && start <= end)
        {
            if (start + configuration.TaskDuration > utcNow)
            {
                starts.Add(start);
            }

            from = start;
        }

        return starts;
    }

    /// <summary>
    /// Gets the schedule of the events which run on a game server.
    /// </summary>
    /// <param name="events">The active events: plugin type and configuration.</param>
    /// <param name="serverId">The id of the game server.</param>
    /// <param name="utcNow">The current time, in UTC.</param>
    /// <param name="serverTimeZone">The time zone of the timetables.</param>
    /// <returns>The events with starts in the window, the next one first.</returns>
    public static IReadOnlyList<ScheduledEvent> Build(IEnumerable<(Type PlugInType, PeriodicTaskConfiguration Configuration)> events, byte serverId, DateTime utcNow, TimeZoneInfo serverTimeZone)
        => Build(events.Select(e => (e.PlugInType, e.Configuration, (BossStatus?)null)), serverId, utcNow, serverTimeZone);

    /// <summary>
    /// Gets the schedule of the events which run on a game server, with the boss status of the runs going on.
    /// </summary>
    /// <param name="events">The active events: plugin type, configuration and boss status.</param>
    /// <param name="serverId">The id of the game server.</param>
    /// <param name="utcNow">The current time, in UTC.</param>
    /// <param name="serverTimeZone">The time zone of the timetables.</param>
    /// <returns>The events with starts in the window, the next one first.</returns>
    public static IReadOnlyList<ScheduledEvent> Build(IEnumerable<(Type PlugInType, PeriodicTaskConfiguration Configuration, BossStatus? Bosses)> events, byte serverId, DateTime utcNow, TimeZoneInfo serverTimeZone)
    {
        return events
            .Where(e => e.Configuration.AllowedServerIds.Count == 0 || e.Configuration.AllowedServerIds.Contains(serverId))
            .Select(e => new ScheduledEvent(GetName(e.PlugInType), e.Configuration.TaskDuration, GetStarts(e.Configuration, utcNow, serverTimeZone), e.Bosses))
            .Where(e => e.StartsUtc.Count > 0)
            .OrderBy(e => e.StartsUtc[0])
            .ThenBy(e => e.Name, StringComparer.Ordinal)
            .Take(MaximumEvents)
            .ToList();
    }

    /// <summary>
    /// Gets the name the players see for an event plugin.
    /// </summary>
    /// <param name="plugInType">The plugin type.</param>
    /// <returns>The name.</returns>
    public static string GetName(Type plugInType)
    {
        if (Names.TryGetValue(plugInType.Name, out var known))
        {
            return known;
        }

        var name = plugInType.GetCustomAttribute<DisplayNameAttribute>()?.DisplayName
                   ?? plugInType.GetCustomAttribute<DisplayAttribute>()?.GetName()
                   ?? plugInType.Name;
        const string muVoltaInvasion = "MU Volta invasion: ";
        if (name.StartsWith(muVoltaInvasion, StringComparison.Ordinal))
        {
            return name[muVoltaInvasion.Length..] + " invasion";
        }

        return name.EndsWith("PlugIn", StringComparison.Ordinal) ? name[..^"PlugIn".Length] : name;
    }

    /// <summary>
    /// Gets the boss status of an event plugin's run going on, from its public method
    /// <c>(int Alive, int Total, string? LastKiller)? GetBossStatus(IGameContext)</c> (the MU Volta invasions of
    /// MuVolta.PlugIns). Found by name, so the plugins don't need a type of this assembly and still load on older images.
    /// </summary>
    /// <param name="plugIn">The plugin.</param>
    /// <param name="gameContext">The game server.</param>
    /// <returns>The status; null if the plugin has none or no run with bosses is going on.</returns>
    public static BossStatus? GetBossStatus(object plugIn, GameLogic.IGameContext gameContext)
    {
        var method = plugIn.GetType().GetMethod("GetBossStatus", BindingFlags.Public | BindingFlags.Instance, [typeof(GameLogic.IGameContext)]);
        if (method?.ReturnType != typeof((int, int, string?)?))
        {
            return null;
        }

        return method.Invoke(plugIn, [gameContext]) is ValueTuple<int, int, string?> status && status.Item2 > 0
            ? new BossStatus(Math.Clamp(status.Item1, 0, status.Item2), status.Item2, string.IsNullOrWhiteSpace(status.Item3) ? null : status.Item3)
            : null;
    }

    /// <summary>
    /// Writes the response packet.
    /// </summary>
    /// <param name="events">The events.</param>
    /// <param name="utcNow">The current time, in UTC.</param>
    /// <returns>The packet.</returns>
    public static byte[] WritePacket(IReadOnlyList<ScheduledEvent> events, DateTime utcNow)
    {
        var body = new List<byte> { (byte)Math.Min(events.Count, MaximumEvents) };
        foreach (var e in events.Take(MaximumEvents))
        {
            var name = Encoding.UTF8.GetBytes(e.Name);
            if (name.Length > MaximumNameBytes)
            {
                name = name[..MaximumNameBytes];
            }

            body.Add((byte)name.Length);
            body.AddRange(name);
            var minutes = (ushort)Math.Clamp(Math.Round(e.Duration.TotalMinutes), 0, ushort.MaxValue);
            body.Add((byte)(minutes & 0xFF));
            body.Add((byte)(minutes >> 8));
            var starts = e.StartsUtc.Take(MaximumStartsPerEvent).ToList();
            body.Add((byte)starts.Count);
            foreach (var start in starts)
            {
                var seconds = (int)Math.Clamp(Math.Round((start - utcNow).TotalSeconds), int.MinValue, int.MaxValue);
                Span<byte> value = stackalloc byte[4];
                BinaryPrimitives.WriteInt32LittleEndian(value, seconds);
                body.AddRange(value.ToArray());
            }
        }

        foreach (var e in events.Take(MaximumEvents))
        {
            if (e.Bosses is not { Total: > 0 } bosses)
            {
                body.Add(0);
                continue;
            }

            body.Add(1);
            body.Add((byte)Math.Clamp(bosses.Alive, 0, byte.MaxValue));
            body.Add((byte)Math.Clamp(bosses.Total, 0, byte.MaxValue));
            var killer = bosses.LastKiller is { } name ? Encoding.UTF8.GetBytes(name) : Array.Empty<byte>();
            if (killer.Length > MaximumKillerNameBytes)
            {
                killer = killer[..MaximumKillerNameBytes];
            }

            body.Add((byte)killer.Length);
            body.AddRange(killer);
        }

        var packet = new byte[5 + body.Count];
        packet[0] = 0xC2;
        BinaryPrimitives.WriteUInt16BigEndian(packet.AsSpan(1), (ushort)packet.Length);
        packet[3] = Code;
        packet[4] = SubCode;
        body.CopyTo(packet, 5);
        return packet;
    }
}
