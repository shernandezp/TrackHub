using Common.Application.Exceptions;
using Common.Application.Interfaces;
using TrackHub.Manager.Application.PublicLinks.Commands;
using TrackHub.Manager.Domain.Constants;
using TrackHub.Manager.Domain.Interfaces;
using TrackHub.Manager.Domain.Records;

namespace TrackHub.Manager.Application.UnitTests.PublicLinks;

/// <summary>
/// Pins the compensation on the user-reachable <c>[AllowCrossAccount]</c> mint surface: the marker
/// switches the pipeline tenant guard off for EVERY caller, so the handler's own re-binding of
/// USER principals to their own account is the only thing preventing a permanent, anonymous
/// cross-tenant document leak. Removing that check fails these tests.
/// </summary>
[TestFixture]
public class CreatePublicLinkGrantScopeTests
{
    private static PublicLinkGrantDto GrantFor(Guid accountId, string resourceType = DocumentSharing.ResourceType)
        => new(accountId, resourceType, Guid.NewGuid().ToString(), PublicLinkTargets.ScopeFor(resourceType)!, "share",
            DateTimeOffset.UtcNow.AddDays(1), Guid.NewGuid().ToString());

    private static CreatePublicLinkGrantCommandHandler Handler(
        Mock<IPublicLinkGrantWriter> writer, ICurrentPrincipal principal, Mock<IDocumentReader>? documents = null)
        => new(writer.Object, (documents ?? new Mock<IDocumentReader>()).Object, principal);

    private static ICurrentPrincipal Principal(PrincipalType type, Guid? accountId)
    {
        var principal = new Mock<ICurrentPrincipal>();
        principal.SetupGet(p => p.PrincipalType).Returns(type);
        principal.SetupGet(p => p.AccountId).Returns(accountId);
        return principal.Object;
    }

    [Test]
    public async Task User_MintingAGrantForAForeignAccount_IsForbidden_AndNothingIsWritten()
    {
        var writer = new Mock<IPublicLinkGrantWriter>();
        var handler = Handler(writer, Principal(PrincipalType.User, Guid.NewGuid()));

        await Assert.ThrowsAsync<ForbiddenAccessException>(() => handler.Handle(
            new CreatePublicLinkGrantCommand(GrantFor(Guid.NewGuid())), CancellationToken.None));
        writer.Verify(
            w => w.CreatePublicLinkGrantAsync(It.IsAny<PublicLinkGrantDto>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Test]
    public async Task User_MintingAGrantForTheirOwnAccount_Passes()
    {
        var accountId = Guid.NewGuid();
        var writer = new Mock<IPublicLinkGrantWriter>();
        var handler = Handler(writer, Principal(PrincipalType.User, accountId));

        await handler.Handle(new CreatePublicLinkGrantCommand(GrantFor(accountId)), CancellationToken.None);

        writer.Verify(
            w => w.CreatePublicLinkGrantAsync(It.IsAny<PublicLinkGrantDto>(), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Test]
    public async Task GlobalServiceIdentity_MintingOnBehalfOfATenant_Passes()
    {
        // The trip_client hop the [AllowCrossAccount] marker exists for: the account it sends is
        // the sharing user's own, carried on the DTO.
        var writer = new Mock<IPublicLinkGrantWriter>();
        var handler = Handler(writer, Principal(PrincipalType.ServiceClient, null));

        await handler.Handle(
            new CreatePublicLinkGrantCommand(GrantFor(Guid.NewGuid(), PublicLinkTargets.TripResourceType)), CancellationToken.None);

        writer.Verify(
            w => w.CreatePublicLinkGrantAsync(It.IsAny<PublicLinkGrantDto>(), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Test]
    public async Task User_MintingATripLink_IsRefused_AndNothingIsWritten()
    {
        var accountId = Guid.NewGuid();
        var writer = new Mock<IPublicLinkGrantWriter>();
        var handler = Handler(writer, Principal(PrincipalType.User, accountId));

        await Assert.ThrowsAsync<ValidationException>(() => handler.Handle(
            new CreatePublicLinkGrantCommand(GrantFor(accountId, PublicLinkTargets.TripResourceType)), CancellationToken.None));
        writer.Verify(
            w => w.CreatePublicLinkGrantAsync(It.IsAny<PublicLinkGrantDto>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Test]
    public async Task User_SharingADocumentTheyCannotSee_IsNotFound_AndNothingIsWritten()
    {
        var accountId = Guid.NewGuid();
        var writer = new Mock<IPublicLinkGrantWriter>();
        var documents = new Mock<IDocumentReader>();
        documents.Setup(d => d.GetDocumentAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Ardalis.GuardClauses.NotFoundException("Document", "missing"));
        var handler = Handler(writer, Principal(PrincipalType.User, accountId), documents);

        await Assert.ThrowsAsync<Ardalis.GuardClauses.NotFoundException>(() => handler.Handle(
            new CreatePublicLinkGrantCommand(GrantFor(accountId)), CancellationToken.None));
        writer.Verify(
            w => w.CreatePublicLinkGrantAsync(It.IsAny<PublicLinkGrantDto>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [TestCase("QA public-link", "00000000-0000-0000-0000-000000000001", "qa scopes", "ResourceType")]
    [TestCase("Trip", "qa resourceId", "trip.track", "ResourceId")]
    [TestCase("Trip", "00000000-0000-0000-0000-000000000000", "trip.track", "ResourceId")]
    [TestCase("Document", "00000000-0000-0000-0000-000000000001", "trip.track", "Scopes")]
    public void Validator_RefusesUnknownTypesNonGuidIdsAndForeignScopes(string type, string id, string scopes, string property)
    {
        var grant = new PublicLinkGrantDto(Guid.NewGuid(), type, id, scopes, "qa", DateTimeOffset.UtcNow.AddDays(1), null);

        var result = new CreatePublicLinkGrantCommandValidator().Validate(new CreatePublicLinkGrantCommand(grant));

        Assert.That(result.Errors.Select(e => e.PropertyName), Has.Some.EndsWith(property));
    }

    [TestCase("Document", "document.read")]
    [TestCase("Trip", "trip.track")]
    public void Validator_AcceptsTheTwoRealLinkShapes(string type, string scopes)
    {
        var grant = new PublicLinkGrantDto(Guid.NewGuid(), type, Guid.NewGuid().ToString(), scopes, "qa", DateTimeOffset.UtcNow.AddDays(1), null);

        Assert.That(new CreatePublicLinkGrantCommandValidator().Validate(new CreatePublicLinkGrantCommand(grant)).IsValid, Is.True);
    }
}
