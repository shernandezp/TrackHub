-- Builds the road tables from the road_stage tables in a side schema, then swaps them in.
DROP SCHEMA IF EXISTS road_load CASCADE;
CREATE SCHEMA road_load;

CREATE TABLE road_load.base AS
SELECT s.id, s.wayid, s.source, s.target, s.class, left(s.name, 200) AS name, s.oneway, s.closed, s.nohgv, s.nobus, s.nomotorcycle,
       s.toll, s.flat, s.midsecs, s.sourcesecs, s.targetsecs, g.geom, ST_Length(g.geom::geography) AS lengthm,
       CASE s.class WHEN 'motorway' THEN 0 WHEN 'trunk' THEN 0 WHEN 'primary' THEN 1 WHEN 'secondary' THEN 2 WHEN 'tertiary' THEN 3
                    WHEN 'unclassified' THEN 4 WHEN 'residential' THEN 5 WHEN 'pedestrian' THEN 7 ELSE 6 END::smallint AS rank,
       least(
           CASE WHEN s.maxspeed > 0 THEN s.maxspeed * 0.8
                WHEN s.link THEN CASE s.class WHEN 'motorway' THEN 45 WHEN 'trunk' THEN 40 WHEN 'primary' THEN 30
                                              WHEN 'secondary' THEN 25 WHEN 'tertiary' THEN 20 ELSE 15 END
                ELSE CASE s.class WHEN 'motorway' THEN 90 WHEN 'trunk' THEN 85 WHEN 'primary' THEN 65 WHEN 'secondary' THEN 55
                                  WHEN 'tertiary' THEN 40 WHEN 'unclassified' THEN 25 WHEN 'residential' THEN 25
                                  WHEN 'living_street' THEN 10 WHEN 'pedestrian' THEN 5 ELSE 15 END END,
           CASE WHEN s.surface IN ('cement', 'compacted', 'fine_gravel') THEN 80
                WHEN s.surface IN ('paving_stones', 'metal', 'bricks') THEN 60
                WHEN s.surface IN ('grass', 'wood', 'sett', 'grass_paver', 'gravel', 'unpaved', 'ground', 'dirt', 'pebblestone', 'tartan') THEN 40
                WHEN s.surface IN ('cobblestone', 'clay') THEN 30
                WHEN s.surface IN ('earth', 'stone', 'rocky', 'sand') THEN 20
                WHEN s.surface = 'laterite' THEN 15
                WHEN s.surface = 'mud' THEN 10 END)::float8 AS kmh
FROM road_stage.segment s
CROSS JOIN LATERAL (SELECT ST_RemoveRepeatedPoints(ST_GeomFromWKB(s.geom, 4326)) AS geom) g
WHERE ST_Length(g.geom::geography) > 0;

-- A vertex without a measurable radius must stay uncapped: GREATEST ignores NULL and would make it a 20 km/h curve.
CREATE TABLE road_load.curve AS
WITH point AS (
    SELECT b.id, b.kmh AS v, b.lengthm, (d).path[1] AS i,
           (ST_X((d).geom) - ST_X(o.origin)) * 111320 * cos(radians(ST_Y(o.origin))) AS x,
           (ST_Y((d).geom) - ST_Y(o.origin)) * 110540 AS y
    FROM road_load.base b
    CROSS JOIN LATERAL (SELECT ST_StartPoint(b.geom) AS origin) o
    CROSS JOIN LATERAL ST_DumpPoints(ST_Simplify(b.geom, 0.000015)) d
    WHERE b.rank <= 3),
neighbour AS (
    SELECT id, v, lengthm, i, x, y, lag(x) OVER w AS px, lag(y) OVER w AS py, lead(x) OVER w AS nx, lead(y) OVER w AS ny
    FROM point WINDOW w AS (PARTITION BY id ORDER BY i)),
vertex AS (
    SELECT id, v, lengthm, i, x, y, nx, ny,
           CASE WHEN px IS NULL OR nx IS NULL OR (x - px) ^ 2 + (y - py) ^ 2 < 64 OR (nx - x) ^ 2 + (ny - y) ^ 2 < 64 THEN NULL
                ELSE sqrt((x - px) ^ 2 + (y - py) ^ 2) * sqrt((nx - x) ^ 2 + (ny - y) ^ 2) * sqrt((nx - px) ^ 2 + (ny - py) ^ 2)
                     / nullif(2 * abs((x - px) * (ny - py) - (y - py) * (nx - px)), 0) END AS radius
    FROM neighbour),
side AS (
    SELECT id, v, lengthm, sqrt((nx - x) ^ 2 + (ny - y) ^ 2) AS len, radius AS r0,
           lead(radius) OVER (PARTITION BY id ORDER BY i) AS r1, nx
    FROM vertex)
SELECT id,
       sum(least(len / 2, 50) / (CASE WHEN r0 IS NULL THEN v ELSE least(v, greatest(20, 3.6 * sqrt(1.5 * r0))) END / 3.6)
         + least(len / 2, 50) / (CASE WHEN r1 IS NULL THEN v ELSE least(v, greatest(20, 3.6 * sqrt(1.5 * r1))) END / 3.6)
         + greatest(len - 100, 0) / (v / 3.6)) * max(lengthm) / nullif(sum(len), 0) AS seconds
FROM side
WHERE nx IS NOT NULL
GROUP BY id;

CREATE TABLE road_load.climb AS
WITH sample AS (
    SELECT id, k, CASE WHEN meters > -1000 THEN meters END AS meters FROM road_stage.elevation),
run AS (
    SELECT id, k, meters, count(meters) OVER (PARTITION BY id ORDER BY k) AS run FROM sample),
filled AS (
    SELECT id, k, coalesce(max(meters) OVER (PARTITION BY id, run), min(meters) FILTER (WHERE run = 1) OVER (PARTITION BY id)) AS meters
    FROM run),
step AS (
    SELECT id, k, meters, lag(meters) OVER (PARTITION BY id ORDER BY k) AS previous FROM filled)
SELECT id, sum(abs(meters - previous)) AS total,
       abs((array_agg(meters ORDER BY k DESC))[1] - (array_agg(meters ORDER BY k))[1]) AS ends
FROM step
GROUP BY id;

-- Kilometres of street (secondary to residential) per km2 in the nine 0.005-degree cells around a segment.
CREATE TABLE road_load.cell AS
SELECT floor((ST_X(ST_StartPoint(geom)) + ST_X(ST_EndPoint(geom))) / 2 / 0.005)::integer AS cx,
       floor((ST_Y(ST_StartPoint(geom)) + ST_Y(ST_EndPoint(geom))) / 2 / 0.005)::integer AS cy,
       sum(lengthm) AS meters
FROM road_load.base
WHERE rank BETWEEN 2 AND 5
GROUP BY 1, 2;
ALTER TABLE road_load.cell ADD PRIMARY KEY (cx, cy);

CREATE TABLE road_load.density AS
SELECT b.id,
       (SELECT coalesce(sum(c.meters), 0) FROM road_load.cell c
        WHERE c.cx BETWEEN floor(m.x / 0.005)::integer - 1 AND floor(m.x / 0.005)::integer + 1
          AND c.cy BETWEEN floor(m.y / 0.005)::integer - 1 AND floor(m.y / 0.005)::integer + 1)
       / 1000 / ((0.015 * 111.32) ^ 2 * cos(radians(m.y))) AS streets
FROM road_load.base b
CROSS JOIN LATERAL (SELECT (ST_X(ST_StartPoint(b.geom)) + ST_X(ST_EndPoint(b.geom))) / 2 AS x,
                           (ST_Y(ST_StartPoint(b.geom)) + ST_Y(ST_EndPoint(b.geom))) / 2 AS y) m;
ALTER TABLE road_load.density ADD PRIMARY KEY (id);

-- Two rules measured on 84,000 km of fleet tracks. Driving slows with the street density around the road, for every
-- vehicle (town). A truck holds 60 km/h on an open trunk road, not the car speed; 85 on a motorway is openrouteservice's
-- figure, unmeasured. A truck rule that reached buses made their times 11% too long.
CREATE TABLE road_load.timed AS
SELECT b.id, b.wayid, b.source, b.target, b.class, b.rank, b.name, b.lengthm, b.nohgv, b.nobus, b.nomotorcycle, b.toll, b.geom,
       CASE WHEN b.rank = 7 OR b.closed OR b.oneway = -1 THEN -1 ELSE (l.light + b.midsecs + b.targetsecs) * t.town END AS lightfwd,
       CASE WHEN b.rank = 7 OR b.closed OR b.oneway = 1 THEN -1 ELSE (l.light + b.midsecs + b.sourcesecs) * t.town END AS lightrev,
       CASE WHEN b.rank = 7 OR b.closed OR b.oneway = -1 THEN -1 ELSE (h.heavy + b.midsecs + b.targetsecs) * t.town END AS heavyfwd,
       CASE WHEN b.rank = 7 OR b.closed OR b.oneway = 1 THEN -1 ELSE (h.heavy + b.midsecs + b.sourcesecs) * t.town END AS heavyrev,
       CASE WHEN b.rank = 7 OR b.closed OR b.oneway = -1 THEN -1 ELSE greatest(h.heavy + b.midsecs + b.targetsecs, t.truck) * t.town END AS truckfwd,
       CASE WHEN b.rank = 7 OR b.closed OR b.oneway = 1 THEN -1 ELSE greatest(h.heavy + b.midsecs + b.sourcesecs, t.truck) * t.town END AS truckrev
FROM road_load.base b
JOIN road_load.density d ON d.id = b.id
LEFT JOIN road_load.curve c ON c.id = b.id
LEFT JOIN road_load.climb g ON g.id = b.id
CROSS JOIN LATERAL (SELECT 0.9417 + 0.0569 * d.streets AS town,
                           b.lengthm * 3.6 / CASE b.class WHEN 'motorway' THEN 85 WHEN 'trunk' THEN 60 END AS truck) t
CROSS JOIN LATERAL (SELECT coalesce(c.seconds, b.lengthm / (b.kmh / 3.6)) AS light) l
CROSS JOIN LATERAL (SELECT CASE WHEN b.flat THEN g.ends ELSE g.total END AS meters) u
CROSS JOIN LATERAL (SELECT CASE WHEN u.meters IS NOT NULL THEN least(u.meters / b.lengthm, 0.12) END AS grade) s
CROSS JOIN LATERAL (
    SELECT CASE WHEN s.grade IS NULL THEN l.light
                ELSE greatest(l.light, b.lengthm / (least(b.kmh, 3.6 * 7 / (9.81 * (s.grade + 0.01))) / 3.6)) END AS heavy) h;

CREATE INDEX ON road_load.timed (source);
CREATE INDEX ON road_load.timed (target);
ANALYZE road_load.timed;

CREATE FUNCTION road_load.network(p_ban text)
 RETURNS TABLE(id bigint, number integer)
 LANGUAGE plpgsql
AS $function$
BEGIN
    DROP TABLE IF EXISTS network_node;
    EXECUTE format(
        $query$
        CREATE TEMP TABLE network_node AS
        SELECT node, component
        FROM pgr_strongComponents(
            'SELECT id, source, target, lightfwd::float8 AS cost, lightrev::float8 AS reverse_cost FROM road_load.timed
             WHERE (lightfwd >= 0 OR lightrev >= 0) AND NOT %1$s')
        $query$, p_ban);
    ANALYZE network_node;

    RETURN QUERY EXECUTE format(
        $query$
        WITH member AS MATERIALIZED (
            SELECT t.id, a.component
            FROM road_load.timed t
            JOIN network_node a ON a.node = t.source
            JOIN network_node b ON b.node = t.target
            WHERE a.component = b.component AND (t.lightfwd >= 0 OR t.lightrev >= 0) AND NOT %1$s),
        large AS (
            SELECT component, row_number() OVER (ORDER BY count(*) DESC, component)::integer AS number
            FROM member GROUP BY component HAVING count(*) >= 100)
        SELECT m.id, l.number FROM member m JOIN large l USING (component)
        $query$, p_ban);
END;
$function$;

CREATE TABLE road_load.routable AS SELECT id, number FROM road_load.network('false');
CREATE TABLE road_load.routablebus AS SELECT id, number FROM road_load.network('nobus');
CREATE TABLE road_load.routablemotorcycle AS SELECT id, number FROM road_load.network('nomotorcycle');

CREATE TABLE road_load.junction AS
SELECT node
FROM (SELECT t.source AS node FROM road_load.routable r JOIN road_load.timed t USING (id)
      UNION ALL
      SELECT t.target FROM road_load.routable r JOIN road_load.timed t USING (id)) e
GROUP BY node
HAVING count(*) >= 3;
CREATE INDEX ON road_load.junction (node);

-- Stored main roads first and in spatial order: a route reads a corridor of main roads, and with the rows
-- scattered over the table the same search took twice as long.
CREATE TABLE road_load.segment (LIKE road.segment);

INSERT INTO road_load.segment
SELECT t.id, t.wayid, t.source, t.target, t.class, t.rank, t.name, t.lengthm, t.lightfwd, t.lightrev, t.heavyfwd, t.heavyrev,
       t.truckfwd, t.truckrev, t.nohgv, t.nobus, t.nomotorcycle, t.toll, sj.node IS NOT NULL, tj.node IS NOT NULL,
       degrees(ST_Azimuth(ST_PointN(t.geom, 1), ST_PointN(t.geom, 2))),
       degrees(ST_Azimuth(ST_PointN(t.geom, -2), ST_PointN(t.geom, -1))),
       coalesce(r.number, 0), coalesce(b.number, 0), coalesce(m.number, 0),
       ST_X(ST_StartPoint(t.geom)), ST_Y(ST_StartPoint(t.geom)), ST_X(ST_EndPoint(t.geom)), ST_Y(ST_EndPoint(t.geom)), t.geom
FROM road_load.timed t
LEFT JOIN road_load.routable r ON r.id = t.id
LEFT JOIN road_load.routablebus b ON b.id = t.id
LEFT JOIN road_load.routablemotorcycle m ON m.id = t.id
LEFT JOIN road_load.junction sj ON sj.node = t.source
LEFT JOIN road_load.junction tj ON tj.node = t.target
ORDER BY t.rank > 3, t.geom;

CREATE TABLE road_load.touch AS
SELECT r.id AS relation, t.id AS segment, t.wayid FROM road_stage.restriction r JOIN road_load.timed t ON t.source = r.vianode
UNION
SELECT r.id, t.id, t.wayid FROM road_stage.restriction r JOIN road_load.timed t ON t.target = r.vianode;
CREATE INDEX ON road_load.touch (relation);

CREATE TABLE road_load.turnrestriction (LIKE road.turnrestriction);

INSERT INTO road_load.turnrestriction
SELECT row_number() OVER (), p.fromsegment, p.tosegment
FROM (
    SELECT f.segment AS fromsegment, o.segment AS tosegment
    FROM road_stage.restriction r
    JOIN road_load.touch f ON f.relation = r.id AND f.wayid = r.fromway
    JOIN road_load.touch o ON o.relation = r.id AND o.wayid = r.toway
    WHERE r.restriction LIKE 'no\_%' AND f.segment <> o.segment
    UNION
    SELECT f.segment, o.segment
    FROM road_stage.restriction r
    JOIN road_load.touch f ON f.relation = r.id AND f.wayid = r.fromway
    JOIN road_load.touch o ON o.relation = r.id AND o.wayid <> r.toway AND o.segment <> f.segment
    WHERE r.restriction LIKE 'only\_%') p;

CREATE TABLE road_load.tollbooth (LIKE road.tollbooth);

INSERT INTO road_load.tollbooth
SELECT id, left(name, 200), ST_SetSRID(ST_MakePoint(lon, lat), 4326) FROM road_stage.tollbooth;

DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM road_load.segment WHERE component > 0) THEN
        RAISE EXCEPTION 'The road build produced no routable segment; the current data was kept.';
    END IF;
END $$;

ALTER TABLE road_load.segment ADD PRIMARY KEY (id);
CREATE INDEX segment_routable_idx ON road_load.segment USING gist (geom) WHERE component > 0;
CREATE INDEX segment_main_idx ON road_load.segment USING gist (geom) WHERE component > 0 AND rank <= 3;
CREATE INDEX segment_named_idx ON road_load.segment USING gist (geom) WHERE name IS NOT NULL;
ALTER TABLE road_load.turnrestriction ADD PRIMARY KEY (id);
CREATE INDEX turnrestriction_pair_idx ON road_load.turnrestriction (fromsegment, tosegment);
ALTER TABLE road_load.tollbooth ADD PRIMARY KEY (id);
CREATE INDEX tollbooth_geom_idx ON road_load.tollbooth USING gist (geom);

ANALYZE road_load.segment, road_load.turnrestriction, road_load.tollbooth;

BEGIN;
DROP TABLE road.segment, road.turnrestriction, road.tollbooth;
ALTER TABLE road_load.segment SET SCHEMA road;
ALTER TABLE road_load.turnrestriction SET SCHEMA road;
ALTER TABLE road_load.tollbooth SET SCHEMA road;
DELETE FROM road.region;
INSERT INTO road.region SELECT code, segments, now() FROM road_stage.region;
COMMIT;

DROP SCHEMA road_load CASCADE;
DROP SCHEMA road_stage CASCADE;
