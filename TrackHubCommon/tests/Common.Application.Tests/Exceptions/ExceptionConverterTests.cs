using Common.Application.Exceptions;
using FluentAssertions;
using FluentValidation.Results;
using GraphQL;

namespace Common.Application.Tests.Exceptions;

public class ExceptionConverterTests
{
    [Fact]
    public void ConvertToIError_GraphQLError_WithPathAndLocations_PropagatesToError()
    {
        var error = new GraphQLError
        {
            Message = "boom",
            Path = new ErrorPath(new object[] { "user", "name" }),
            Locations =
            [
                new GraphQLLocation { Line = 3, Column = 7 }
            ]
        };

        var result = error.ConvertToIError();

        result.Message.Should().Be("boom");
        result.Path.Should().NotBeNull();
        result.Path!.ToList().Should().ContainInOrder("user", "name");
        result.Locations.Should().NotBeNull();
        result.Locations!.Should().ContainSingle()
            .Which.Should().Match<HotChocolate.Location>(l => l.Line == 3 && l.Column == 7);
    }

    [Fact]
    public void ConvertToIError_GraphQLError_WithoutOptionalFields_HasNoPathOrLocations()
    {
        var error = new GraphQLError { Message = "naked" };

        var result = error.ConvertToIError();

        result.Message.Should().Be("naked");
        result.Path.Should().BeNull();
        (result.Locations is null || result.Locations.Count == 0).Should().BeTrue();
    }
}
