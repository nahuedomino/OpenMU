// <copyright file="EventScheduleTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Moq;
using MUnique.OpenMU.GameLogic.PlugIns.PeriodicTasks;
using MUnique.OpenMU.GameServer.MessageHandler.MuVolta;

/// <summary>
/// Tests the event schedule of the MU Volta client's event window (H key).
/// </summary>
[TestFixture]
public class EventScheduleTest
{
    private static readonly DateTime Now = new(2026, 11, 16, 1, 10, 0, DateTimeKind.Utc);

    /// <summary>
    /// A run which is going on now is listed with its start, then the starts of the next 24 hours.
    /// </summary>
    [Test]
    public void StartsIncludeTheRunningOneAndTheNext24Hours()
    {
        var configuration = new PeriodicTaskConfiguration
        {
            TaskDuration = TimeSpan.FromMinutes(20),
            Timetable = [new TimeOnly(1, 0), new TimeOnly(5, 0)],
        };

        var starts = EventSchedule.GetStarts(configuration, Now, TimeZoneInfo.Utc);

        Assert.That(starts, Is.EqualTo(new[]
        {
            new DateTime(2026, 11, 16, 1, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 11, 16, 5, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 11, 17, 1, 0, 0, DateTimeKind.Utc),
        }));
    }

    /// <summary>
    /// The timetable is in the server's time zone (Argentina: UTC-3).
    /// </summary>
    [Test]
    public void TheTimetableIsInTheServerTimeZone()
    {
        var argentina = TimeZoneInfo.CreateCustomTimeZone("ART", TimeSpan.FromHours(-3), "ART", "ART");
        var configuration = new PeriodicTaskConfiguration { TaskDuration = TimeSpan.FromMinutes(10), Timetable = [new TimeOnly(0, 0)] };

        var starts = EventSchedule.GetStarts(configuration, Now, argentina);

        Assert.That(starts, Is.EqualTo(new[] { new DateTime(2026, 11, 16, 3, 0, 0, DateTimeKind.Utc) }));
    }

    /// <summary>
    /// A task which is limited to some days is only listed when one of them is in the next 24 hours.
    /// </summary>
    /// <param name="allowedDay">The day of November 2026 on which the task is allowed.</param>
    /// <param name="expectedStarts">The expected number of listed starts.</param>
    [TestCase(15, 0)]
    [TestCase(16, 1)]
    [TestCase(17, 1)]
    [TestCase(18, 0)]
    public void OnlyTheAllowedDaysAreListed(int allowedDay, int expectedStarts)
    {
        var date = new DateOnly(2026, 11, allowedDay);
        var configuration = new OneDayConfiguration(date) { TaskDuration = TimeSpan.FromHours(1), Timetable = [new TimeOnly(1, 0)] };

        var starts = EventSchedule.GetStarts(configuration, Now, TimeZoneInfo.Utc);
        var events = EventSchedule.Build([(typeof(HappyHourPlugIn), configuration)], 0, Now, TimeZoneInfo.Utc);

        Assert.That(starts, Is.EqualTo(Enumerable.Repeat(date.ToDateTime(new TimeOnly(1, 0), DateTimeKind.Utc), expectedStarts)));
        Assert.That(events, Has.Count.EqualTo(expectedStarts));
    }

    /// <summary>
    /// The next start skips the days which aren't allowed, and there's none when the allowed day is over.
    /// </summary>
    [Test]
    public void TheNextStartSkipsDaysWhichAreNotAllowed()
    {
        var later = new OneDayConfiguration(new DateOnly(2026, 11, 20)) { Timetable = [new TimeOnly(1, 0)] };
        var over = new OneDayConfiguration(new DateOnly(2026, 11, 15)) { Timetable = [new TimeOnly(1, 0)] };

        Assert.That(later.GetNextStartUtc(Now, TimeZoneInfo.Utc), Is.EqualTo(new DateTime(2026, 11, 20, 1, 0, 0, DateTimeKind.Utc)));
        Assert.That(over.GetNextStartUtc(Now, TimeZoneInfo.Utc), Is.Null);
    }

    /// <summary>
    /// Events of other game servers are left out; the next one comes first; the names are the players' names.
    /// </summary>
    [Test]
    public void BuildFiltersByServerAndOrdersByStart()
    {
        var bloodCastle = new PeriodicTaskConfiguration { TaskDuration = TimeSpan.FromMinutes(20), Timetable = [new TimeOnly(9, 0)] };
        var happyHour = new PeriodicTaskConfiguration { TaskDuration = TimeSpan.FromMinutes(60), Timetable = [new TimeOnly(2, 0)] };
        var otherServer = new PeriodicTaskConfiguration { TaskDuration = TimeSpan.FromMinutes(5), Timetable = [new TimeOnly(1, 30)], AllowedServerIds = [1] };

        var events = EventSchedule.Build(
            [(typeof(BloodCastleStartPlugIn), bloodCastle), (typeof(HappyHourPlugIn), happyHour), (typeof(KanturuStartPlugIn), otherServer)],
            0,
            Now,
            TimeZoneInfo.Utc);

        Assert.That(events.Select(e => e.Name), Is.EqualTo(new[] { "Happy Hour", "Blood Castle" }));
        Assert.That(events[0].Duration, Is.EqualTo(TimeSpan.FromMinutes(60)));
    }

    /// <summary>
    /// The configuration of the event plugins is found by reflection, also on the mini game and invasion plugins.
    /// </summary>
    /// <param name="plugInType">The plugin type.</param>
    [TestCase(typeof(BloodCastleStartPlugIn))]
    [TestCase(typeof(HappyHourPlugIn))]
    [TestCase(typeof(KanturuStartPlugIn))]
    [TestCase(typeof(GameLogic.PlugIns.InvasionEvents.RedDragonInvasionPlugIn))]
    public void TheConfigurationOfAnEventPlugInIsFound(Type plugInType)
    {
        var property = plugInType.GetProperty("Configuration", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
        Assert.That(property, Is.Not.Null);
        Assert.That(typeof(PeriodicTaskConfiguration).IsAssignableFrom(property!.PropertyType), Is.True);
        Assert.That(typeof(IScheduledPlugIn).IsAssignableFrom(plugInType), Is.True);
    }

    /// <summary>
    /// The packet: C2 header, FA 02, count, then per event the name, duration and the starts in seconds from now.
    /// </summary>
    [Test]
    public void PacketCarriesNamesDurationsAndSecondsFromNow()
    {
        var events = new[] { new ScheduledEvent("Kanturu", TimeSpan.FromMinutes(20), [Now.AddMinutes(-10), Now.AddHours(1)]) };

        var packet = EventSchedule.WritePacket(events, Now);

        var expected = new List<byte> { 0xC2, 0x00, 0x00, 0xFA, 0x02, 0x01, 0x07 };
        expected.AddRange("Kanturu"u8.ToArray());
        expected.AddRange(new byte[] { 20, 0, 2 });
        expected.AddRange(BitConverter.GetBytes(-600));
        expected.AddRange(BitConverter.GetBytes(3600));
        expected.Add(0); // no boss status
        expected[2] = (byte)expected.Count;
        Assert.That(packet, Is.EqualTo(expected.ToArray()));
    }

    /// <summary>
    /// After the events, per event its boss status: 0, or 1 with alive, total and the last killer's name.
    /// </summary>
    [Test]
    public void PacketEndsWithTheBossStatusOfEachEvent()
    {
        var events = new[]
        {
            new ScheduledEvent("Balrog invasion", TimeSpan.FromMinutes(30), [Now.AddMinutes(-10)], new BossStatus(0, 1, "Vesper")),
            new ScheduledEvent("Kanturu", TimeSpan.FromMinutes(20), [Now.AddHours(1)]),
            new ScheduledEvent("Red Dragons invasion", TimeSpan.FromMinutes(30), [Now.AddMinutes(-5)], new BossStatus(3, 5, null)),
        };

        var packet = EventSchedule.WritePacket(events, Now);

        var trailer = new List<byte> { 1, 0, 1, 6 };
        trailer.AddRange("Vesper"u8.ToArray());
        trailer.Add(0);
        trailer.AddRange(new byte[] { 1, 3, 5, 0 });
        Assert.That(packet[^trailer.Count..], Is.EqualTo(trailer.ToArray()));
        Assert.That(packet[1] << 8 | packet[2], Is.EqualTo(packet.Length));
    }

    /// <summary>
    /// The boss status is read from a plugin's public GetBossStatus(IGameContext) by reflection; plugins without
    /// one, and runs without bosses, have none.
    /// </summary>
    [Test]
    public void TheBossStatusIsReadFromThePlugIn()
    {
        var context = new Mock<GameLogic.IGameContext>().Object;

        Assert.That(EventSchedule.GetBossStatus(new WithBosses((2, 5, "Brokling")), context), Is.EqualTo(new BossStatus(2, 5, "Brokling")));
        Assert.That(EventSchedule.GetBossStatus(new WithBosses((0, 1, " ")), context), Is.EqualTo(new BossStatus(0, 1, null)));
        Assert.That(EventSchedule.GetBossStatus(new WithBosses(null), context), Is.Null);
        Assert.That(EventSchedule.GetBossStatus(new WithBosses((0, 0, null)), context), Is.Null);
        Assert.That(EventSchedule.GetBossStatus(new object(), context), Is.Null);
    }

    /// <summary>
    /// The shape of MuVolta.PlugIns' invasion plugins.
    /// </summary>
    private sealed class WithBosses((int Alive, int Total, string? LastKiller)? status)
    {
        public (int Alive, int Total, string? LastKiller)? GetBossStatus(GameLogic.IGameContext gameContext) => status;
    }

    private sealed class OneDayConfiguration(DateOnly allowedDay) : PeriodicTaskConfiguration
    {
        /// <inheritdoc />
        public override bool IsAllowedOn(DateOnly date) => date == allowedDay;
    }
}
