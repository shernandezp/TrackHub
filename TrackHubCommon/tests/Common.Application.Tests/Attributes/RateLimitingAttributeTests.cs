using Common.Application.Attributes;
using FluentAssertions;

namespace Common.Application.Tests.Attributes;

public class RateLimitingAttributeTests
{
    [Fact]
    public void Defaults_AreCorrect()
    {
        var attr = new RateLimitingAttribute();
        attr.PermitLimit.Should().Be(100);
        attr.WindowSeconds.Should().Be(60);
        attr.SegmentsPerWindow.Should().Be(1);
        attr.QueueLimit.Should().Be(0);
        attr.PartitionKey.Should().Be("user");
    }

}
