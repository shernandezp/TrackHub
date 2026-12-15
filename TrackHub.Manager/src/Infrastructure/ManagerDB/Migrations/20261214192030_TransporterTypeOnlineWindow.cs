using Common.Domain.Enums;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TrackHub.Manager.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class TransporterTypeOnlineWindow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ignitiononlineminutes",
                schema: "app",
                table: "transporter_type",
                type: "integer",
                nullable: false,
                defaultValue: 30);

            migrationBuilder.AddColumn<int>(
                name: "onlineminutes",
                schema: "app",
                table: "transporter_type",
                type: "integer",
                nullable: false,
                defaultValue: 30);

            // Same defaults the DBInitializer seeds on a fresh database.
            migrationBuilder.Sql("UPDATE app.transporter_type SET onlineminutes = 75, ignitiononlineminutes = 5 WHERE accbased;");
            migrationBuilder.Sql(
                $"""
                UPDATE app.transporter_type SET onlineminutes = 1440, ignitiononlineminutes = 1440
                WHERE id IN ({(short)TransporterType.Asset}, {(short)TransporterType.CargoContainer}, {(short)TransporterType.Package}, {(short)TransporterType.Tool});
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ignitiononlineminutes",
                schema: "app",
                table: "transporter_type");

            migrationBuilder.DropColumn(
                name: "onlineminutes",
                schema: "app",
                table: "transporter_type");
        }
    }
}
