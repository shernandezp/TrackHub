#!/bin/bash
# import-roads.sh            build the road data when the loaded regions are not the configured ones
# import-roads.sh --refresh  rebuild from fresh downloads; routing and address lookups use the old data until the swap
# Sources: Geofabrik OpenStreetMap extracts (ROAD_REGIONS) and the 1 arc-second elevation tiles on AWS.

set -e
set -o pipefail

GREEN='\033[0;32m'
BLUE='\033[0;34m'
NC='\033[0m'
print_success() { echo -e "${GREEN}✓ $1${NC}"; }
print_info()    { echo -e "${BLUE}ℹ $1${NC}"; }
fail()          { echo "$1" >&2; exit 1; }

refresh=false
[ "$1" = "--refresh" ] && refresh=true

sql_dir=$(dirname "$0")/sql
connection_string=${DB_CONNECTION_MANAGER:?DB_CONNECTION_MANAGER is not set}

export PGHOST=$(echo "$connection_string" | grep -oP 'server=\K[^;]+')
PGPORT=$(echo "$connection_string" | grep -oP 'port=\K[^;]+'); export PGPORT=${PGPORT:-5432}
export PGUSER=$(echo "$connection_string" | grep -oP 'user id=\K[^;]+')
export PGDATABASE=$(echo "$connection_string" | grep -oP 'database=\K[^;]+')
export PGPASSWORD=$(echo "$connection_string" | grep -oP 'password=\K[^;]+')
export PGCLIENTENCODING=UTF8
export PGOPTIONS='-c client_min_messages=warning'
export LC_ALL=C

run_psql() { psql -q -v ON_ERROR_STOP=1 "$@"; }

run_psql -f "$sql_dir/road-schema.sql"
print_success "Road schema installed in $PGDATABASE."

regions=$(echo "${ROAD_REGIONS:-south-america/colombia,central-america/costa-rica}" | tr -d ' ' | tr ',' '\n' | sed '/^$/d' | sort -u)
[ -n "$regions" ] || fail "ROAD_REGIONS names no region."
for region in $regions; do
    [[ "$region" =~ ^[a-z0-9/_-]+$ ]] || fail "ROAD_REGIONS: '$region' is not a Geofabrik region path such as south-america/colombia."
done
configured=$(echo "$regions" | paste -sd, -)
loaded=$(run_psql -tAc "SELECT coalesce(string_agg(code, ',' ORDER BY code COLLATE \"C\"), '') FROM road.region WHERE EXISTS (SELECT 1 FROM road.segment)")

if ! $refresh && [ "$loaded" = "$configured" ]; then
    print_info "Road data already loaded for $configured; skipping the import (use --refresh to reload)."
    exit 0
fi

[ "$(run_psql -tAc "SELECT EXISTS (SELECT 1 FROM pg_extension WHERE extname = 'pgrouting')")" = "t" ] \
    || fail "The pgrouting extension is not installed in $PGDATABASE; a superuser must run CREATE EXTENSION pgrouting there first."

work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
peak=0
measure() {
    local size
    size=$(du -sm "$work" | cut -f1)
    [ "$size" -le "$peak" ] || peak=$size
}

run_duckdb() {
    { cat <<EOF
SET temp_directory='$work/duckdb';
SET threads=2;
SET memory_limit='${ROADS_MEMORY_LIMIT:-1GB}';
SET preserve_insertion_order=false;
SET enable_progress_bar=false;
LOAD spatial;
EOF
      cat; } | duckdb -batch -bail "$@" "$work/build.duckdb"
}

print_info "Building the road data for $configured..."
started=$SECONDS
download_seconds=0
extract_seconds=0

run_duckdb <<'EOF'
CREATE TABLE region (ordinal INTEGER, code VARCHAR);
CREATE TABLE way (region INTEGER, id BIGINT, refs BIGINT[], highway VARCHAR, name VARCHAR, ref VARCHAR, oneway VARCHAR,
    junction VARCHAR, maxspeed VARCHAR, surface VARCHAR, access VARCHAR, motor_vehicle VARCHAR, hgv VARCHAR, bus VARCHAR,
    psv VARCHAR, motorcycle VARCHAR, toll VARCHAR, bridge VARCHAR, tunnel VARCHAR);
CREATE TABLE node (id BIGINT, lon DOUBLE, lat DOUBLE, delay INTEGER, booth BOOLEAN, name VARCHAR);
CREATE TABLE relation (id BIGINT, restriction VARCHAR, refs BIGINT[], ref_roles VARCHAR[], ref_types VARCHAR[]);
CREATE TABLE route (id BIGINT, ref VARCHAR, refs BIGINT[], ref_types VARCHAR[]);
EOF

ordinal=0
for region in $regions; do
    ordinal=$((ordinal + 1))
    step=$SECONDS
    curl -fsSL --retry 3 -o "$work/region.osm.pbf" "https://download.geofabrik.de/$region-latest.osm.pbf"
    download_seconds=$((download_seconds + SECONDS - step))
    measure

    step=$SECONDS
    run_duckdb <<EOF
INSERT INTO region VALUES ($ordinal, '$region');

INSERT INTO way
SELECT $ordinal, x.* FROM (
    SELECT id, refs,
           element_at(tags, 'highway')[1] AS highway, element_at(tags, 'name')[1] AS name, element_at(tags, 'ref')[1] AS ref,
           element_at(tags, 'oneway')[1] AS oneway, element_at(tags, 'junction')[1] AS junction,
           element_at(tags, 'maxspeed')[1] AS maxspeed, element_at(tags, 'surface')[1] AS surface,
           element_at(tags, 'access')[1] AS access, element_at(tags, 'motor_vehicle')[1] AS motor_vehicle,
           element_at(tags, 'hgv')[1] AS hgv, element_at(tags, 'bus')[1] AS bus, element_at(tags, 'psv')[1] AS psv,
           element_at(tags, 'motorcycle')[1] AS motorcycle, element_at(tags, 'toll')[1] AS toll,
           element_at(tags, 'bridge')[1] AS bridge, element_at(tags, 'tunnel')[1] AS tunnel
    FROM ST_ReadOSM('$work/region.osm.pbf')
    WHERE kind = 'way'
      AND replace(element_at(tags, 'highway')[1], '_link', '') IN
          ('motorway','trunk','primary','secondary','tertiary','unclassified','residential','living_street','service','track','pedestrian')
      AND coalesce(element_at(tags, 'area')[1], 'no') <> 'yes') x
WHERE NOT EXISTS (SELECT 1 FROM way w WHERE w.id = x.id);

INSERT INTO node
SELECT x.* FROM (
    SELECT id, lon, lat,
           CASE element_at(tags, 'highway')[1] WHEN 'traffic_signals' THEN 2 WHEN 'stop' THEN 2 WHEN 'give_way' THEN 1 ELSE 0 END AS delay,
           coalesce(element_at(tags, 'barrier')[1] = 'toll_booth', false) AS booth,
           element_at(tags, 'name')[1] AS name
    FROM ST_ReadOSM('$work/region.osm.pbf')
    WHERE kind = 'node') x
WHERE (x.delay > 0 OR x.booth OR x.id IN (SELECT unnest(refs) FROM way WHERE region = $ordinal))
  AND NOT EXISTS (SELECT 1 FROM node n WHERE n.id = x.id);

INSERT INTO relation
SELECT x.* FROM (
    SELECT id, element_at(tags, 'restriction')[1] AS restriction, refs, ref_roles, ref_types::VARCHAR[] AS ref_types
    FROM ST_ReadOSM('$work/region.osm.pbf')
    WHERE kind = 'relation' AND element_at(tags, 'type')[1] = 'restriction') x
WHERE x.restriction IS NOT NULL AND NOT EXISTS (SELECT 1 FROM relation r WHERE r.id = x.id);

INSERT INTO route
SELECT x.* FROM (
    SELECT id, element_at(tags, 'ref')[1] AS ref, refs, ref_types::VARCHAR[] AS ref_types
    FROM ST_ReadOSM('$work/region.osm.pbf')
    WHERE kind = 'relation' AND element_at(tags, 'type')[1] = 'route' AND element_at(tags, 'route')[1] = 'road') x
WHERE x.ref IS NOT NULL AND NOT EXISTS (SELECT 1 FROM route r WHERE r.id = x.id);
EOF
    measure
    rm "$work/region.osm.pbf"
    extract_seconds=$((extract_seconds + SECONDS - step))
done

step=$SECONDS
run_psql -c "DROP SCHEMA IF EXISTS road_stage CASCADE; CREATE SCHEMA road_stage;"
run_duckdb <<'EOF'
CREATE TABLE way_node AS
SELECT id AS way_id, unnest(refs) AS node_id, generate_subscripts(refs, 1) AS seq, len(refs) AS n FROM way;

CREATE TABLE vertex AS
SELECT node_id FROM way_node GROUP BY node_id HAVING count(*) > 1 OR bool_or(seq = 1 OR seq = n);

CREATE TABLE loop_cut AS
SELECT way_id, (seq + next_seq) // 2 AS seq
FROM (SELECT way_id, seq, node_id, lead(seq) OVER w AS next_seq, lead(node_id) OVER w AS next_node
      FROM way_node WHERE node_id IN (SELECT node_id FROM vertex)
      WINDOW w AS (PARTITION BY way_id ORDER BY seq))
WHERE node_id = next_node AND next_seq - seq >= 2;

CREATE TABLE marked AS
SELECT w.way_id, w.node_id, w.seq,
       (w.seq > 1 AND w.seq < w.n AND (v.node_id IS NOT NULL OR l.seq IS NOT NULL)) AS split
FROM way_node w
LEFT JOIN vertex v USING (node_id)
LEFT JOIN loop_cut l ON l.way_id = w.way_id AND l.seq = w.seq;
DROP TABLE way_node;

CREATE TABLE part_node AS
WITH g AS (
    SELECT m.way_id, m.node_id, m.seq, m.split, c.lon, c.lat, c.delay,
           coalesce(sum(m.split::INT) OVER (PARTITION BY m.way_id ORDER BY m.seq ROWS BETWEEN UNBOUNDED PRECEDING AND 1 PRECEDING), 0)::INTEGER AS part
    FROM marked m JOIN node c ON c.id = m.node_id)
SELECT way_id, part, seq, node_id, lon, lat, delay FROM g
UNION ALL
SELECT way_id, part + 1, seq, node_id, lon, lat, delay FROM g WHERE split;
DROP TABLE marked;

CREATE TABLE edge (way_id BIGINT, part INTEGER, source BIGINT, target BIGINT, mid_secs INTEGER, source_secs INTEGER,
    target_secs INTEGER, geom BLOB);
EOF

# DuckDB keeps a list aggregate in memory, so the lines are built a bounded number of points at a time.
batches=$(echo "SELECT greatest(1, ceil(count(*) / 2000000))::INTEGER FROM part_node;" | run_duckdb -noheader -list)
[[ "$batches" =~ ^[0-9]+$ ]] || fail "Could not size the road build ($batches); the current road data was kept."
for batch in $(seq 0 $((batches - 1))); do
    cat <<EOF
INSERT INTO edge
SELECT way_id, part, arg_min(node_id, seq), arg_max(node_id, seq),
       (sum(delay) - arg_min(delay, seq) - arg_max(delay, seq))::INTEGER, arg_min(delay, seq), arg_max(delay, seq),
       ST_AsWKB(ST_MakeLine(list_transform(list_sort(list({'seq': seq, 'lon': lon, 'lat': lat})),
                                           lambda s: ST_Point(s.lon, s.lat))))::BLOB
FROM part_node
WHERE way_id % $batches = $batch
GROUP BY way_id, part
HAVING count(*) > 1;
EOF
done | run_duckdb

run_duckdb <<'EOF'
LOAD postgres;
ATTACH '' AS pg (TYPE postgres);

CREATE TABLE way_route AS
SELECT way_id, arg_min(ref, id) AS ref
FROM (SELECT id, ref, unnest(refs) AS way_id, unnest(ref_types) AS type FROM route)
WHERE type = 'way'
GROUP BY way_id;

CREATE TABLE pg.road_stage.segment AS
SELECT row_number() OVER () AS id, w.region, e.way_id AS wayid, e.source, e.target,
       replace(w.highway, '_link', '') AS class, ends_with(w.highway, '_link') AS link, coalesce(w.name, w.ref, r.ref) AS name,
       CASE WHEN w.maxspeed LIKE '%mph%' THEN try_cast(regexp_extract(w.maxspeed, '^[0-9]+') AS DOUBLE) * 1.609
            ELSE try_cast(regexp_extract(w.maxspeed, '^[0-9]+') AS DOUBLE) END AS maxspeed,
       CASE WHEN w.oneway = '-1' THEN -1
            WHEN w.oneway IN ('yes','1','true') OR w.junction IN ('roundabout','circular')
                 OR (w.highway = 'motorway' AND coalesce(w.oneway, '') <> 'no') THEN 1
            ELSE 0 END AS oneway,
       coalesce(w.motor_vehicle, w.access, 'yes') IN ('no','private') AS closed,
       coalesce(w.hgv = 'no', false) AS nohgv,
       coalesce(w.bus = 'no' OR w.psv = 'no', false) AS nobus,
       coalesce(w.motorcycle = 'no', false) AS nomotorcycle,
       coalesce(w.toll = 'yes', false) AS toll,
       coalesce(w.bridge <> 'no', false) OR coalesce(w.tunnel <> 'no', false) AS flat,
       w.surface,
       e.mid_secs AS midsecs, e.source_secs AS sourcesecs, e.target_secs AS targetsecs, e.geom
FROM edge e
JOIN way w ON w.id = e.way_id
LEFT JOIN way_route r ON r.way_id = e.way_id;

CREATE TABLE pg.road_stage.restriction AS
SELECT id, any_value(restriction) AS restriction,
       min(ref) FILTER (WHERE role = 'from' AND type = 'way') AS fromway,
       min(ref) FILTER (WHERE role = 'via' AND type = 'node') AS vianode,
       min(ref) FILTER (WHERE role = 'to' AND type = 'way') AS toway
FROM (SELECT id, restriction, unnest(refs) AS ref, unnest(ref_roles) AS role, unnest(ref_types) AS type FROM relation)
GROUP BY id
HAVING count(*) FILTER (WHERE role = 'from' AND type = 'way') = 1
   AND count(*) FILTER (WHERE role = 'via' AND type = 'node') = 1
   AND count(*) FILTER (WHERE role = 'to' AND type = 'way') = 1
   AND count(*) FILTER (WHERE role = 'via' AND type = 'way') = 0;

CREATE TABLE pg.road_stage.tollbooth AS
SELECT id, name, lon, lat FROM node WHERE booth;

CREATE TABLE pg.road_stage.region AS
SELECT r.code, count(e.way_id) AS segments
FROM region r LEFT JOIN way w ON w.region = r.ordinal LEFT JOIN edge e ON e.way_id = w.id
GROUP BY r.code;
EOF
measure
rm -rf "$work/build.duckdb" "$work/duckdb"
extract_seconds=$((extract_seconds + SECONDS - step))

step=$SECONDS
print_info "Sampling elevation along the main roads..."
run_psql <<'EOF'
CREATE VIEW road_stage.sample AS
SELECT s.id, k, ST_X(p.point) AS lon, ST_Y(p.point) AS lat
FROM road_stage.segment s
CROSS JOIN LATERAL (SELECT ST_GeomFromWKB(s.geom, 4326) AS line) l
CROSS JOIN LATERAL (SELECT greatest(1, round(ST_Length(l.line::geography) / 150))::int AS n) c
CROSS JOIN LATERAL generate_series(0, c.n) k
CROSS JOIN LATERAL (SELECT ST_LineInterpolatePoint(l.line, k::float8 / c.n) AS point) p
WHERE s.class IN ('motorway','trunk','primary','secondary','tertiary') AND ST_Length(l.line::geography) > 0;
EOF
run_psql -c "\copy (SELECT id, k, lon, lat FROM road_stage.sample ORDER BY floor(lat), floor(lon), id, k) TO '$work/samples.tsv'"

mkdir "$work/tiles"
cut -f3,4 "$work/samples.tsv" | awk -F'\t' '{
    lon = int($1); if ($1 < lon) lon--;
    lat = int($2); if ($2 < lat) lat--;
    printf "%s%02d%s%03d %d %d\n", (lat < 0 ? "S" : "N"), (lat < 0 ? -lat : lat), (lon < 0 ? "W" : "E"), (lon < 0 ? -lon : lon), lon, lat
}' | sort -u > "$work/tiles.txt"

while read -r tile lon lat; do
    status=$(curl -sSL --retry 3 -o "$work/$tile.hgt.gz" -w '%{http_code}' "https://s3.amazonaws.com/elevation-tiles-prod/skadi/${tile:0:3}/$tile.hgt.gz")
    case "$status" in
        200)
            gunzip "$work/$tile.hgt.gz"
            gdalwarp -q -tr 0.000833333333 0.000833333333 -r average -ot Float32 -of GTiff \
                -co COMPRESS=DEFLATE -co PREDICTOR=3 -co TILED=YES "$work/$tile.hgt" "$work/tiles/$tile.tif"
            rm "$work/$tile.hgt"
            ;;
        404)
            rm -f "$work/$tile.hgt.gz"
            gdal_create -q -of GTiff -ot Float32 -outsize 1 1 -a_srs EPSG:4326 \
                -a_ullr "$lon" "$((lat + 1))" "$((lon + 1))" "$lat" -burn 0 "$work/tiles/$tile.tif"
            ;;
        *)
            fail "Elevation tile $tile could not be downloaded (HTTP $status); the current road data was kept."
            ;;
    esac
    measure
done < "$work/tiles.txt"

if [ -s "$work/tiles.txt" ]; then
    gdalbuildvrt -q "$work/elevation.vrt" "$work"/tiles/*.tif
    cut -f3,4 "$work/samples.tsv" | tr '\t' ' ' | gdallocationinfo -valonly -geoloc -r bilinear "$work/elevation.vrt" > "$work/meters.txt"
fi
touch "$work/meters.txt"
[ "$(wc -l < "$work/meters.txt")" = "$(wc -l < "$work/samples.tsv")" ] \
    || fail "The elevation sampling returned a different number of values than points; the current road data was kept."
cut -f1,2 "$work/samples.tsv" | paste - "$work/meters.txt" > "$work/elevation.tsv"
run_psql -c "CREATE TABLE road_stage.elevation (id bigint NOT NULL, k integer NOT NULL, meters real)"
run_psql -c "\copy road_stage.elevation FROM '$work/elevation.tsv' WITH (FORMAT csv, DELIMITER E'\t')"
measure
elevation_seconds=$((SECONDS - step))

step=$SECONDS
print_info "Building and swapping in the road tables..."
run_psql -f "$sql_dir/road-load.sql"
run_psql -c "DROP TABLE IF EXISTS geocoding.roadsegment"
build_seconds=$((SECONDS - step))

run_psql -c "SELECT code AS region, segments, importedat FROM road.region ORDER BY code"
print_info "Download ${download_seconds}s, extraction ${extract_seconds}s, elevation ${elevation_seconds}s ($(wc -l < "$work/tiles.txt") tiles), build ${build_seconds}s, total $((SECONDS - started))s; work folder peak ${peak} MB."
print_success "Road data imported ($configured)."
