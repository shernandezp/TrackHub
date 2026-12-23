using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TrackHub.Geofencing.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261221035425_DwellOnVehicleTimeline : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "lastfixprocessedat",
            schema: "geofencing",
            table: "transporter_detection_cursors",
            type: "timestamp with time zone",
            nullable: false,
            defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

        // Zero lag for existing cursors keeps their open visits on the wall clock, as before.
        migrationBuilder.Sql("UPDATE geofencing.transporter_detection_cursors SET lastfixprocessedat = lastfixat;");

        // Closed visits become dwell candidates; settle the existing ones so none alerts retroactively.
        migrationBuilder.Sql(
            "UPDATE geofencing.geofenceevents SET dwellalertedat = departuretimestamp " +
            "WHERE departuretimestamp IS NOT NULL AND dwellalertedat IS NULL;");

        migrationBuilder.CreateIndex(
            name: "ix_geofenceevent_dwell_unsettled",
            schema: "geofencing",
            table: "geofenceevents",
            column: "datetime",
            filter: "dwellalertedat IS NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "ix_geofenceevent_dwell_unsettled",
            schema: "geofencing",
            table: "geofenceevents");

        migrationBuilder.DropColumn(
            name: "lastfixprocessedat",
            schema: "geofencing",
            table: "transporter_detection_cursors");
    }
}
