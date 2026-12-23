// Copyright (c) 2026 Sergio Hernandez. All rights reserved.
//
//  Licensed under the Apache License, Version 2.0 (the "License").
//  You may not use this file except in compliance with the License.
//  You may obtain a copy of the License at
//
//      http://www.apache.org/licenses/LICENSE-2.0
//
//  Unless required by applicable law or agreed to in writing, software
//  distributed under the License is distributed on an "AS IS" BASIS,
//  WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
//  See the License for the specific language governing permissions and
//  limitations under the License.
//

using Common.Domain.Constants;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace TrackHub.Geofencing.Infrastructure.Configurations;

public class GeofenceEventConfiguration : IEntityTypeConfiguration<GeofenceEvent>
{
    public const string OpenVisitIndex = "ux_geofenceevent_open_visit";

    public void Configure(EntityTypeBuilder<GeofenceEvent> builder)
    {
        builder.ToTable(name: TableMetadata.GeofenceEvent, schema: SchemaMetadata.Geofencing);

        builder.HasKey(x => x.GeofenceEventId);

        builder.Property(x => x.GeofenceEventId).HasColumnName("id");
        builder.Property(x => x.TransporterId).HasColumnName("transporterid");
        builder.Property(x => x.GeofenceId).HasColumnName("geofenceid");
        builder.Property(x => x.AccountId).HasColumnName("accountid");
        builder.Property(x => x.EventDateTime).HasColumnName("datetime");
        builder.Property(x => x.DepartureTimestamp).HasColumnName("departuretimestamp");
        builder.Property(x => x.Latitude).HasColumnName("latitude");
        builder.Property(x => x.Longitude).HasColumnName("longitude");
        builder.Property(x => x.DwellAlertedAt).HasColumnName("dwellalertedat");
        // Exit-debounce outside-since clock.
        builder.Property(x => x.OutsideSinceAt).HasColumnName("outsidesinceat");
        builder.Property(x => x.EntryAlertedAt).HasColumnName("entryalertedat");
        builder.Property(x => x.ExitAlertedAt).HasColumnName("exitalertedat");
        builder.HasIndex(x => x.TransporterId).HasDatabaseName("ix_geofenceevent_transporterid");
        builder.HasIndex(x => x.GeofenceId).HasDatabaseName("ix_geofenceevent_geofenceid");
        builder.HasIndex(x => new { x.AccountId, x.EventDateTime })
            .HasDatabaseName("ix_geofenceevent_accountid_datetime");
        // At most one open visit per unit and zone; NULLs are distinct in a unique index, so the
        // departure column cannot be part of the key.
        builder.HasIndex(x => new { x.TransporterId, x.GeofenceId })
            .HasDatabaseName(OpenVisitIndex)
            .IsUnique()
            .HasFilter("departuretimestamp IS NULL");
        // The dwell job's candidates, oldest first; settled visits leave the index.
        builder.HasIndex(x => x.EventDateTime)
            .HasDatabaseName("ix_geofenceevent_dwell_unsettled")
            .HasFilter("dwellalertedat IS NULL");

        builder.HasOne(x => x.Geofence)
            .WithMany()
            .HasForeignKey(x => x.GeofenceId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
