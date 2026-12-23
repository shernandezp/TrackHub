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

using Common.Testing;
using Microsoft.EntityFrameworkCore;
using NetTopologySuite.Geometries;
using TrackHub.TripManagement.Infrastructure.TripDB.Entities;
using TrackHub.TripManagement.Infrastructure.TripDB.Readers;

namespace Infrastructure.UnitTests;

// Booths 1 and 2 stand 50 m apart and booth 3 a kilometre east of them, beside a road named Ruta 45.
[TestFixture]
public class MapTollPlazaReaderTests
{
    private ThrowawayDatabase _database = null!;

    [SetUp]
    public async Task SetUp()
    {
        _database = await TripDatabase.CreateAsync();
        await using var context = TripDatabase.Context(_database);
        await context.Database.ExecuteSqlRawAsync(await File.ReadAllTextAsync(TripDatabase.RoadSchemaScript()));
        await context.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO road.tollbooth VALUES
                (1, 'Peaje Andes', ST_SetSRID(ST_MakePoint(-74.10000, 4.60000), 4326)),
                (2, 'Peaje Andes', ST_SetSRID(ST_MakePoint(-74.10000, 4.60045), 4326)),
                (3, NULL, ST_SetSRID(ST_MakePoint(-74.09095, 4.60000), 4326));
            INSERT INTO road.segment
            SELECT 1, 1, 1, 2, 'trunk', 0, 'Ruta 45', 500, 20, 20, 20, 20, 20, 20, false, false, false, true, false, false, 90, 90, 1, 1, 1,
                   -74.0932, 4.6001, -74.0887, 4.6001,
                   ST_SetSRID(ST_MakeLine(ST_MakePoint(-74.0932, 4.6001), ST_MakePoint(-74.0887, 4.6001)), 4326);
            """);
    }

    [TearDown]
    public async Task TearDown()
    {
        if (_database is not null)
        {
            await _database.DisposeAsync();
        }
    }

    [Test]
    public async Task Booths_close_together_are_one_plaza_named_after_them_or_after_the_road()
    {
        await using var context = TripDatabase.Context(_database);

        var plazas = (await new MapTollPlazaReader(context).GetMapTollPlazasAsync(CancellationToken.None)).ToArray();

        Assert.That(plazas, Has.Length.EqualTo(2));
        Assert.Multiple(() =>
        {
            Assert.That(plazas[0].Code, Is.EqualTo("OSM-1"));
            Assert.That(plazas[0].Name, Is.EqualTo("Peaje Andes"));
            Assert.That(plazas[0].RoadName, Is.Null);
            Assert.That(plazas[0].Latitude, Is.EqualTo(4.600225).Within(1e-6));
            Assert.That(plazas[1].Code, Is.EqualTo("OSM-3"));
            Assert.That(plazas[1].Name, Is.EqualTo("Ruta 45"));
            Assert.That(plazas[1].RoadName, Is.EqualTo("Ruta 45"));
            Assert.That(plazas.Select(p => p.Country), Is.All.Null);
        });
    }

    [Test]
    public async Task A_plaza_the_catalog_already_holds_by_position_or_by_code_is_left_out()
    {
        await using var context = TripDatabase.Context(_database);
        context.TollStations.Add(new TollStation { Name = "Andes", Point = new Point(-74.10000, 4.60112) { SRID = 4326 }, Active = false });
        context.TollStations.Add(new TollStation { Name = "Elsewhere", Code = "OSM-3", Point = new Point(-75.5, 6.2) { SRID = 4326 } });
        await context.SaveChangesAsync();

        var plazas = await new MapTollPlazaReader(context).GetMapTollPlazasAsync(CancellationToken.None);

        Assert.That(plazas, Is.Empty);
    }

    [Test]
    public async Task A_plaza_without_a_name_or_a_road_is_named_by_its_position()
    {
        await using var context = TripDatabase.Context(_database);
        await context.Database.ExecuteSqlRawAsync("DELETE FROM road.segment; DELETE FROM road.tollbooth WHERE id < 3;");

        var plazas = await new MapTollPlazaReader(context).GetMapTollPlazasAsync(CancellationToken.None);

        Assert.That(plazas.Single().Name, Is.EqualTo("4.6000, -74.0910"));
    }
}
