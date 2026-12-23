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

using Common.Application.Attributes;
using Common.Domain.Constants;
using TrackHub.Router.Domain.Interfaces.Geocoding;
using TrackHub.Router.Domain.Models;

namespace TrackHub.Router.Application.Geocoding.Queries;

[Authorize(Resource = Resources.Positions, Action = Actions.Read)]
[RateLimiting(PermitLimit = 30, WindowSeconds = 60)]
[PlatformScoped("address search: provider data, identical for every tenant")]
public readonly record struct SearchAddressQuery(string Text, string? CountryCode = null) : IRequest<IReadOnlyList<AddressMatchVm>>;

public class SearchAddressQueryHandler(IAddressSearchService search) : IRequestHandler<SearchAddressQuery, IReadOnlyList<AddressMatchVm>>
{
    public async Task<IReadOnlyList<AddressMatchVm>> Handle(SearchAddressQuery request, CancellationToken cancellationToken)
        => await search.SearchAsync(request.Text, request.CountryCode, cancellationToken);
}

public sealed class SearchAddressValidator : AbstractValidator<SearchAddressQuery>
{
    public SearchAddressValidator()
    {
        RuleFor(x => x.Text).NotEmpty().MinimumLength(3).MaximumLength(200);
        RuleFor(x => x.CountryCode).Length(2).When(x => !string.IsNullOrEmpty(x.CountryCode));
    }
}
