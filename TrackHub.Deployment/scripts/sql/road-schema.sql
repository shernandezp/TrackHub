CREATE SCHEMA IF NOT EXISTS road;

CREATE TABLE IF NOT EXISTS road.region (
    code character varying(80) PRIMARY KEY,
    segments integer NOT NULL,
    importedat timestamp with time zone NOT NULL
);

CREATE TABLE IF NOT EXISTS road.segment (
    id bigint PRIMARY KEY,
    wayid bigint NOT NULL,
    source bigint NOT NULL,
    target bigint NOT NULL,
    class character varying(20) NOT NULL,
    rank smallint NOT NULL,
    name character varying(200),
    lengthm real NOT NULL,
    lightfwd real NOT NULL,
    lightrev real NOT NULL,
    heavyfwd real NOT NULL,
    heavyrev real NOT NULL,
    truckfwd real NOT NULL,
    truckrev real NOT NULL,
    nohgv boolean NOT NULL,
    nobus boolean NOT NULL,
    nomotorcycle boolean NOT NULL,
    toll boolean NOT NULL,
    sourcejunction boolean NOT NULL,
    targetjunction boolean NOT NULL,
    azstart real NOT NULL,
    azend real NOT NULL,
    component integer NOT NULL,
    componentbus integer NOT NULL,
    componentmotorcycle integer NOT NULL,
    x1 double precision NOT NULL,
    y1 double precision NOT NULL,
    x2 double precision NOT NULL,
    y2 double precision NOT NULL,
    geom geometry(LineString, 4326) NOT NULL
);
CREATE INDEX IF NOT EXISTS segment_routable_idx ON road.segment USING gist (geom) WHERE component > 0;
CREATE INDEX IF NOT EXISTS segment_main_idx ON road.segment USING gist (geom) WHERE component > 0 AND rank <= 3;
CREATE INDEX IF NOT EXISTS segment_named_idx ON road.segment USING gist (geom) WHERE name IS NOT NULL;

CREATE TABLE IF NOT EXISTS road.turnrestriction (
    id bigint PRIMARY KEY,
    fromsegment bigint NOT NULL,
    tosegment bigint NOT NULL
);
CREATE INDEX IF NOT EXISTS turnrestriction_pair_idx ON road.turnrestriction (fromsegment, tosegment);

CREATE TABLE IF NOT EXISTS road.tollbooth (
    id bigint PRIMARY KEY,
    name character varying(200),
    geom geometry(Point, 4326) NOT NULL
);
CREATE INDEX IF NOT EXISTS tollbooth_geom_idx ON road.tollbooth USING gist (geom);

-- A road closed to trucks costs a truck hgvpenalty times its time instead of being left out. Heavy vehicles of the
-- measured fleet drove banned roads of every class daily, so leaving them out sent routes on detours of 50 to 90 km,
-- and ignoring the bans proposed banned streets the drivers avoided; three times matched what they drove best.
-- depart and arrive are the seconds a vehicle loses getting up to speed after a stop and slowing into the next one,
-- measured on fleet tracks; without them a trip of under 2 km came out half as long as it takes.
CREATE OR REPLACE FUNCTION road.profile(p_profile text, OUT fwd text, OUT rev text, OUT network text, OUT hgvpenalty integer,
    OUT depart double precision, OUT arrive double precision)
 LANGUAGE plpgsql
 IMMUTABLE
AS $function$
BEGIN
    hgvpenalty := 1;
    depart := 44;
    arrive := 31;
    CASE p_profile
        WHEN 'car' THEN fwd := 'lightfwd'; rev := 'lightrev'; network := 'component'; depart := 42; arrive := 6;
        WHEN 'motorcycle' THEN fwd := 'lightfwd'; rev := 'lightrev'; network := 'componentmotorcycle'; depart := 42; arrive := 6;
        WHEN 'truck' THEN fwd := 'truckfwd'; rev := 'truckrev'; network := 'component'; hgvpenalty := 3;
        WHEN 'bus' THEN fwd := 'heavyfwd'; rev := 'heavyrev'; network := 'componentbus';
        ELSE RAISE EXCEPTION 'Unknown routing profile "%"', p_profile USING ERRCODE = '22023';
    END CASE;
END;
$function$;

-- The index orders by degrees and a degree of longitude shortens with latitude, so the nearest in metres
-- is taken among the segments within the nearest's distance stretched by 1 / cos(latitude).
-- A heading (degrees clockwise from north) keeps only the roads that can be driven that way, so a moving vehicle
-- is not placed on the opposite carriageway.
-- The fraction stays inside the segment: pgRouting before 4.0 finds no path to a point at either end.
CREATE OR REPLACE FUNCTION road.snap(p_lat double precision, p_lon double precision, p_profile text, p_component integer DEFAULT NULL,
    p_heading double precision DEFAULT NULL)
 RETURNS TABLE(segment bigint, fraction double precision, component integer)
 LANGUAGE plpgsql
 STABLE
AS $function$
DECLARE
    v_point geometry := ST_SetSRID(ST_MakePoint(p_lon, p_lat), 4326);
    v_stretch double precision := 1.02 / greatest(cos(radians(p_lat)), 0.01);
    v_profile record;
    v_usable text;
BEGIN
    SELECT * INTO v_profile FROM road.profile(p_profile);
    v_usable := format('component > 0 AND %s %s AND (%s >= 0 OR %s >= 0)',
        v_profile.network, CASE WHEN p_component IS NULL THEN '> 0' ELSE '= ' || p_component END,
        v_profile.fwd, v_profile.rev);
    IF p_heading IS NOT NULL THEN
        v_usable := v_usable || format(
            ' AND CASE WHEN cos(ST_Azimuth(ST_LineInterpolatePoint(geom, greatest(ST_LineLocatePoint(geom, $1) - 0.02, 0)),
                                           ST_LineInterpolatePoint(geom, least(ST_LineLocatePoint(geom, $1) + 0.02, 1))) - radians($4)) >= 0
                       THEN %s >= 0 ELSE %s >= 0 END', v_profile.fwd, v_profile.rev);
    END IF;

    RETURN QUERY EXECUTE format(
        'WITH nearest AS (
             SELECT geom <-> $1 AS degrees FROM road.segment
             WHERE %1$s AND ST_DWithin(geom, $1, $2)
             ORDER BY geom <-> $1 LIMIT 1)
         SELECT id, least(greatest(ST_LineLocatePoint(geom, $1), 1e-6), 1 - 1e-6), %2$s
         FROM nearest JOIN road.segment ON ST_DWithin(geom, $1, nearest.degrees * $3 + 1e-9)
         WHERE %1$s AND ST_DWithin(geom::geography, $1::geography, 2000)
         ORDER BY ST_Distance(geom::geography, $1::geography) LIMIT 1', v_usable, v_profile.network)
    USING v_point, 0.018 * v_stretch, v_stretch, p_heading;
END;
$function$;

-- Only main roads are searched away from the waypoints, inside a corridor around them; every road is searched
-- around each waypoint, as far as it takes to reach a main road. These are speed heuristics, so a second
-- edge query reaches eight times further for when the first one holds no path.
CREATE OR REPLACE FUNCTION road.prepare(p_lats double precision[], p_lons double precision[], p_profile text, p_heading double precision,
    OUT edges text[], OUT segments bigint[], OUT fractions double precision[])
 LANGUAGE plpgsql
 STABLE
AS $function$
DECLARE
    v_count integer := coalesce(cardinality(p_lats), 0);
    v_profile record;
    v_snap record;
    v_component integer;
    v_boxes text;
    v_ban text;
    v_reach integer;
    v_main double precision;
    v_local double precision[];
    v_stretch double precision;
    v_margin double precision;
    v_south double precision;
    v_north double precision;
    v_west double precision;
    v_east double precision;
BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_extension WHERE extname = 'pgrouting') THEN
        RAISE EXCEPTION 'The pgrouting extension is not installed in this database' USING ERRCODE = 'RD001';
    END IF;
    IF NOT EXISTS (SELECT 1 FROM road.segment) THEN
        RAISE EXCEPTION 'No road data is loaded' USING ERRCODE = 'RD001';
    END IF;
    IF v_count < 2 OR v_count <> coalesce(cardinality(p_lons), 0) THEN
        RAISE EXCEPTION 'A route needs two or more waypoints with a latitude and a longitude each' USING ERRCODE = '22023';
    END IF;
    SELECT * INTO v_profile FROM road.profile(p_profile);
    v_ban := CASE WHEN v_profile.hgvpenalty > 1 THEN format(' * CASE WHEN nohgv THEN %s ELSE 1 END', v_profile.hgvpenalty) ELSE '' END;

    FOR i IN 1..v_count LOOP
        SELECT * INTO v_snap FROM road.snap(p_lats[i], p_lons[i], p_profile, v_component, CASE WHEN i = 1 THEN p_heading END);
        IF NOT FOUND THEN
            RAISE EXCEPTION 'Waypoint % has no usable road within 2 km%', i,
                CASE WHEN i > 1 THEN ' that connects to the first waypoint' ELSE '' END USING ERRCODE = 'RD002';
        END IF;
        v_component := v_snap.component;
        segments[i] := v_snap.segment;
        fractions[i] := v_snap.fraction;

        EXECUTE format(
            'SELECT geom <-> $1 FROM road.segment
             WHERE component > 0 AND rank <= 3 AND %s = %s AND ST_DWithin(geom, $1, 2)
             ORDER BY geom <-> $1 LIMIT 1', v_profile.network, v_component)
        INTO v_main
        USING ST_SetSRID(ST_MakePoint(p_lons[i], p_lats[i]), 4326);
        v_local[i] := greatest(0.06, 2 * coalesce(v_main, 2));
    END LOOP;

    SELECT min(lat), max(lat) INTO v_south, v_north FROM unnest(p_lats) lat;
    SELECT min(lon), max(lon) INTO v_west, v_east FROM unnest(p_lons) lon;
    v_stretch := 1 / greatest(cos(radians((v_south + v_north) / 2)), 0.01);
    v_margin := greatest(0.12, 0.35 * greatest(v_north - v_south, (v_east - v_west) / v_stretch));

    FOREACH v_reach IN ARRAY ARRAY[1, 8] LOOP
        SELECT string_agg(format(' OR geom && ST_Expand(ST_SetSRID(ST_MakePoint(%s, %s), 4326), %s, %s)',
                                 p_lons[i], p_lats[i], v_local[i] * v_reach / greatest(cos(radians(p_lats[i])), 0.01), v_local[i] * v_reach), '')
        INTO v_boxes
        FROM generate_subscripts(p_lats, 1) i;
        edges := array_append(edges, format(
            'SELECT id, source, target, (%s%s)::float8 AS cost, (%s%s)::float8 AS reverse_cost FROM road.segment
             WHERE component > 0 AND %s = %s
               AND geom && ST_Expand(ST_MakeEnvelope(%s, %s, %s, %s, 4326), %s, %s)
               AND (rank <= 3%s)',
            v_profile.fwd, v_ban, v_profile.rev, v_ban, v_profile.network, v_component,
            v_west, v_south, v_east, v_north, v_margin * v_reach * v_stretch, v_margin * v_reach, v_boxes));
    END LOOP;
END;
$function$;

-- p_heading is the direction of travel at the first waypoint, for a route that starts at a moving vehicle:
-- its first leg has no departure time.
CREATE OR REPLACE FUNCTION road.route(p_lats double precision[], p_lons double precision[], p_profile text, p_heading double precision DEFAULT NULL)
 RETURNS TABLE(leg integer, distancem double precision, durations double precision, geom geometry(LineStringM, 4326))
 LANGUAGE plpgsql
AS $function$
#variable_conflict use_column
DECLARE
    v_plan record;
    v_profile record;
    v_points text;
    v_edges text;
    v_position geometry[];
    v_distance double precision[];
    v_duration double precision[];
    v_path geometry[];
BEGIN
    SELECT * INTO v_profile FROM road.profile(p_profile);
    SELECT * INTO v_plan FROM road.prepare(p_lats, p_lons, p_profile, p_heading);
    SELECT string_agg(format('SELECT %s::bigint AS pid, %s::bigint AS edge_id, %s::float8 AS fraction, ''b''::char AS side',
                             i, v_plan.segments[i], v_plan.fractions[i]), ' UNION ALL ' ORDER BY i),
           array_agg(ST_LineInterpolatePoint(s.geom, v_plan.fractions[i]) ORDER BY i)
    INTO v_points, v_position
    FROM generate_subscripts(v_plan.segments, 1) i JOIN road.segment s ON s.id = v_plan.segments[i];

    FOREACH v_edges IN ARRAY v_plan.edges LOOP
        WITH path AS MATERIALIZED (
            SELECT x.path_id, x.path_seq, x.node, x.edge, x.cost,
                   lead(x.node) OVER (PARTITION BY x.path_id ORDER BY x.path_seq) AS nextnode
            FROM pgr_trspVia_withPoints(
                v_edges,
                'SELECT id, ARRAY[fromsegment, tosegment] AS path, 1000000::float8 AS cost FROM road.turnrestriction',
                v_points,
                (SELECT array_agg(-i ORDER BY i) FROM generate_subscripts(v_plan.segments, 1) i),
                directed => true) x),
        piece AS (
            SELECT p.path_id, p.path_seq, p.cost / CASE WHEN s.nohgv THEN v_profile.hgvpenalty ELSE 1 END AS cost, s.lengthm, s.geom, s.azstart::numeric AS azstart, s.azend::numeric AS azend,
                   s.sourcejunction, s.targetjunction, p.nextnode,
                   CASE WHEN p.node < 0 THEN v_plan.fractions[-p.node] WHEN p.node = s.source THEN 0 ELSE 1 END AS f0,
                   CASE WHEN p.nextnode < 0 THEN v_plan.fractions[-p.nextnode] WHEN p.nextnode = s.target THEN 1 ELSE 0 END AS f1
            FROM path p JOIN road.segment s ON s.id = p.edge
            WHERE p.edge > 0),
        heading AS (
            SELECT q.*,
                   CASE WHEN q.f1 >= q.f0 THEN q.azstart ELSE (q.azend + 180) % 360 END AS azout,
                   CASE WHEN q.f1 >= q.f0 THEN q.azend ELSE (q.azstart + 180) % 360 END AS azin,
                   q.nextnode > 0 AND CASE WHEN q.f1 >= q.f0 THEN q.targetjunction ELSE q.sourcejunction END AS endsatjunction
            FROM piece q
            WHERE q.f1 <> q.f0),
        turn AS (
            SELECT h.*,
                   CASE WHEN lag(h.endsatjunction) OVER w
                        THEN (((h.azout - lag(h.azin) OVER w + 540) % 360) - 180)::float8 END AS deviation
            FROM heading h
            WINDOW w AS (PARTITION BY h.path_id ORDER BY h.path_seq)),
        timed AS (
            SELECT t.*,
                   t.cost + CASE WHEN t.deviation IS NULL THEN 0
                                 WHEN t.deviation >= 0 THEN 7.5 / (1 + exp(-((13 / 1.075) * t.deviation / 180 - 6.5 * 1.075)))
                                 ELSE 7.5 / (1 + exp(-((13 * 1.075) * (-t.deviation) / 180 - 6.5 / 1.075))) END AS seconds
            FROM turn t),
        elapsed AS (
            SELECT t.*, sum(t.seconds) OVER w AS upto, row_number() OVER w AS piece, count(*) OVER (PARTITION BY t.path_id) AS pieces,
                   CASE WHEN t.path_id = 1 AND p_heading IS NOT NULL THEN 0 ELSE v_profile.depart END AS depart
            FROM timed t
            WINDOW w AS (PARTITION BY t.path_id ORDER BY t.path_seq)),
        legs AS (
            SELECT e.path_id,
                   sum(e.lengthm * abs(e.f1 - e.f0))::float8 AS distancem,
                   sum(e.seconds) + max(e.depart) + v_profile.arrive AS durations,
                   ST_MakeLine(ST_AddMeasure(
                       CASE WHEN e.f1 > e.f0 THEN ST_LineSubstring(e.geom, e.f0, e.f1)
                            ELSE ST_Reverse(ST_LineSubstring(e.geom, e.f1, e.f0)) END,
                       CASE WHEN e.piece = 1 THEN 0 ELSE e.upto - e.seconds + e.depart END,
                       e.upto + e.depart + CASE WHEN e.piece = e.pieces THEN v_profile.arrive ELSE 0 END) ORDER BY e.path_seq) AS geom
            FROM elapsed e
            GROUP BY e.path_id)
        SELECT array_agg(l.distancem ORDER BY n), array_agg(l.durations ORDER BY n), array_agg(l.geom ORDER BY n)
        INTO v_distance, v_duration, v_path
        FROM generate_series(1, cardinality(v_plan.segments) - 1) n
        LEFT JOIN legs l ON l.path_id = n;

        EXIT WHEN NOT EXISTS (
            SELECT 1 FROM generate_subscripts(v_path, 1) n
            WHERE v_path[n] IS NULL AND NOT ST_Equals(v_position[n], v_position[n + 1]));
    END LOOP;

    FOR n IN 1..cardinality(v_path) LOOP
        leg := n;
        distancem := coalesce(v_distance[n], 0);
        durations := coalesce(v_duration[n], 0);
        geom := v_path[n];
        IF geom IS NULL THEN
            IF NOT ST_Equals(v_position[n], v_position[n + 1]) THEN
                RAISE EXCEPTION 'No path between waypoints % and %', n, n + 1 USING ERRCODE = 'RD003';
            END IF;
            geom := ST_SetSRID(ST_MakeLine(
                ST_MakePointM(ST_X(v_position[n]), ST_Y(v_position[n]), 0),
                ST_MakePointM(ST_X(v_position[n]), ST_Y(v_position[n]), 0)), 4326);
        END IF;
        RETURN NEXT;
    END LOOP;
END;
$function$;

CREATE OR REPLACE FUNCTION road.matrix(p_lats double precision[], p_lons double precision[], p_profile text)
 RETURNS TABLE(fromwaypoint integer, towaypoint integer, seconds double precision)
 LANGUAGE plpgsql
AS $function$
#variable_conflict use_column
DECLARE
    v_plan record;
    v_profile record;
    v_edges text;
    v_nodes bigint[];
    v_distinct bigint[];
    v_from integer[];
    v_to integer[];
    v_seconds double precision[];
    v_missing integer;
BEGIN
    SELECT * INTO v_profile FROM road.profile(p_profile);
    SELECT * INTO v_plan FROM road.prepare(p_lats, p_lons, p_profile, NULL);
    SELECT array_agg(CASE WHEN v_plan.fractions[i] < 0.5 THEN s.source ELSE s.target END ORDER BY i)
    INTO v_nodes
    FROM generate_subscripts(v_plan.segments, 1) i JOIN road.segment s ON s.id = v_plan.segments[i];
    SELECT array_agg(DISTINCT node) INTO v_distinct FROM unnest(v_nodes) node;

    FOREACH v_edges IN ARRAY v_plan.edges LOOP
        WITH cost AS MATERIALIZED (
            SELECT d.start_vid, d.end_vid, sum(d.cost / CASE WHEN s.nohgv THEN v_profile.hgvpenalty ELSE 1 END) AS agg_cost
            FROM pgr_dijkstra(v_edges, v_distinct, v_distinct, directed => true) d
            JOIN road.segment s ON s.id = d.edge
            GROUP BY d.start_vid, d.end_vid)
        SELECT array_agg(a ORDER BY a, b), array_agg(b ORDER BY a, b),
               array_agg(CASE WHEN v_nodes[a] = v_nodes[b] THEN 0 ELSE c.agg_cost + v_profile.depart + v_profile.arrive END ORDER BY a, b)
        INTO v_from, v_to, v_seconds
        FROM generate_subscripts(v_nodes, 1) a
        CROSS JOIN generate_subscripts(v_nodes, 1) b
        LEFT JOIN cost c ON c.start_vid = v_nodes[a] AND c.end_vid = v_nodes[b]
        WHERE a <> b;

        v_missing := array_position(v_seconds, NULL);
        EXIT WHEN v_missing IS NULL;
    END LOOP;

    IF v_missing IS NOT NULL THEN
        RAISE EXCEPTION 'No path between waypoints % and %', v_from[v_missing], v_to[v_missing] USING ERRCODE = 'RD003';
    END IF;
    RETURN QUERY SELECT x.a, x.b, x.s FROM unnest(v_from, v_to, v_seconds) AS x(a, b, s);
END;
$function$;
