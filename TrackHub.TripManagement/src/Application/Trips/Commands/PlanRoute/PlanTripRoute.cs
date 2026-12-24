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

using Common.Domain.Time;
using System.Text.Json;
using Common.Application.Interfaces;
using Microsoft.Extensions.Logging;
using TrackHub.TripManagement.Application.Common;
using TrackHub.TripManagement.Application.Tolls.Services.Interfaces;
using TrackHub.TripManagement.Domain.Exceptions;

namespace TrackHub.TripManagement.Application.Trips.Commands.PlanRoute;

/// <summary>
/// Plans the trip's route through OpenRouteService and stores the result with its corridor and
/// toll estimate.
/// <para>
/// <b>No routing failure ever reaches this command's caller</b>. An unconfigured
/// provider or a provider outage is persisted as a <c>Failed</c> <see cref="RoutePlanVm"/> carrying
/// an error code and RETURNED — the trip stays fully usable, ETA falls back to the planned
/// schedule, and the dispatcher sees why rather than a stack trace.
/// </para>
/// Rate-limited because each call spends external provider quota.
/// </summary>
[Authorize(Resource = Resources.Trips, Action = Actions.Custom)]
[RequireFeature(FeatureKeys.TripManagement)]
[RateLimiting(PermitLimit = 10, WindowSeconds = 60)]
// Enforcement: the handler derives the caller's own account and passes it to the reader/writer,
// which filters every row on it (TripVisibility is the single visibility resolver).
[AccountScopeEnforcedInHandler]
public readonly record struct PlanTripRouteCommand(Guid TripId, int? CorridorMeters, string? TollVehicleClass) : IRequest<RoutePlanVm>;

public sealed class PlanTripRouteCommandHandler(
    ITripReader reader,
    IRoutePlanWriter routePlanWriter,
    IRoutingProvider routingProvider,
    ITollEstimationService tollEstimationService,
    ITripEventWriter tripEventWriter,
    IAccountFeatureReader accountFeatureReader,
    IUserReader userReader,
    IUser user,
    ILogger<PlanTripRouteCommandHandler> logger,
    // The vehicle profile to route with, and where a plan's legs are kept for the ETA
    IRoutingProfileResolver profiles,
    IRoutePlanLegStore legStore,
    IAccountTimeZoneResolver? zones = null) : IRequestHandler<PlanTripRouteCommand, RoutePlanVm>
{
    private const int DefaultCorridorMeters = 500;
    private const int MinCorridorMeters = 100;
    private const int MaxCorridorMeters = 5000;

    /// <summary>camelCase, matching the <c>AlertEmitter</c> payload precedent so every JSON column
    /// in this module reads the same way to a consumer.</summary>
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private Guid UserId { get; } = TripVisibility.RequireUserId(user);

    public async Task<RoutePlanVm> Handle(PlanTripRouteCommand request, CancellationToken cancellationToken)
    {
        var caller = await userReader.GetUserAsync(UserId, cancellationToken);
        var scopeUserId = TripVisibility.ResolveScopeUserId(user, UserId);
        var detail = await reader.GetTripDetailAsync(request.TripId, caller.AccountId, scopeUserId, cancellationToken);
        var trip = detail.Trip;

        var corridorMeters = Math.Clamp(request.CorridorMeters ?? DefaultCorridorMeters, MinCorridorMeters, MaxCorridorMeters);
        var vehicleClass = request.TollVehicleClass ?? trip.TollVehicleClass;

        if (!routingProvider.IsConfigured)
        {
            return await FailAsync(
                request.TripId, caller.AccountId, corridorMeters,
                TripErrorCodes.RoutingNotConfigured,
                "No routing provider is configured for this deployment.",
                cancellationToken);
        }

        var waypoints = BuildWaypoints(trip, detail.Stops);
        // Routed as the trip's vehicle
        var profile = await profiles.ResolveAsync(caller.AccountId, trip.TransporterId, cancellationToken);

        RouteResultVm route;
        try
        {
            route = await routingProvider.GetRouteAsync(waypoints, profile, cancellationToken);
        }
        catch (RoutingUnavailableException ex)
        {
            logger.LogWarning(ex, "Routing provider unavailable while planning trip {TripId}; recording a Failed plan", request.TripId);
            return await FailAsync(request.TripId, caller.AccountId, corridorMeters, ex.ErrorCode, ex.Message, cancellationToken);
        }

        var estimate = await EstimateTollsAsync(caller.AccountId, trip, route, vehicleClass, cancellationToken);

        // The per-leg breakdown and the ordered waypoints are part of what route planning returns;
        // the provider already parses them.
        var plan = await routePlanWriter.SaveReadyPlanAsync(
            request.TripId,
            caller.AccountId,
            routingProvider.Name,
            route.Geometry,
            corridorMeters,
            route.DistanceMeters,
            route.DurationSeconds,
            JsonSerializer.Serialize(waypoints, JsonOptions),
            JsonSerializer.Serialize(route.Legs, JsonOptions),
            estimate,
            cancellationToken);

        await tripEventWriter.AppendAsync(
            caller.AccountId, request.TripId, null, TripEventTypes.TripRoutePlanned,
            plan.ComputedAt, TripEventSources.Portal, null,
            $"trip-plan:{plan.RoutePlanId:N}", cancellationToken);

        // The ETA reads these; without them it asks the provider
        await SaveLegsAsync(plan, caller.AccountId, detail.Stops, route, cancellationToken);

        return plan;
    }

    // Leg i ends at the i-th stop by sequence, the order BuildWaypoints uses
    private async Task SaveLegsAsync(
        RoutePlanVm plan, Guid accountId, IReadOnlyCollection<TripStopVm> stops, RouteResultVm route, CancellationToken cancellationToken)
    {
        if (plan.Status != RoutePlanStatuses.Ready || stops.Count == 0 || route.LegPaths.Count != stops.Count)
        {
            return;
        }

        try
        {
            var ordered = stops.OrderBy(s => s.Sequence).ToArray();
            var legs = route.LegPaths.OrderBy(p => p.Index).Select((path, position) =>
            {
                var leg = route.Legs.First(l => l.Index == path.Index);
                return new RoutePlanLegDto(path.Index, ordered[position].TripStopId, leg.DistanceMeters, leg.DurationSeconds, path.Points);
            }).ToArray();

            await legStore.SaveAsync(plan.TripId, plan.RoutePlanId, accountId, legs, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Could not store the route legs of trip {TripId}; its ETA will ask the routing provider", plan.TripId);
        }
    }

    /// <summary>
    /// Toll estimation is a best-effort enrichment of a plan, never a precondition for having one.
    /// It reads account config and runs an <c>ST_DWithin</c> match over the toll catalog, so a
    /// PostGIS hiccup or a catalog read failure degrades to a plan saved with
    /// <c>TollStatus = NotComputed</c> rather than losing the plan: no estimate, and the status says so
    /// rather than implying a zero.
    /// </summary>
    private async Task<TollEstimateVm> EstimateTollsAsync(
        Guid accountId, TripVm trip, RouteResultVm route, string? vehicleClass, CancellationToken cancellationToken)
    {
        try
        {
            var config = await accountFeatureReader.GetAccountConfigAsync(accountId, cancellationToken);
            return await tollEstimationService.EstimateAsync(
                route.Geometry,
                vehicleClass,
                (await (zones ?? UtcAccountTimeZoneResolver.Instance).ResolveAsync(trip.AccountId, cancellationToken)).DateOf(trip.PlannedStartAt),
                config.TollMatchToleranceMeters,
                cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Toll estimation failed while planning trip {TripId}; saving the plan without an estimate", trip.TripId);
            return new TollEstimateVm(vehicleClass ?? string.Empty, null, null, TollStatuses.NotComputed, []);
        }
    }

    private async Task<RoutePlanVm> FailAsync(
        Guid tripId, Guid accountId, int corridorMeters, string errorCode, string errorMessage, CancellationToken cancellationToken)
    {
        var plan = await routePlanWriter.SaveFailedPlanAsync(
            tripId, accountId, routingProvider.Name, corridorMeters, errorCode, errorMessage, cancellationToken);

        await tripEventWriter.AppendAsync(
            accountId, tripId, null, TripEventTypes.TripRoutePlanFailed,
            plan.ComputedAt, TripEventSources.Portal, $$"""{"errorCode":"{{errorCode}}"}""",
            $"trip-plan-failed:{plan.RoutePlanId:N}", cancellationToken);

        return plan;
    }

    private static List<CoordinateVm> BuildWaypoints(TripVm trip, IReadOnlyCollection<TripStopVm> stops)
    {
        var waypoints = new List<CoordinateVm>(stops.Count + 1)
        {
            new(trip.OriginLatitude, trip.OriginLongitude),
        };

        foreach (var stop in stops.OrderBy(s => s.Sequence))
            waypoints.Add(new CoordinateVm(stop.Latitude, stop.Longitude));

        return waypoints;
    }
}

public sealed class PlanTripRouteValidator : AbstractValidator<PlanTripRouteCommand>
{
    public PlanTripRouteValidator()
    {
        RuleFor(v => v.TripId).NotEmpty();
        RuleFor(v => v.CorridorMeters).InclusiveBetween(100, 5000).When(v => v.CorridorMeters.HasValue);
        RuleFor(v => v.TollVehicleClass).MaximumLength(20);
    }
}
