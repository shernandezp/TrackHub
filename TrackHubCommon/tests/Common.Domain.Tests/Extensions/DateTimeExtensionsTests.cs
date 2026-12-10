using Common.Domain.Extensions;
using FluentAssertions;

namespace Common.Domain.Tests.Extensions;

public class DateTimeExtensionsTests
{
    [Fact]
    public void ToIso8601String_NonUtcOffset_NormalizesToUtc()
    {
        var date = new DateTimeOffset(2026, 1, 15, 10, 30, 45, TimeSpan.FromHours(-5));
        date.ToIso8601String().Should().Be("2026-01-15T15:30:45Z");
    }
}
