using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TrackHub.TripManagement.Infrastructure.Migrations;

/// <inheritdoc />
public partial class TollTariffNoOverlap : Migration
{
    private const string Table = "trip.toll_tariffs";
    private const string Constraint = "ux_toll_tariffs_no_overlap";

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "ux_toll_tariffs_station_class_open",
            schema: "trip",
            table: "toll_tariffs");

        migrationBuilder.AlterDatabase()
            .Annotation("Npgsql:PostgresExtension:btree_gist", ",,")
            .Annotation("Npgsql:PostgresExtension:postgis", ",,")
            .OldAnnotation("Npgsql:PostgresExtension:postgis", ",,");

        // Overlaps written before the key existed are resolved the way a price change is expressed:
        // the earlier window closes the day before the later one starts. A second row starting on
        // the same day as another is a duplicate and is removed.
        migrationBuilder.Sql(
            $"""
            DO $$
            DECLARE
                candidate record;
            BEGIN
                FOR candidate IN
                    SELECT id, tollstationid, tollvehicleclasscode, effectivefrom
                    FROM {Table}
                    ORDER BY effectivefrom, id
                LOOP
                    IF EXISTS (
                        SELECT 1 FROM {Table} kept
                        WHERE kept.tollstationid = candidate.tollstationid
                          AND kept.tollvehicleclasscode = candidate.tollvehicleclasscode
                          AND kept.effectivefrom = candidate.effectivefrom
                          AND kept.id < candidate.id) THEN
                        DELETE FROM {Table} WHERE id = candidate.id;
                    ELSE
                        UPDATE {Table} kept SET effectiveto = candidate.effectivefrom - 1
                        WHERE kept.tollstationid = candidate.tollstationid
                          AND kept.tollvehicleclasscode = candidate.tollvehicleclasscode
                          AND kept.effectivefrom < candidate.effectivefrom
                          AND (kept.effectiveto IS NULL OR kept.effectiveto >= candidate.effectivefrom);
                    END IF;
                END LOOP;
            END $$;
            """);

        migrationBuilder.Sql(
            $"""
            ALTER TABLE {Table}
                ADD COLUMN period daterange GENERATED ALWAYS AS (daterange(effectivefrom, effectiveto, '[]')) STORED,
                ADD CONSTRAINT {Constraint} UNIQUE (tollstationid, tollvehicleclasscode, period WITHOUT OVERLAPS);
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            $"""
            ALTER TABLE {Table}
                DROP CONSTRAINT IF EXISTS {Constraint},
                DROP COLUMN IF EXISTS period;
            """);

        migrationBuilder.AlterDatabase()
            .Annotation("Npgsql:PostgresExtension:postgis", ",,")
            .OldAnnotation("Npgsql:PostgresExtension:btree_gist", ",,")
            .OldAnnotation("Npgsql:PostgresExtension:postgis", ",,");

        migrationBuilder.CreateIndex(
            name: "ux_toll_tariffs_station_class_open",
            schema: "trip",
            table: "toll_tariffs",
            columns: new[] { "tollstationid", "tollvehicleclasscode" },
            unique: true,
            filter: "effectiveto is null");
    }
}
