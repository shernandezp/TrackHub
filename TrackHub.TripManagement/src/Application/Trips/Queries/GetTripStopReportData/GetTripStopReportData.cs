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
using Common.Application.Paging;
using TrackHub.TripManagement.Application.Common;

namespace TrackHub.TripManagement.Application.Trips.Queries.GetTripStopReportData;

/// <summary>
/// Stop-level export feed behind <c>trip-detail</c> and <c>trip-stop-dwell</c>. Delivery outcomes
/// arrive pre-bucketed (delivered / rejected / partial) because a report cannot re-expand rows it
/// was never given.
/// </summary>
[Authorize(Resource = Resources.Trips, Action = Actions.Export, PrincipalTypes = "User,ServiceClient")]
[RequireFeature(FeatureKeys.TripManagement)]
// Enforcement: the feed filters on AccountId and the report scope; the other keys only narrow.
[AccountScopeEnforcedInHandler]
public readonly record struct GetTripStopReportDataQuery(
    Guid AccountId,
    DateTimeOffset From,
    DateTimeOffset To,
    Guid? TransporterId,
    Guid? StaffId,
    int? Skip,
    int? Take) : IRequest<TripStopReportPageVm>;

public sealed class GetTripStopReportDataQueryHandler(
    ITripReader reader,
    IUserReader userReader,
    IUser user) : IRequestHandler<GetTripStopReportDataQuery, TripStopReportPageVm>
{
    public async Task<TripStopReportPageVm> Handle(GetTripStopReportDataQuery request, CancellationToken cancellationToken)
    {
        var scopeUserId = await TripVisibility.ResolveReportScopeAsync(user, userReader, request.AccountId, cancellationToken);
        var (skip, take) = PageRequest.ClampReportFeed(request.Skip, request.Take);

        return await reader.GetTripStopReportRowsAsync(
            request.AccountId, scopeUserId, request.From, request.To,
            request.TransporterId, request.StaffId, skip, take, cancellationToken);
    }
}

public sealed class GetTripStopReportDataValidator : AbstractValidator<GetTripStopReportDataQuery>
{
    public GetTripStopReportDataValidator()
    {
        RuleFor(v => v.AccountId).NotEmpty();
        RuleFor(v => v.To).GreaterThanOrEqualTo(v => v.From);
        RuleFor(v => v.Skip).GreaterThanOrEqualTo(0).When(v => v.Skip.HasValue);
        RuleFor(v => v.Take).InclusiveBetween(1, ReportFeeds.PageSize).When(v => v.Take.HasValue);
    }
}
