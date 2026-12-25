// Copyright (c) 2025 Sergio Hernandez. All rights reserved.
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

using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Common.Domain.Constants;

namespace TrackHub.Security.Infrastructure.Configurations;

public class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable(name: TableMetadata.User, schema: SchemaMetadata.Security);

        builder.Property(x => x.UserId).HasColumnName("id");
        builder.Property(x => x.LoginId).HasColumnName("loginid");
        builder.Property(x => x.Username).HasColumnName("username");
        builder.Property(x => x.FirstName).HasColumnName("firstname");
        builder.Property(x => x.SecondName).HasColumnName("secondname");
        builder.Property(x => x.LastName).HasColumnName("lastname");
        builder.Property(x => x.SecondSurname).HasColumnName("secondsurname");
        builder.Property(x => x.DOB).HasColumnName("dob");
        builder.Property(x => x.Active).HasColumnName("active");
        builder.Property(x => x.LinkPending).HasColumnName("linkpending").HasDefaultValue(false);
        builder.Property(x => x.LinkCodeHash).HasColumnName("linkcodehash").HasMaxLength(AccessCodePolicy.HashLength).IsFixedLength();
        builder.Property(x => x.LinkCodeExpiresAt).HasColumnName("linkcodeexpiresat");
        builder.Property(x => x.LinkCodeFailedAttempts).HasColumnName("linkcodefailedattempts").HasDefaultValue(0);
        builder.Property(x => x.AccountId).HasColumnName("accountid");
        builder.Property(x => x.IntegrationUser).HasColumnName("integrationuser");
        builder.Property(x => x.SecurityStamp).HasColumnName("securitystamp");

        builder.Property(t => t.Username)
            .HasMaxLength(ColumnMetadata.DefaultUserNameLength)
            .IsRequired();

        builder.HasOne(x => x.Login)
            .WithMany(l => l.Memberships)
            .HasForeignKey(x => x.LoginId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.AccountId, x.LoginId })
            .IsUnique()
            .HasDatabaseName("ux_users_accountid_loginid");

        builder.HasIndex(x => new { x.AccountId, x.Username })
            .IsUnique()
            .HasDatabaseName("ux_users_accountid_username");

        builder.HasIndex(x => x.AccountId)
            .HasDatabaseName("ix_users_accountid");

        builder
            .HasMany(e => e.Roles)
            .WithMany(e => e.Users)
            .UsingEntity<UserRole>();

        builder
            .HasMany(e => e.Policies)
            .WithMany(e => e.Users)
            .UsingEntity<UserPolicy>();

    }
}
