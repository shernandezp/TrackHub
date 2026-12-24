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

using TrackHub.TripManagement.Application.TollCatalog.Commands.ImportFromMap;

namespace TrackHub.TripManagement.Application.UnitTests;

[TestFixture]
public class ImportTollStationsFromMapCommandHandlerTests
{
    private Mock<IMapTollPlazaReader> _plazas = null!;
    private Mock<ITollCatalogWriter> _writer = null!;

    [SetUp]
    public void SetUp()
    {
        _plazas = new Mock<IMapTollPlazaReader>();
        _writer = new Mock<ITollCatalogWriter>();
    }

    [Test]
    public async Task Every_plaza_becomes_a_station_and_a_refused_one_is_reported_without_stopping_the_rest()
    {
        TollStationDto[] found = [Plaza("OSM-1"), Plaza("OSM-2"), Plaza("OSM-3")];
        _plazas.Setup(p => p.GetMapTollPlazasAsync(It.IsAny<CancellationToken>())).ReturnsAsync(found);
        _writer
            .Setup(w => w.CreateStationAsync(found[1], It.IsAny<CancellationToken>()))
            .ThrowsAsync(ConflictException.WithCode(TripErrorCodes.DuplicateTollStation));

        var result = await Handler().Handle(new ImportTollStationsFromMapCommand(), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.RowsRead, Is.EqualTo(3));
            Assert.That(result.StationsCreated, Is.EqualTo(2));
            Assert.That(result.StationsUpdated, Is.Zero);
            Assert.That(result.TariffsCreated, Is.Zero);
            Assert.That(result.Errors.Select(e => (e.RowNumber, e.ErrorCode)), Is.EqualTo(new[] { (2, TripErrorCodes.DuplicateTollStation) }));
        });
        _writer.Verify(w => w.CreateStationAsync(It.IsAny<TollStationDto>(), It.IsAny<CancellationToken>()), Times.Exactly(3));
    }

    [Test]
    public async Task No_new_plaza_creates_nothing()
    {
        _plazas.Setup(p => p.GetMapTollPlazasAsync(It.IsAny<CancellationToken>())).ReturnsAsync([]);

        var result = await Handler().Handle(new ImportTollStationsFromMapCommand(), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.RowsRead, Is.Zero);
            Assert.That(result.StationsCreated, Is.Zero);
            Assert.That(result.Errors, Is.Empty);
        });
        _writer.VerifyNoOtherCalls();
    }

    private ImportTollStationsFromMapCommandHandler Handler() => new(_plazas.Object, _writer.Object);

    private static TollStationDto Plaza(string code) => new("Peaje " + code, code, 4.6, -74.1, null, null, "Ruta 45", null, null, null);
}
