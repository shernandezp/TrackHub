using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TrackHub.Manager.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261222142912_AccountRegions : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "account_regions",
            schema: "app",
            columns: table => new
            {
                accountid = table.Column<Guid>(type: "uuid", nullable: false),
                countrycode = table.Column<string>(type: "character(2)", fixedLength: true, maxLength: 2, nullable: false, comment: "ISO 3166-1 alpha-2 country the account operates in."),
                currencycode = table.Column<string>(type: "character(3)", fixedLength: true, maxLength: 3, nullable: false, comment: "ISO 4217 currency new records default to."),
                volumeunit = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false, comment: "Unit fuel volumes are shown and typed in; storage is always litres.")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_account_regions", x => x.accountid);
                table.CheckConstraint("ck_account_regions_volumeunit", "volumeunit IN ('Liters', 'Gallons')");
                table.ForeignKey(
                    name: "FK_account_regions_accounts_accountid",
                    column: x => x.accountid,
                    principalSchema: "app",
                    principalTable: "accounts",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        // Existing accounts keep their stored currency and read fuel in gallons, the unit of the market they were opened for.
        migrationBuilder.Sql("""
            INSERT INTO app.account_regions (accountid, countrycode, currencycode, volumeunit)
            SELECT a.id, 'CO', COALESCE(MAX(stored.currency), 'COP'), 'Gallons'
            FROM app.accounts a
            LEFT JOIN (
                SELECT f.accountid,
                       upper(substring(f.configurationjson from '"defaultCurrency"\s*:\s*"([A-Za-z]{3})"')) AS currency
                FROM app.account_features f
                WHERE f.featurekey IN ('expenses', 'fuel')
            ) stored ON stored.accountid = a.id
            GROUP BY a.id;
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "account_regions",
            schema: "app");
    }
}
