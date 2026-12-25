using Microsoft.EntityFrameworkCore.Migrations;
using TrackHub.Geofencing.Infrastructure.Resources;

#nullable disable

namespace TrackHub.Geofencing.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261225053149_TransporterNamesWithoutPosition : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
        => migrationBuilder.Sql(Views.vw_transporter_position);

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
        => migrationBuilder.Sql("""
            CREATE OR REPLACE VIEW geofencing.vw_transporter_position AS
            SELECT transporters.id, transporters.name,
                st_setsrid(st_makepoint(transporter_position.longitude, transporter_position.latitude), 4326) AS geom,
                transporters.accountid
            FROM telemetry.transporter_position
            JOIN app.transporters ON transporter_position.transporterid = transporters.id;
            """);
}
