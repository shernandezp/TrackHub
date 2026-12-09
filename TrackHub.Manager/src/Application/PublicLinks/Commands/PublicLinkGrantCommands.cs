using Common.Application.Interfaces;
using FluentValidation.Results;
using TrackHub.Manager.Domain.Constants;
using ValidationException = Common.Application.Exceptions.ValidationException;

namespace TrackHub.Manager.Application.PublicLinks.Commands;

// MIXED SURFACE — read the handler before touching these attributes.
// [AllowCrossAccount] exists for TripManagement's trip_client hop, but it switches the guard off for
// EVERY caller; a grant for another tenant's document would be a permanent, anonymous data leak, so
// the handler re-binds user principals to their own account.
[Authorize(Resource = Resources.PublicLinks, Action = Actions.Write)]
[RequireFeature(FeatureKeys.PublicLinks)]
[AllowCrossAccount("TripManagement relays a user's trip-share action to Manager under the global trip_client identity (spec 11 §18.10 forbids a parallel link mechanism), and that token carries no account claim. User principals are NOT unguarded by this: the handler binds them to their own account below.")]
public readonly record struct CreatePublicLinkGrantCommand(PublicLinkGrantDto PublicLinkGrant) : IRequest<PublicLinkGrantVm>;
public class CreatePublicLinkGrantCommandHandler(IPublicLinkGrantWriter writer, IDocumentReader documentReader, ICurrentPrincipal principal) : IRequestHandler<CreatePublicLinkGrantCommand, PublicLinkGrantVm>
{
    public async Task<PublicLinkGrantVm> Handle(CreatePublicLinkGrantCommand request, CancellationToken cancellationToken)
    {
        if (principal.PrincipalType == PrincipalType.User)
        {
            // Restores, for user principals only, the tenant binding that [AllowCrossAccount] removes.
            if (principal.AccountId != request.PublicLinkGrant.AccountId)
            {
                throw new ForbiddenAccessException(
                    "Insufficient permissions. A public link may only be issued for the caller's own account.");
            }

            // A trip link opens nothing without the disclosure record TripManagement writes when it shares the trip.
            if (request.PublicLinkGrant.ResourceType != DocumentSharing.ResourceType)
            {
                throw new ValidationException([new ValidationFailure(
                    nameof(PublicLinkGrantDto.ResourceType), "A trip link is created by sharing the trip.")]);
            }

            // Throws unless the document exists and is visible to the caller.
            await documentReader.GetDocumentAsync(Guid.Parse(request.PublicLinkGrant.ResourceId), cancellationToken);
        }

        return await writer.CreatePublicLinkGrantAsync(request.PublicLinkGrant, cancellationToken);
    }
}

public sealed class CreatePublicLinkGrantCommandValidator : AbstractValidator<CreatePublicLinkGrantCommand>
{
    public CreatePublicLinkGrantCommandValidator()
    {
        RuleFor(v => v.PublicLinkGrant.ResourceType).NotEmpty()
            .Must(PublicLinkTargets.IsKnown).WithMessage("Unknown public link resource type.");
        RuleFor(v => v.PublicLinkGrant.ResourceId).NotEmpty()
            .Must(id => Guid.TryParse(id, out var parsed) && parsed != Guid.Empty).WithMessage("The resource id must be a non-empty GUID.");
        RuleFor(v => v.PublicLinkGrant.Scopes).NotEmpty()
            .Must((v, scopes) => scopes == PublicLinkTargets.ScopeFor(v.PublicLinkGrant.ResourceType))
            .When(v => PublicLinkTargets.IsKnown(v.PublicLinkGrant.ResourceType))
            .WithMessage(v => $"A {v.PublicLinkGrant.ResourceType} link carries the scope '{PublicLinkTargets.ScopeFor(v.PublicLinkGrant.ResourceType)}'.");
        RuleFor(v => v.PublicLinkGrant.Purpose).NotEmpty().MaximumLength(ColumnMetadata.DefaultDescriptionLength);
        RuleFor(v => v.PublicLinkGrant.CreatedByPrincipalId).MaximumLength(ColumnMetadata.DefaultNameLength);
        RuleFor(v => v.PublicLinkGrant.ExpiresAt).GreaterThan(_ => DateTimeOffset.UtcNow);
    }
}

[Authorize(Resource = Resources.PublicLinks, Action = Actions.Delete)]
[AllowCrossAccount("TripManagement relays a user's trip-share revocation here under the global trip_client identity with no account claim (same hop as CreatePublicLinkGrantCommand above). Tenant callers are NOT unguarded by this: PublicLinkGrantWriter.RevokePublicLinkGrantAsync loads the grant and RequireAccountWriteAccess checks its owning account.")]
public readonly record struct RevokePublicLinkGrantCommand(Guid PublicLinkGrantId, string? RevokedBy = null) : IRequest;
public class RevokePublicLinkGrantCommandHandler(IPublicLinkGrantWriter writer) : IRequestHandler<RevokePublicLinkGrantCommand>
{
    public async Task Handle(RevokePublicLinkGrantCommand request, CancellationToken cancellationToken) => await writer.RevokePublicLinkGrantAsync(request.PublicLinkGrantId, request.RevokedBy, cancellationToken);
}

// Access counting and the PublicLinkAccessed audit event live only in IPublicLinkGrantResolver: an
// access that was not a successful resolution is not an access, so no standalone "record access" surface.
