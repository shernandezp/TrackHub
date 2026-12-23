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

namespace TrackHub.TripManagement.Infrastructure.TripDB.Readers;

// A booth node is one lane; the booths within about 220 m of each other are one plaza.
public sealed class MapTollPlazaReader(ApplicationDbContext context) : IMapTollPlazaReader
{
    public async Task<IReadOnlyCollection<TollStationDto>> GetMapTollPlazasAsync(CancellationToken cancellationToken)
    {
        var plazas = await context.Database
            .SqlQuery<Plaza>($"""
                WITH booth AS (
                    SELECT b.id, b.name, b.geom, ST_ClusterDBSCAN(b.geom, eps := 0.002, minpoints := 1) OVER () AS cluster
                      FROM road.tollbooth b),
                plaza AS (
                    SELECT 'OSM-' || min(id) AS code, min(id) AS firstbooth, ST_Centroid(ST_Collect(geom)) AS point,
                           mode() WITHIN GROUP (ORDER BY name) AS name
                      FROM booth
                     GROUP BY cluster)
                SELECT p.code AS "Code",
                       left(coalesce(p.name, r.name, round(ST_Y(p.point)::numeric, 4) || ', ' || round(ST_X(p.point)::numeric, 4)), 200) AS "Name",
                       left(r.name, 200) AS "RoadName",
                       ST_Y(p.point) AS "Latitude",
                       ST_X(p.point) AS "Longitude"
                  FROM plaza p
                  LEFT JOIN LATERAL (
                      SELECT s.name
                        FROM road.segment s
                       WHERE s.name IS NOT NULL AND ST_DWithin(s.geom, p.point, 0.002)
                         AND ST_DWithin(s.geom::geography, p.point::geography, 100)
                       ORDER BY ST_Distance(s.geom::geography, p.point::geography)
                       LIMIT 1) r ON true
                 WHERE NOT EXISTS (
                      SELECT 1 FROM trip.toll_stations t
                       WHERE t.code = p.code OR ST_DWithin(t.point::geography, p.point::geography, 200))
                 ORDER BY p.firstbooth
                """)
            .ToListAsync(cancellationToken);

        return [.. plazas.Select(p => new TollStationDto(p.Name, p.Code, p.Latitude, p.Longitude, null, null, p.RoadName, null, null, null))];
    }

    private sealed class Plaza
    {
        public string Code { get; set; } = string.Empty;

        public string Name { get; set; } = string.Empty;

        public string? RoadName { get; set; }

        public double Latitude { get; set; }

        public double Longitude { get; set; }
    }
}
