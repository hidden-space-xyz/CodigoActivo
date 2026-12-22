using System.Globalization;
using AwesomeAssertions;
using CodigoActivo.Infrastructure.Time;
using NSubstitute;
using Xunit;

namespace CodigoActivo.UnitTests.Infrastructure.Time;

public sealed class SystemClockTests
{
    private static readonly DateTimeOffset Instant = new(2026, 7, 4, 23, 30, 0, TimeSpan.Zero);

    private static TimeProvider At(DateTimeOffset instant)
    {
        var provider = Substitute.For<TimeProvider>();
        provider.GetUtcNow().Returns(instant);
        return provider;
    }

    private static TimeZoneInfo Zone(int offsetHours)
    {
        var id = offsetHours.ToString(CultureInfo.InvariantCulture);
        return TimeZoneInfo.CreateCustomTimeZone(id, TimeSpan.FromHours(offsetHours), id, id);
    }

    [Fact]
    public void UtcNowAnyTimezoneReturnsTheProvidedInstantUnshifted()
    {
        var sut = new SystemClock(Zone(5), At(Instant));

        sut.UtcNow.Should().Be(Instant);
    }

    [Theory]
    [InlineData(1, 2026, 7, 5)]
    [InlineData(14, 2026, 7, 5)]
    [InlineData(0, 2026, 7, 4)]
    [InlineData(-11, 2026, 7, 4)]
    public void TodayConfiguredTimezoneShiftsTheCalendarDate(
        int offsetHours,
        int year,
        int month,
        int day
    )
    {
        var sut = new SystemClock(Zone(offsetHours), At(Instant));

        sut.Today.Should().Be(new DateOnly(year, month, day));
    }

    [Fact]
    public void TimeZoneConfiguredTimezoneIsExposedUnchanged()
    {
        var zone = Zone(3);

        new SystemClock(zone).TimeZone.Should().Be(zone);
    }
}
