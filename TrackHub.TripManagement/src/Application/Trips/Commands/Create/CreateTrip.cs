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

using System.Globalization;
using Common.Domain.Helpers;
using Common.Domain.Time;
using Common.Application.Interfaces;
using TrackHub.TripManagement.Application.Common;

namespace TrackHub.TripManagement.Application.Trips.Commands.Create;

/// <summary>
/// Creates a trip in the CALLER's account. <see cref="TripDto"/> deliberately carries no
/// <c>AccountId</c>: the tenant is resolved from the token, never accepted from the wire.
/// </summary>
[Authorize(Resource = Resources.Trips, Action = Actions.Write)]
[RequireFeature(FeatureKeys.TripManagement)]
// Enforcement: the handler derives the caller's own account and passes it to the reader/writer,
// which filters every row on it (TripVisibility is the single visibility resolver).
[AccountScopeEnforcedInHandler]
public readonly record struct CreateTripCommand(TripDto Trip) : IRequest<TripVm>;

public sealed class CreateTripCommandHandler(
    ITripWriter writer,
    ITripReader reader,
    IUserReader userReader,
    IUser user,
    IManagerValidationClient managerValidationClient,
    IServiceOrderValidator serviceOrderValidator,
    ITransporterTollClassStore tollClassStore,
    IAccountFeatureReader? features = null,
    IAccountTimeZoneResolver? zones = null) : IRequestHandler<CreateTripCommand, TripVm>
{
    private Guid UserId { get; } = TripVisibility.RequireUserId(user);

    public async Task<TripVm> Handle(CreateTripCommand request, CancellationToken cancellationToken)
    {
        var caller = await userReader.GetUserAsync(UserId, cancellationToken);

        // Group visibility AND account, through the single visibility source.
        await TripVisibility.EnsureTransporterVisibleAsync(reader, user, caller.AccountId, UserId, request.Trip.TransporterId, cancellationToken);

        // Every referenced parent is validated against the trip's account at write time.
        // A staff qualifies only through Manager's assignment rules.
        if (request.Trip.StaffId is { } staffId)
        {
            var assignable = await managerValidationClient.ValidateStaffAssignmentAsync(
                staffId, "Transporter", request.Trip.TransporterId, cancellationToken);
            if (!assignable)
                throw TripValidationFailure.Create(nameof(TripDto.StaffId), TripErrorCodes.StaffNotAssignable);
        }

        // ServiceOrderId goes through a port whose default accepts any reference; the call site starts
        // enforcing once a real implementation is registered (see IServiceOrderValidator).
        await TripVisibility.EnsureServiceOrderInAccountAsync(
            serviceOrderValidator, request.Trip.ServiceOrderId, caller.AccountId, cancellationToken);

        // A trip saved without a code is numbered by the system within its day.
        var assignCode = string.IsNullOrWhiteSpace(request.Trip.Code);
        if (!assignCode)
        {
            var duplicate = await TripLookup.FindByCodeAsync(reader, caller.AccountId, request.Trip.Code, cancellationToken);
            if (duplicate is not null)
                throw ConflictException.WithCode(TripErrorCodes.DuplicateTripCode);
        }

        if (!string.IsNullOrWhiteSpace(request.Trip.ExternalReference))
        {
            var duplicateReference = await TripLookup.FindByExternalReferenceAsync(reader, caller.AccountId, request.Trip.ExternalReference, cancellationToken);
            if (duplicateReference is not null)
                throw ConflictException.WithCode(TripErrorCodes.DuplicateExternalReference);
        }

        var trip = request.Trip;
        if (string.IsNullOrWhiteSpace(trip.TollVehicleClass))
        {
            var resolved = await tollClassStore.ResolveClassAsync(caller.AccountId, trip.TransporterId, cancellationToken);
            trip = trip with { TollVehicleClass = resolved };
        }

        // No TripEvent row is written here on purpose: TripCreated is a DOMAIN event raised by the
        // writer. A TripEvent row would make the trip undeletable the instant it was created,
        // because delete is permitted only for a Created trip with no events.
        if (!assignCode)
        {
            return await writer.CreateTripAsync(trip, caller.AccountId, cancellationToken);
        }

        var prefix = features is null
            ? TripAccountConfigVm.DefaultCodePrefix
            : (await features.GetAccountConfigAsync(caller.AccountId, cancellationToken)).CodePrefix;
        var day = (await (zones ?? UtcAccountTimeZoneResolver.Instance).ResolveAsync(caller.AccountId, cancellationToken))
            .DateOf(trip.PlannedStartAt);
        var head = CodeSequence.Head(prefix, day.ToString("yyMMdd", CultureInfo.InvariantCulture));
        return await writer.CreateTripWithAssignedCodeAsync(trip, caller.AccountId, head, cancellationToken);
    }
}

public sealed class CreateTripValidator : AbstractValidator<CreateTripCommand>
{
    public CreateTripValidator()
        => RuleFor(v => v.Trip).SetValidator(new TripDtoValidator());
}
