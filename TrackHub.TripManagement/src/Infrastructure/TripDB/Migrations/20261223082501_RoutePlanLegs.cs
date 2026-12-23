using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TrackHub.TripManagement.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261223082501_RoutePlanLegs : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "route_plan_legs",
            schema: "trip",
            columns: table => new
            {
                routeplanid = table.Column<Guid>(type: "uuid", nullable: false),
                legindex = table.Column<int>(type: "integer", nullable: false),
                accountid = table.Column<Guid>(type: "uuid", nullable: false),
                tripstopid = table.Column<Guid>(type: "uuid", nullable: false),
                distancemeters = table.Column<double>(type: "double precision", nullable: false),
                durationseconds = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_route_plan_legs", x => new { x.routeplanid, x.legindex });
                table.ForeignKey(
                    name: "FK_route_plan_legs_route_plans_routeplanid",
                    column: x => x.routeplanid,
                    principalSchema: "trip",
                    principalTable: "route_plans",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_route_plan_legs_trip_stops_tripstopid",
                    column: x => x.tripstopid,
                    principalSchema: "trip",
                    principalTable: "trip_stops",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_route_plan_legs_routeplanid_tripstopid",
            schema: "trip",
            table: "route_plan_legs",
            columns: new[] { "routeplanid", "tripstopid" });

        migrationBuilder.CreateIndex(
            name: "IX_route_plan_legs_tripstopid",
            schema: "trip",
            table: "route_plan_legs",
            column: "tripstopid");

        // The path is read and written in SQL only, so it stays out of the EF model.
        migrationBuilder.Sql("ALTER TABLE trip.route_plan_legs ADD COLUMN path geometry(LineStringM, 4326) NOT NULL;");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "route_plan_legs",
            schema: "trip");
    }
}
