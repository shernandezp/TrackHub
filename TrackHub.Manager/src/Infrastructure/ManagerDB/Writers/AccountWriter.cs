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
using Common.Domain.Regional;
using Common.Domain.Enums;
using TrackHub.Manager.Infrastructure.Entities;
using TrackHub.Manager.Infrastructure.Interfaces;
using Common.Application.Interfaces;

namespace TrackHub.Manager.Infrastructure.ManagerDB.Writers;

public sealed class AccountWriter(IApplicationDbContext context, ICurrentPrincipal principal) : IAccountWriter
{
    // An account whose first user could not be created is finished by the next attempt instead of duplicated.
    public async Task<Guid?> FindWithoutUsersAsync(string name, CancellationToken cancellationToken)
        => await context.Accounts
            .Where(a => a.Name == name
                && a.Status != (short)AccountStatus.Cancelled && a.Status != (short)AccountStatus.Archived
                && !context.Users.Any(u => u.AccountId == a.AccountId))
            .OrderBy(a => a.AccountId)
            .Select(a => (Guid?)a.AccountId)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<AccountVm> CreateAccountAsync(AccountDto accountDto, CancellationToken cancellationToken)
    {
        var account = new Account(
            accountDto.Name,
            accountDto.Description,
            accountDto.TypeId,
            accountDto.Active);

        account.TimeZoneId = AccountTimeZone.Normalize(accountDto.TimeZoneId);
        // The region is stored even when defaulted, so a later change of default never moves an account.
        var region = accountDto.Region is { } requested ? AccountRegion.Normalize(requested) : AccountRegion.Default;
        account.Region = new AccountRegionRow(account.AccountId, region.CountryCode, region.CurrencyCode, region.VolumeUnit);
        await context.Accounts.AddAsync(account, cancellationToken);
        AddAuditEvent(account.AccountId, "CreateAccount", $"{account.AccountId}", null, Describe(account));
        await context.SaveChangesAsync(cancellationToken);

        return new AccountVm(
            account.AccountId,
            account.Name,
            account.Description,
            (AccountType)account.Type,
            account.Type,
            (AccountStatus)account.Status,
            account.Status,
            account.Active,
            account.TimeZoneId,
            account.LastModified, account.Version)
        { Region = region };
    }

    public async Task UpdateAccountAsync(UpdateAccountDto accountDto, CancellationToken cancellationToken)
    {
        var account = await context.Accounts.AsTracking().Include(a => a.Region).FirstOrDefaultAsync(a => a.AccountId == accountDto.AccountId, cancellationToken)
            ?? throw new NotFoundException(nameof(Account), $"{accountDto.AccountId}");

        RowVersion.Expect(context.Accounts, account, accountDto.ExpectedVersion);

        var previous = Describe(account);
        account.Name = accountDto.Name;
        account.Description = accountDto.Description;
        account.Type = accountDto.TypeId;
        // A blank zone keeps the current one: the field is optional on the wire.
        account.TimeZoneId = AccountTimeZone.Normalize(accountDto.TimeZoneId, account.TimeZoneId);
        if (accountDto.Region is { } requested)
        {
            var region = AccountRegion.Normalize(requested);
            account.Region ??= new AccountRegionRow(account.AccountId, region.CountryCode, region.CurrencyCode, region.VolumeUnit);
            (account.Region.CountryCode, account.Region.CurrencyCode, account.Region.VolumeUnit) = (region.CountryCode, region.CurrencyCode, region.VolumeUnit);
        }

        // The legacy `active` flag cannot change lifecycle state; that requires ChangeAccountStatus.
        // Active stays the derived read of the unchanged Status so updateAccount can never move an
        // account out of, or into, the operational band {Trial, Active}.
        account.Active = ((AccountStatus)account.Status).IsOperational();

        AddAuditEvent(account.AccountId, "UpdateAccount", $"{account.AccountId}", previous, Describe(account));
        await context.SaveChangesAsync(cancellationToken);
    }

    private void AddAuditEvent(Guid accountId, string action, string resourceId, string? oldValuesJson, string? newValuesJson)
        => context.AuditEvents.Add(AuditTrail.Create(principal, accountId, action, "Account", resourceId, oldValuesJson, newValuesJson));

    private static string Describe(Account account)
        => $$"""{"name":{{AuditJson.Quote(account.Name)}},"type":{{account.Type}},"status":{{account.Status}},"timeZoneId":{{AuditJson.Quote(account.TimeZoneId)}},"region":{{AuditJson.Quote(account.Region is { } r ? $"{r.CountryCode} {r.CurrencyCode} {r.VolumeUnit}" : null)}}}""";
}
