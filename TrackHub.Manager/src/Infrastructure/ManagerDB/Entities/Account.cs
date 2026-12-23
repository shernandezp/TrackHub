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

using Common.Domain.Time;
using Common.Domain.Enums;
using Common.Infrastructure;

namespace TrackHub.Manager.Infrastructure.Entities;

public class Account(string name, string? description, short type, bool active) : BaseAuditableEntity, IEditVersioned
{
    public uint Version { get; set; }

    public Guid AccountId { get; private set; } = Guid.NewGuid();

    public string Name { get; set; } = name;

    public string? Description { get; set; } = description;

    public short Type { get; set; } = type;
    /// <summary>IANA zone the account keeps its calendar in; every "today" the platform computes for it reads this.</summary>
    public string TimeZoneId { get; set; } = AccountTimeZone.DefaultId;

    // Legacy on/off flag, retained as a derived compatibility surface: Active == Status ∈ {Trial, Active}.
    public bool Active { get; set; } = active;

    // Authoritative operational state.
    public short Status { get; set; } = (short)AccountStatusExtensions.FromActiveFlag(active);

    public DateTimeOffset? StatusChangedAt { get; set; }

    // Mutable navigations so EF fix-up can add to them (fresh-database seed)
    public ICollection<User> Users { get; } = [];
    public ICollection<Group> Groups { get; } = [];
    public ICollection<StaffMember> StaffMembers { get; } = [];
    public ICollection<AccountFeature> AccountFeatures { get; } = [];
    public ICollection<Operator> Operators { get; } = [];
    public ICollection<Transporter> Transporters { get; } = [];
    public ICollection<Device> Devices { get; } = [];
    public AccountSettings? AccountSettings { get; set; }
    public AccountBranding? AccountBranding { get; set; }
    public AccountRegionRow? Region { get; set; }

}
