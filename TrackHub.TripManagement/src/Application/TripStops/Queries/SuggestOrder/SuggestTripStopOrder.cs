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

using Common.Application.Interfaces;
using TrackHub.TripManagement.Application.Common;
using TrackHub.TripManagement.Domain.Exceptions;
using TrackHub.TripManagement.Domain.Routing;

namespace TrackHub.TripManagement.Application.TripStops.Queries.SuggestOrder;

/// <summary>
/// The order of the trip's pending stops with the least driving time. It changes nothing: the caller applies it
/// with the reorder command. Rate-limited because each call computes a travel-time matrix.
/// </summary>
[Authorize(Resource = Resources.Trips, Action = Actions.Read)]
[RequireFeature(FeatureKeys.TripManagement)]
[RateLimiting(PermitLimit = 10, WindowSeconds = 60)]
// Enforcement: the handler derives the caller's own account and passes it to the reader,
// which filters every row on it (TripVisibility is the single visibility resolver).
[AccountScopeEnforcedInHandler]
public readonly record struct SuggestTripStopOrderQuery(Guid TripId, bool KeepLastStop = true) : IRequest<StopOrderSuggestionVm>;

public sealed class SuggestTripStopOrderQueryHandler(
    ITripReader reader,
    IRoutingProfileResolver profiles,
    IUserReader userReader,
    IUser user,
    IRouteMatrixProvider? matrix = null) : IRequestHandler<SuggestTripStopOrderQuery, StopOrderSuggestionVm>
{
    private Guid UserId { get; } = TripVisibility.RequireUserId(user);

    public async Task<StopOrderSuggestionVm> Handle(SuggestTripStopOrderQuery request, CancellationToken cancellationToken)
    {
        var caller = await userReader.GetUserAsync(UserId, cancellationToken);
        var detail = await reader.GetTripDetailAsync(
            request.TripId, caller.AccountId, TripVisibility.ResolveScopeUserId(user, UserId), cancellationToken);

        if (matrix is null)
            throw TripValidationFailure.Create(nameof(SuggestTripStopOrderQuery.TripId), TripErrorCodes.StopOrderUnavailable);

        if (TripStatuses.IsTerminal(detail.Trip.Status))
            throw TripValidationFailure.Create(nameof(SuggestTripStopOrderQuery.TripId), TripErrorCodes.TripAlreadyTerminal);

        var stops = detail.Stops.OrderBy(s => s.Sequence).ToArray();
        var pending = stops.Where(s => s.Status == TripStopStatuses.Pending).ToArray();
        var windowsIgnored = pending.Any(s => s.PlannedArrivalFrom is not null || s.PlannedArrivalTo is not null);

        if (pending.Length < (request.KeepLastStop ? 3 : 2))
            return new StopOrderSuggestionVm([.. stops.Select(s => s.TripStopId)], 0, 0, false, windowsIgnored);

        var start = pending.Length == stops.Length
            ? new CoordinateVm(detail.Trip.OriginLatitude, detail.Trip.OriginLongitude)
            : stops.Where(s => s.Status != TripStopStatuses.Pending).Select(s => new CoordinateVm(s.Latitude, s.Longitude)).Last();

        double[,] seconds;
        try
        {
            seconds = await matrix.GetMatrixAsync(
                [start, .. pending.Select(s => new CoordinateVm(s.Latitude, s.Longitude))],
                await profiles.ResolveAsync(caller.AccountId, detail.Trip.TransporterId, cancellationToken),
                cancellationToken);
        }
        catch (RoutingUnavailableException exception)
        {
            throw TripValidationFailure.Create(nameof(SuggestTripStopOrderQuery.TripId), exception.ErrorCode);
        }

        var order = StopOrderPlanner.Plan(seconds, request.KeepLastStop);
        var suggested = new Queue<Guid>(order.Skip(1).Select(point => pending[point - 1].TripStopId));

        return new StopOrderSuggestionVm(
            [.. stops.Select(s => s.Status == TripStopStatuses.Pending ? suggested.Dequeue() : s.TripStopId)],
            (int)Math.Round(StopOrderPlanner.TotalSeconds(seconds, [.. Enumerable.Range(0, order.Length)])),
            (int)Math.Round(StopOrderPlanner.TotalSeconds(seconds, order)),
            !order.SequenceEqual(Enumerable.Range(0, order.Length)),
            windowsIgnored);
    }
}

public sealed class SuggestTripStopOrderValidator : AbstractValidator<SuggestTripStopOrderQuery>
{
    public SuggestTripStopOrderValidator()
        => RuleFor(v => v.TripId).NotEmpty();
}
