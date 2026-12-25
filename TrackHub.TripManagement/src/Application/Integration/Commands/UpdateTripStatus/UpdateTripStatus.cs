// Copyright (c) 2026 Sergio Hernandez. All rights reserved.
//
//  Licensed under the Apache License, Version 2.0 (the "License").
//  You may not use this file except in compliance with the License.
//  You may obtain a copy of the License at
//
//      http://www.apache.org/licenses/LICENSE-2.0
//
//  Unless required by applicable law or agreed to in writing, software
//  distributed under the License is distributed on an "AS IS" BASIS,
//  WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
//  See the License for the specific language governing permissions and
//  limitations under the License.
//

using TrackHub.TripManagement.Application.Trips.Commands.Lifecycle;
using Microsoft.Extensions.Logging;
using TrackHub.TripManagement.Application.Common;

namespace TrackHub.TripManagement.Application.Integration.Commands.UpdateTripStatus;

/// <summary>
/// Partner/TMS status push, addressed by <c>ExternalReference</c> so the caller never needs to
/// learn TrackHub's ids. Per-item results, never a batch failure, and the same
/// transition matrix as the portal path — an integration cannot drive a trip through a state
/// change a dispatcher would be refused.
/// </summary>
[Authorize(Resource = Resources.Trips, Action = Actions.Write, PrincipalTypes = "ServiceClient")]
[RequireFeature(FeatureKeys.TripManagement)]
// Enforcement: each item resolves its trip by external reference within AccountId.
[AccountScopeEnforcedInHandler]
public readonly record struct UpdateTripStatusCommand(
    Guid AccountId,
    IReadOnlyCollection<TripStatusUpdateItem> Updates) : IRequest<IReadOnlyCollection<TripImportResultVm>>;

public readonly record struct TripStatusUpdateItem(string ExternalReference, string Status, string? Reason);

public sealed class UpdateTripStatusCommandHandler(
    ITripWriter writer,
    ITripReader reader,
    IAlertEmitter alertEmitter,
    ILogger<UpdateTripStatusCommandHandler> logger) : IRequestHandler<UpdateTripStatusCommand, IReadOnlyCollection<TripImportResultVm>>
{
    public async Task<IReadOnlyCollection<TripImportResultVm>> Handle(UpdateTripStatusCommand request, CancellationToken cancellationToken)
    {
        var results = new List<TripImportResultVm>(request.Updates.Count);

        foreach (var update in request.Updates)
        {
            try
            {
                results.Add(await ApplyAsync(request.AccountId, update, cancellationToken));
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Trip status update failed for external reference {ExternalReference}", update.ExternalReference);
                results.Add(PartnerErrorResult.Describe(ex, update.ExternalReference, null, "TRIP_STATUS_UPDATE_FAILED"));
            }
        }

        return results;
    }

    private async Task<TripImportResultVm> ApplyAsync(Guid accountId, TripStatusUpdateItem update, CancellationToken cancellationToken)
    {
        var trip = await TripLookup.FindByExternalReferenceAsync(reader, accountId, update.ExternalReference, cancellationToken);
        if (trip is not { } current)
            return new TripImportResultVm(update.ExternalReference, false, null, "TRIP_NOT_FOUND", "No trip with that external reference.");

        if (!TripStatuses.CanTransition(current.Status, update.Status))
            return new TripImportResultVm(update.ExternalReference, false, current.TripId, TripErrorCodes.InvalidTransition, $"{current.Status} cannot transition to {update.Status}.");

        // The portal's own transition, alerts included. A key per status would make the second
        // pause or resume of a trip a silent no-op.
        var eventType = TripEventTypes.ForTransition(current.Status, update.Status);
        await TripLifecycleTransition.ExecuteAsync(
            reader, writer, alertEmitter, logger,
            current.TripId, accountId, scopeUserId: null,
            update.Status, eventType, TripLifecycleRules.AlertSeverityOf(eventType),
            TripEventSources.ServiceClient,
            update.Reason, force: false,
            TripLifecycleRules.IdempotencyKey(eventType, current.TripId, DateTimeOffset.UtcNow),
            measuredAt: null,
            cancellationToken);

        return new TripImportResultVm(update.ExternalReference, true, current.TripId, null, null);
    }
}

public sealed class UpdateTripStatusValidator : AbstractValidator<UpdateTripStatusCommand>
{
    public UpdateTripStatusValidator()
    {
        RuleFor(v => v.AccountId).NotEmpty();
        RuleFor(v => v.Updates).NotEmpty();
        RuleForEach(v => v.Updates).ChildRules(update =>
        {
            update.RuleFor(u => u.ExternalReference).NotEmpty().MaximumLength(80);
            update.RuleFor(u => u.Status).Must(TripStatuses.IsValid).WithMessage("Unknown trip status.");
            update.RuleFor(u => u.Reason).MaximumLength(500);
        });
    }
}
