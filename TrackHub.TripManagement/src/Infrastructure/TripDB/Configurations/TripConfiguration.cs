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

namespace TrackHub.TripManagement.Infrastructure.TripDB.Configurations;

public sealed class TripConfiguration : IEntityTypeConfiguration<Trip>
{
    public void Configure(EntityTypeBuilder<Trip> builder)
    {
        builder.ToTable(name: TableMetadata.Trip, schema: SchemaMetadata.Trip);
        builder.HasKey(x => x.TripId);

        builder.Property(x => x.TripId).HasColumnName("id");
        builder.Property(x => x.AccountId).HasColumnName("accountid");
        builder.Property(x => x.Code).HasColumnName("code").HasMaxLength(40).IsRequired();
        builder.Property(x => x.Status).HasColumnName("status").HasMaxLength(40).IsRequired();
        builder.Property(x => x.TransporterId).HasColumnName("transporterid");
        builder.Property(x => x.StaffId).HasColumnName("staffid");
        builder.Property(x => x.RoutePlanId).HasColumnName("routeplanid");
        builder.Property(x => x.ServiceOrderId).HasColumnName("serviceorderid");
        builder.Property(x => x.ExternalReference).HasColumnName("externalreference").HasMaxLength(80);
        builder.Property(x => x.CustomerName).HasColumnName("customername").HasMaxLength(ColumnMetadata.DefaultNameLength);
        builder.Property(x => x.OriginName).HasColumnName("originname").HasMaxLength(ColumnMetadata.DefaultNameLength).IsRequired();
        builder.Property(x => x.OriginPoint).HasColumnName("originpoint").HasColumnType("geometry (Point, 4326)").IsRequired();
        builder.Property(x => x.OriginGeofenceId).HasColumnName("origingeofenceid");
        builder.Property(x => x.OriginRadiusMeters).HasColumnName("originradiusmeters")
            .HasDefaultValue(TripGeometryDefaults.ArrivalRadiusMeters);
        builder.Property(x => x.OriginGeom).HasColumnName("origingeom").HasColumnType("geometry (Polygon, 4326)");
        builder.Property(x => x.ArmedAt).HasColumnName("armedat");
        builder.Property(x => x.OriginArrivedAt).HasColumnName("originarrivedat");
        builder.Property(x => x.OriginDepartedAt).HasColumnName("origindepartedat");
        builder.Property(x => x.OriginOutsideSinceAt).HasColumnName("originoutsidesinceat");
        builder.Property(x => x.PlannedStartAt).HasColumnName("plannedstartat");
        builder.Property(x => x.PlannedEndAt).HasColumnName("plannedendat");
        builder.Property(x => x.ActualStartAt).HasColumnName("actualstartat");
        builder.Property(x => x.ActualEndAt).HasColumnName("actualendat");
        builder.Property(x => x.Notes).HasColumnName("notes").HasMaxLength(2000);
        builder.Property(x => x.LastPositionAt).HasColumnName("lastpositionat");
        builder.Property(x => x.LastPoint).HasColumnName("lastpoint").HasColumnType("geometry (Point, 4326)");
        builder.Property(x => x.LastHeading).HasColumnName("lastheading");
        builder.Property(x => x.ActualDistanceMeters).HasColumnName("actualdistancemeters").HasDefaultValue(0d);
        builder.Property(x => x.TollVehicleClass).HasColumnName("tollvehicleclass").HasMaxLength(20);
        builder.Property(x => x.DeviationOpenedAt).HasColumnName("deviationopenedat");
        builder.Property(x => x.ConsecutiveOutsideFixes).HasColumnName("consecutiveoutsidefixes").HasDefaultValue(0);
        builder.Property(x => x.CancellationReason).HasColumnName("cancellationreason").HasMaxLength(ColumnMetadata.DefaultDescriptionLength);

        // Dispatch board, transporter board and staff board.
        builder.HasIndex(x => new { x.AccountId, x.Status, x.PlannedStartAt })
            .HasDatabaseName("ix_trips_accountid_status_plannedstartat");
        builder.HasIndex(x => new { x.AccountId, x.TransporterId, x.PlannedStartAt })
            .HasDatabaseName("ix_trips_accountid_transporterid_plannedstartat");
        builder.HasIndex(x => new { x.AccountId, x.StaffId, x.Status })
            .HasDatabaseName("ix_trips_accountid_staffid_status");

        builder.HasIndex(x => new { x.AccountId, x.Code })
            .HasDatabaseName("ux_trips_accountid_code")
            .IsUnique();

        // Partner/TMS import is idempotent on ExternalReference, which is unique per account
        // only where it is supplied.
        builder.HasIndex(x => new { x.AccountId, x.ExternalReference })
            .HasDatabaseName("ux_trips_accountid_externalreference")
            .IsUnique()
            .HasFilter("externalreference IS NOT NULL");

        // One physical unit runs one trip at a time. This is what keeps the
        // per-vehicle queue honest: arming considers a transporter only while nothing occupies it,
        // and the index makes that a database fact rather than a read-then-write assumption.
        //
        // PAUSED COUNTS AS OCCUPIED. Pause is the dispatcher taking control of a trip that is still
        // under way — the truck has not been released. Filtering on InProgress alone would let the
        // queue jump: pausing trip N would make its vehicle look idle and trip N+1 could arm and
        // auto-start on a unit already committed.
        builder.HasIndex(x => x.TransporterId)
            .HasDatabaseName("ux_trips_transporterid_inprogress")
            .IsUnique()
            .HasFilter($"status IN ('{TripStatuses.InProgress}', '{TripStatuses.Paused}')");

        // Origin containment is ST_Contains(origingeom, point) over the armed/in-progress set.
        builder.HasIndex(x => x.OriginGeom)
            .HasDatabaseName("ix_trips_origingeom_gist")
            .HasMethod("gist");

        // Concurrency token over PostgreSQL's own row version. A manual Start racing an auto-start
        // is a real two-writer scenario, and without this the
        // matrix check and the write are a read-modify-write with a gap between them.
        //
        // A shadow uint named `xmin` is how Npgsql maps the system column; it costs no schema change,
        // which is why the migration adds nothing for it.
        builder.Property<uint>("xmin")
            .HasColumnName("xmin")
            .HasColumnType("xid")
            .IsRowVersion();
    }
}
