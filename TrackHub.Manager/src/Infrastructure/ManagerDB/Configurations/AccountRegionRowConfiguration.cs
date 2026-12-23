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
using Common.Domain.Regional;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TrackHub.Manager.Infrastructure.Entities;

namespace TrackHub.Manager.Infrastructure.Configurations;

public class AccountRegionRowConfiguration : IEntityTypeConfiguration<AccountRegionRow>
{
    public void Configure(EntityTypeBuilder<AccountRegionRow> builder)
    {
        builder.ToTable(
            name: TableMetadata.AccountRegion,
            schema: SchemaMetadata.Application,
            t => t.HasCheckConstraint(
                "ck_account_regions_volumeunit",
                $"volumeunit IN ('{AccountRegion.Liters}', '{AccountRegion.Gallons}')"));

        builder.HasKey(x => x.AccountId);
        builder.Property(x => x.AccountId).HasColumnName("accountid").ValueGeneratedNever();
        builder.Property(x => x.CountryCode).HasColumnName("countrycode").HasMaxLength(2).IsFixedLength().IsRequired()
            .HasComment("ISO 3166-1 alpha-2 country the account operates in.");
        builder.Property(x => x.CurrencyCode).HasColumnName("currencycode").HasMaxLength(3).IsFixedLength().IsRequired()
            .HasComment("ISO 4217 currency new records default to.");
        builder.Property(x => x.VolumeUnit).HasColumnName("volumeunit").HasMaxLength(10).IsRequired()
            .HasComment("Unit fuel volumes are shown and typed in; storage is always litres.");

        builder
            .HasOne<Account>()
            .WithOne(a => a.Region)
            .HasForeignKey<AccountRegionRow>(x => x.AccountId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
