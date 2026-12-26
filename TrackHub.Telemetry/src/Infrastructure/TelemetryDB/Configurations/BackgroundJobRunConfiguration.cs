using Common.Domain.Constants;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace TrackHub.Telemetry.Infrastructure.TelemetryDB.Configurations;

public sealed class BackgroundJobRunConfiguration : IEntityTypeConfiguration<BackgroundJobRun>
{
    public void Configure(EntityTypeBuilder<BackgroundJobRun> builder)
    {
        builder.ToTable(name: TableMetadata.BackgroundJobRun, schema: SchemaMetadata.Application);
        builder.HasKey(x => x.BackgroundJobRunId);
        builder.Property(x => x.BackgroundJobRunId).HasColumnName("id");
        builder.Property(x => x.JobKey).HasColumnName("jobkey");
        builder.Property(x => x.StartedAt).HasColumnName("startedat");
    }
}
