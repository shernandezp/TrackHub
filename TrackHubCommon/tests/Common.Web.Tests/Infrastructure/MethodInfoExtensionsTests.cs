using Common.Web.Infrastructure;
using FluentAssertions;

namespace Common.Web.Tests.Infrastructure;

public class MethodInfoExtensionsTests
{
    internal static void NamedMethod() { }

    [Fact]
    public void AnonymousMethod_WithNamedDelegate_DoesNotThrow()
    {
        Delegate del = NamedMethod;
        var act = () => Ardalis.GuardClauses.Guard.Against.AnonymousMethod(del);
        act.Should().NotThrow();
    }

    [Fact]
    public void AnonymousMethod_WithAnonymousDelegate_ThrowsArgumentException()
    {
        Delegate del = () => { };
        var act = () => Ardalis.GuardClauses.Guard.Against.AnonymousMethod(del);
        act.Should().Throw<ArgumentException>()
            .WithMessage("*anonymous*");
    }
}
