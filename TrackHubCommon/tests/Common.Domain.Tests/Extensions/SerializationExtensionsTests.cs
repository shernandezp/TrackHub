using Common.Domain.Extensions;
using FluentAssertions;

namespace Common.Domain.Tests.Extensions;

public class SerializationExtensionsTests
{
    private class SampleDto
    {
        public string? Name { get; set; }
        public int Value { get; set; }
    }

    [Fact]
    public void Deserialize_CaseInsensitive_ReturnsObject()
    {
        var json = """{"NAME":"Test","VALUE":42}""";
        var result = json.Deserialize<SampleDto>();
        result.Should().NotBeNull();
        result!.Name.Should().Be("Test");
    }
}
