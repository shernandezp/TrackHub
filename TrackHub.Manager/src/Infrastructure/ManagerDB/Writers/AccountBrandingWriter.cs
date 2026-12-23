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

using Common.Application.Interfaces;
using TrackHub.Manager.Domain.Constants;
using TrackHub.Manager.Infrastructure.Entities;
using TrackHub.Manager.Infrastructure.Interfaces;
using TrackHub.Manager.Infrastructure.ManagerDB.Readers;

namespace TrackHub.Manager.Infrastructure.ManagerDB.Writers;

public sealed class AccountBrandingWriter(IApplicationDbContext context, ICurrentPrincipal principal)
    : AccountScopedDataAccess(context, principal), IAccountBrandingWriter
{
    public async Task<AccountBrandingVm> UpsertBrandingAsync(AccountBrandingDto branding, CancellationToken cancellationToken)
    {
        var accountId = RequireAccountWriteAccess(branding.AccountId);

        if (branding.LogoDocumentId is { } logoId
            && !await Context.Documents.AnyAsync(d => d.DocumentId == logoId && d.AccountId == accountId
                && (d.Status == DocumentStatuses.Active || d.Status == DocumentStatuses.Expired
                    // A logo still awaiting its scan is saved; it is served once the scan clears it
                    || d.Status == DocumentStatuses.Uploaded && (d.ScanStatus == DocumentScanStatuses.Pending || d.ScanStatus == DocumentScanStatuses.Quarantined)), cancellationToken))
        {
            throw new NotFoundException(nameof(Document), logoId.ToString());
        }

        var newValuesJson = BrandingJson(branding.DisplayName, branding.LogoDocumentId, branding.PrimaryColor, branding.ReportHeader);

        var existing = await Context.AccountBrandings
            .AsTracking()
            .FirstOrDefaultAsync(b => b.AccountId == accountId, cancellationToken);

        // A replaced logo, and an upload abandoned for a day, are referenced by nothing.
        var previousLogoId = existing?.LogoDocumentId;
        var abandonedBefore = DateTimeOffset.UtcNow.AddDays(-1);
        var unreferenced = await Context.Documents.AsTracking()
            .Where(d => d.AccountId == accountId && d.OwnerEntityType == AccountBrandingReader.BrandingDocumentOwnerType
                && d.DocumentId != branding.LogoDocumentId && d.Status != DocumentStatuses.Deleted
                && (d.DocumentId == previousLogoId || d.Created < abandonedBefore))
            .ToListAsync(cancellationToken);
        foreach (var document in unreferenced)
        {
            document.Status = DocumentStatuses.Deleted;
        }

        string? oldValuesJson;
        if (existing is null)
        {
            existing = new AccountBranding(accountId, branding.DisplayName, branding.LogoDocumentId, branding.PrimaryColor, branding.ReportHeader);
            await Context.AccountBrandings.AddAsync(existing, cancellationToken);
            oldValuesJson = null;
        }
        else
        {
            oldValuesJson = BrandingJson(existing.DisplayName, existing.LogoDocumentId, existing.PrimaryColor, existing.ReportHeader);
            existing.DisplayName = branding.DisplayName;
            existing.LogoDocumentId = branding.LogoDocumentId;
            existing.PrimaryColor = branding.PrimaryColor;
            existing.ReportHeader = branding.ReportHeader;
        }

        AddAuditEvent(accountId, "BrandingChanged", "AccountBranding", accountId.ToString(), oldValuesJson, newValuesJson);

        await Context.SaveChangesAsync(cancellationToken);

        return new AccountBrandingVm(
            existing.AccountId, existing.DisplayName, existing.LogoDocumentId,
            existing.PrimaryColor, existing.ReportHeader, existing.LastModified);
    }

    private static string BrandingJson(string displayName, Guid? logoDocumentId, string primaryColor, string? reportHeader)
        => $"{{\"displayName\":{Quote(displayName)},\"logoDocumentId\":{Quote(logoDocumentId?.ToString())},"
           + $"\"primaryColor\":{Quote(primaryColor)},\"reportHeader\":{Quote(reportHeader)}}}";
}
