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

namespace TrackHub.TripManagement.Application.TollCatalog.Commands.ImportFromMap;

/// <summary>
/// Adds the toll plazas found in the road data as stations without tariffs. Each one goes through the audited
/// station writer, and a plaza the catalog already holds, by code or by position, is left as it is.
/// </summary>
[Authorize(Resource = Resources.TollCatalog, Action = Actions.Write)]
[PlatformScoped("SVD-12 toll catalog: stations, tariffs and vehicle classes are platform-owned reference data administered by the platform operator; no tenant owns a row.")]
public readonly record struct ImportTollStationsFromMapCommand : IRequest<TollCatalogImportResultVm>;

public sealed class ImportTollStationsFromMapCommandHandler(IMapTollPlazaReader plazas, ITollCatalogWriter writer)
    : IRequestHandler<ImportTollStationsFromMapCommand, TollCatalogImportResultVm>
{
    public async Task<TollCatalogImportResultVm> Handle(ImportTollStationsFromMapCommand request, CancellationToken cancellationToken)
    {
        var found = await plazas.GetMapTollPlazasAsync(cancellationToken);
        var created = 0;
        var position = 0;
        var errors = new List<TollCatalogImportErrorVm>();

        foreach (var plaza in found)
        {
            position++;
            try
            {
                await writer.CreateStationAsync(plaza, cancellationToken);
                created++;
            }
            catch (ConflictException exception) when (exception.Code == TripErrorCodes.DuplicateTollStation)
            {
                errors.Add(new TollCatalogImportErrorVm(position, exception.Code, $"{plaza.Name} ({plaza.Code}) is already in the catalog."));
            }
        }

        return new TollCatalogImportResultVm(found.Count, created, 0, 0, errors);
    }
}
