using Common.Application.Attributes;
using Common.Application.Behaviors;
using Common.Application.Exceptions;
using Common.Application.Interfaces;
using Common.Mediator;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace Common.Application.Tests.Behaviors;

public class RateLimitingBehaviorTests
{
    private class NonRateLimitedRequest : IRequest<string> { }

    [RateLimiting(PermitLimit = 2, WindowSeconds = 60, PartitionKey = "user")]
    private class RateLimitedRequest : IRequest<string> { }

    [RateLimiting(PermitLimit = 2, WindowSeconds = 60, PartitionKey = "client")]
    private class ClientRateLimitedRequest : IRequest<string> { }

    [Fact]
    public async Task Handle_NoRateLimitAttribute_ProceedsToNext()
    {
        var user = new Mock<IUser>();
        var behavior = new RateLimitingBehavior<NonRateLimitedRequest, string>(user.Object, NullLogger<RateLimitingBehavior<NonRateLimitedRequest, string>>.Instance);
        var result = await behavior.HandleAsync(new NonRateLimitedRequest(), () => Task.FromResult("OK"), CancellationToken.None);
        result.Should().Be("OK");
    }

    [Fact]
    public async Task Handle_UnresolvablePartitionKey_StillEnforcesTheLimit()
    {
        var user = new Mock<IUser>();
        user.Setup(u => u.Id).Returns((string?)null);
        user.Setup(u => u.Client).Returns((string?)null);
        user.Setup(u => u.SubjectId).Returns((string?)null);
        var behavior = new RateLimitingBehavior<RateLimitedRequest, string>(user.Object, NullLogger<RateLimitingBehavior<RateLimitedRequest, string>>.Instance);

        await behavior.HandleAsync(new RateLimitedRequest(), () => Task.FromResult("OK"), CancellationToken.None);
        await behavior.HandleAsync(new RateLimitedRequest(), () => Task.FromResult("OK"), CancellationToken.None);

        var act = () => behavior.HandleAsync(new RateLimitedRequest(), () => Task.FromResult("OK"), CancellationToken.None);
        await act.Should().ThrowAsync<TooManyRequestsException>();
    }

    [Fact]
    public async Task Handle_ExceedsLimit_ThrowsTooManyRequests()
    {
        var userId = Guid.NewGuid().ToString();
        var user = new Mock<IUser>();
        user.Setup(u => u.Id).Returns(userId);

        // A unique client id keeps the client partition free of cross-test interference.
        user.Setup(u => u.Client).Returns($"unique-client-{Guid.NewGuid()}");
        var behavior = new RateLimitingBehavior<ClientRateLimitedRequest, string>(user.Object, NullLogger<RateLimitingBehavior<ClientRateLimitedRequest, string>>.Instance);

        await behavior.HandleAsync(new ClientRateLimitedRequest(), () => Task.FromResult("OK"), CancellationToken.None);
        await behavior.HandleAsync(new ClientRateLimitedRequest(), () => Task.FromResult("OK"), CancellationToken.None);

        var act = () => behavior.HandleAsync(new ClientRateLimitedRequest(), () => Task.FromResult("OK"), CancellationToken.None);
        var ex = await act.Should().ThrowAsync<TooManyRequestsException>();
        ex.Which.RetryAfterSeconds.Should().BeGreaterThan(0);
    }
}
