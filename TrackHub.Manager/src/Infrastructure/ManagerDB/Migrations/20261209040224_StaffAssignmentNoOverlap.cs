using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TrackHub.Manager.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class StaffAssignmentNoOverlap : Migration
    {
        private const string Table = "app.staff_transporter_assignments";
        private const string Constraint = "ux_staff_assignments_no_overlap";

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:btree_gist", ",,");

            // Rows written before the key existed can overlap through the check-then-insert race: the
            // first one created stands, each later one that overlaps a standing row is cancelled.
            migrationBuilder.Sql(
                $"""
                DO $$
                DECLARE
                    candidate record;
                BEGIN
                    FOR candidate IN
                        SELECT id, staffid, transporterid, startsat, endsat, "Created"
                        FROM {Table}
                        WHERE status <> 'Cancelled' AND (endsat IS NULL OR endsat > startsat)
                        ORDER BY "Created", startsat, id
                    LOOP
                        UPDATE {Table} SET status = 'Cancelled'
                        WHERE id = candidate.id
                          AND EXISTS (
                              SELECT 1 FROM {Table} kept
                              WHERE kept.staffid = candidate.staffid
                                AND kept.transporterid = candidate.transporterid
                                AND kept.status <> 'Cancelled'
                                AND (kept.endsat IS NULL OR kept.endsat > kept.startsat)
                                AND (kept."Created", kept.startsat, kept.id)
                                    < (candidate."Created", candidate.startsat, candidate.id)
                                AND tstzrange(kept.startsat, kept.endsat, '[)')
                                    && tstzrange(candidate.startsat, candidate.endsat, '[)'));
                    END LOOP;
                END $$;
                """);

            // A cancelled assignment never happened and a zero-length one covers no time: both get a
            // NULL period, which a WITHOUT OVERLAPS key never compares.
            migrationBuilder.Sql(
                $"""
                ALTER TABLE {Table}
                    ADD COLUMN period tstzrange GENERATED ALWAYS AS (
                        CASE WHEN status <> 'Cancelled' AND (endsat IS NULL OR endsat > startsat)
                             THEN tstzrange(startsat, endsat, '[)')
                        END) STORED,
                    ADD CONSTRAINT {Constraint} UNIQUE (staffid, transporterid, period WITHOUT OVERLAPS);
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
                .OldAnnotation("Npgsql:PostgresExtension:btree_gist", ",,");
        }
    }
}
