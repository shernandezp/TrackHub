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

namespace TrackHub.Security.Infrastructure.Configurations;

public class LoginConfiguration : IEntityTypeConfiguration<Login>
{
    public void Configure(EntityTypeBuilder<Login> builder)
    {
        builder.ToTable(name: TableMetadata.Login, schema: SchemaMetadata.Security);

        builder.Property(x => x.LoginId).HasColumnName("id");
        builder.Property(x => x.EmailAddress).HasColumnName("emailaddress").HasMaxLength(ColumnMetadata.DefaultEmailLength).IsRequired();
        builder.Property(x => x.Password).HasColumnName("password").HasMaxLength(ColumnMetadata.DefaultPasswordLength).IsRequired();
        builder.Property(x => x.ResetRequired).HasColumnName("resetrequired").HasDefaultValue(false);
        builder.Property(x => x.LoginAttempts).HasColumnName("loginattempts").IsConcurrencyToken().HasDefaultValue(0);
        builder.Property(x => x.LockedUntil).HasColumnName("lockeduntil");
        builder.Property(x => x.SecurityStamp).HasColumnName("securitystamp");

        builder.HasIndex(x => x.EmailAddress)
            .IsUnique()
            .HasDatabaseName("ux_logins_emailaddress");
    }
}
