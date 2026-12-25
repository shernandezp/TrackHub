using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TrackHub.Security.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261224065504_SharedLogins : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "logins",
            schema: "security",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                emailaddress = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                password = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                resetrequired = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                loginattempts = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                lockeduntil = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                securitystamp = table.Column<Guid>(type: "uuid", nullable: false),
                Created = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CreatedBy = table.Column<string>(type: "text", nullable: true),
                LastModified = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                LastModifiedBy = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_logins", x => x.id);
            });

        migrationBuilder.CreateIndex(
            name: "ux_logins_emailaddress",
            schema: "security",
            table: "logins",
            column: "emailaddress",
            unique: true);

        migrationBuilder.Sql("""
            INSERT INTO security.logins
                (id, emailaddress, password, resetrequired, loginattempts, lockeduntil, securitystamp,
                 "Created", "CreatedBy", "LastModified", "LastModifiedBy")
            SELECT gen_random_uuid(), emailaddress, password, false, loginattempts, lockeduntil, gen_random_uuid(),
                   "Created", "CreatedBy", "LastModified", "LastModifiedBy"
            FROM security.users;
            """);

        migrationBuilder.AddColumn<Guid>(
            name: "loginid",
            schema: "security",
            table: "users",
            type: "uuid",
            nullable: true);

        migrationBuilder.Sql("""
            UPDATE security.users u SET loginid = l.id
            FROM security.logins l
            WHERE l.emailaddress = u.emailaddress;
            """);

        migrationBuilder.AlterColumn<Guid>(
            name: "loginid",
            schema: "security",
            table: "users",
            type: "uuid",
            nullable: false,
            oldClrType: typeof(Guid),
            oldType: "uuid",
            oldNullable: true);

        migrationBuilder.AddForeignKey(
            name: "FK_users_logins_loginid",
            schema: "security",
            table: "users",
            column: "loginid",
            principalSchema: "security",
            principalTable: "logins",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddColumn<bool>(
            name: "linkpending",
            schema: "security",
            table: "users",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<string>(
            name: "linkcodehash",
            schema: "security",
            table: "users",
            type: "character(64)",
            fixedLength: true,
            maxLength: 64,
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "linkcodeexpiresat",
            schema: "security",
            table: "users",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "linkcodefailedattempts",
            schema: "security",
            table: "users",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        // An unverified user could not sign in; without the column, inactive keeps it that way.
        migrationBuilder.Sql("UPDATE security.users SET active = false WHERE verified IS NULL;");

        migrationBuilder.DropIndex(
            name: "ix_users_emailaddress",
            schema: "security",
            table: "users");

        migrationBuilder.DropIndex(
            name: "ix_users_username",
            schema: "security",
            table: "users");

        migrationBuilder.CreateIndex(
            name: "IX_users_loginid",
            schema: "security",
            table: "users",
            column: "loginid");

        migrationBuilder.CreateIndex(
            name: "ux_users_accountid_loginid",
            schema: "security",
            table: "users",
            columns: new[] { "accountid", "loginid" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ux_users_accountid_username",
            schema: "security",
            table: "users",
            columns: new[] { "accountid", "username" },
            unique: true);

        migrationBuilder.DropColumn(name: "emailaddress", schema: "security", table: "users");
        migrationBuilder.DropColumn(name: "password", schema: "security", table: "users");
        migrationBuilder.DropColumn(name: "loginattempts", schema: "security", table: "users");
        migrationBuilder.DropColumn(name: "lockeduntil", schema: "security", table: "users");
        migrationBuilder.DropColumn(name: "verified", schema: "security", table: "users");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DO $$
            BEGIN
                IF EXISTS (SELECT 1 FROM security.users GROUP BY loginid HAVING count(*) > 1) THEN
                    RAISE EXCEPTION 'A login has memberships in more than one account; one credential per user cannot hold it.';
                END IF;
            END $$;
            """);

        migrationBuilder.AddColumn<string>(
            name: "emailaddress",
            schema: "security",
            table: "users",
            type: "character varying(200)",
            maxLength: 200,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "password",
            schema: "security",
            table: "users",
            type: "character varying(200)",
            maxLength: 200,
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "loginattempts",
            schema: "security",
            table: "users",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "lockeduntil",
            schema: "security",
            table: "users",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "verified",
            schema: "security",
            table: "users",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.Sql("""
            UPDATE security.users u
            SET emailaddress = l.emailaddress,
                password = l.password,
                loginattempts = l.loginattempts,
                lockeduntil = l.lockeduntil,
                verified = u."Created"
            FROM security.logins l
            WHERE l.id = u.loginid;
            """);

        migrationBuilder.AlterColumn<string>(
            name: "emailaddress",
            schema: "security",
            table: "users",
            type: "character varying(200)",
            maxLength: 200,
            nullable: false,
            oldClrType: typeof(string),
            oldType: "character varying(200)",
            oldMaxLength: 200,
            oldNullable: true);

        migrationBuilder.AlterColumn<string>(
            name: "password",
            schema: "security",
            table: "users",
            type: "character varying(200)",
            maxLength: 200,
            nullable: false,
            oldClrType: typeof(string),
            oldType: "character varying(200)",
            oldMaxLength: 200,
            oldNullable: true);

        migrationBuilder.DropForeignKey(
            name: "FK_users_logins_loginid",
            schema: "security",
            table: "users");

        migrationBuilder.DropIndex(name: "IX_users_loginid", schema: "security", table: "users");
        migrationBuilder.DropIndex(name: "ux_users_accountid_loginid", schema: "security", table: "users");
        migrationBuilder.DropIndex(name: "ux_users_accountid_username", schema: "security", table: "users");

        migrationBuilder.DropColumn(name: "loginid", schema: "security", table: "users");
        migrationBuilder.DropColumn(name: "linkpending", schema: "security", table: "users");
        migrationBuilder.DropColumn(name: "linkcodehash", schema: "security", table: "users");
        migrationBuilder.DropColumn(name: "linkcodeexpiresat", schema: "security", table: "users");
        migrationBuilder.DropColumn(name: "linkcodefailedattempts", schema: "security", table: "users");

        migrationBuilder.DropTable(
            name: "logins",
            schema: "security");

        migrationBuilder.CreateIndex(
            name: "ix_users_emailaddress",
            schema: "security",
            table: "users",
            column: "emailaddress",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_users_username",
            schema: "security",
            table: "users",
            column: "username",
            unique: true);
    }
}
