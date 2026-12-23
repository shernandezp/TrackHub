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

// The path column (geometry LineStringM) is added by the migration and stays outside the model.
public sealed class RoutePlanLegConfiguration : IEntityTypeConfiguration<RoutePlanLeg>
{
    public void Configure(EntityTypeBuilder<RoutePlanLeg> builder)
    {
        builder.ToTable(name: TableMetadata.TripRoutePlanLeg, schema: SchemaMetadata.Trip);
        builder.HasKey(x => new { x.RoutePlanId, x.LegIndex });

        builder.Property(x => x.RoutePlanId).HasColumnName("routeplanid");
        builder.Property(x => x.LegIndex).HasColumnName("legindex");
        builder.Property(x => x.AccountId).HasColumnName("accountid");
        builder.Property(x => x.TripStopId).HasColumnName("tripstopid");
        builder.Property(x => x.DistanceMeters).HasColumnName("distancemeters");
        builder.Property(x => x.DurationSeconds).HasColumnName("durationseconds");

        builder.HasIndex(x => new { x.RoutePlanId, x.TripStopId })
            .HasDatabaseName("ix_route_plan_legs_routeplanid_tripstopid");

        builder.HasOne<RoutePlan>()
            .WithMany()
            .HasForeignKey(x => x.RoutePlanId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<TripStop>()
            .WithMany()
            .HasForeignKey(x => x.TripStopId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
