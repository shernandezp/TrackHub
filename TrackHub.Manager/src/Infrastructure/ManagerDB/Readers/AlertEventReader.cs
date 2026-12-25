using TrackHub.Manager.Domain.Constants;
using Common.Application.Interfaces;
using TrackHub.Manager.Infrastructure.Interfaces;

namespace TrackHub.Manager.Infrastructure.ManagerDB.Readers;

public sealed class AlertEventReader(IApplicationDbContext context, ICurrentPrincipal principal, IVisibleTransporterReader visibleTransporters) : AccountScopedDataAccess(context, principal), IAlertEventReader
{
    private static int PageSize(int take) => Math.Clamp(take <= 0 ? 50 : take, 1, 500);
    private static int Offset(int skip) => Math.Max(0, skip);

    public async Task<AlertEventsPageVm> GetAlertEventsAsync(Guid accountId, AlertEventFilter filter, int skip, int take, CancellationToken cancellationToken)
    {
        var query = (await VisibleEventsAsync(accountId, cancellationToken))
            .Where(x => (!filter.From.HasValue || x.LastSeenAt >= filter.From) && (!filter.To.HasValue || x.FirstSeenAt <= filter.To));
        if (!string.IsNullOrWhiteSpace(filter.Status))
        {
            query = query.Where(x => x.Status == filter.Status);
        }
        if (!string.IsNullOrWhiteSpace(filter.Severity))
        {
            query = query.Where(x => x.Severity == filter.Severity);
        }
        if (!string.IsNullOrWhiteSpace(filter.SourceModule))
        {
            query = query.Where(x => x.SourceModule == filter.SourceModule);
        }
        if (filter.EventTypes is { Count: > 0 } eventTypes)
        {
            query = query.Where(x => eventTypes.Contains(x.EventType));
        }

        // FirstSeenAt, not LastSeenAt: a repeat folds into the open row and moves LastSeenAt, which
        // would shuffle rows between pages while an operator is paging.
        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(x => x.FirstSeenAt).ThenBy(x => x.AlertEventId)
            .Skip(Offset(skip)).Take(PageSize(take))
            .Select(x => new AlertEventVm(x.AlertEventId, x.AccountId, x.EventType, x.Severity, x.SourceModule, x.ResourceType, x.ResourceId, x.Status, x.FirstSeenAt, x.LastSeenAt, x.Created, x.PayloadJson, x.DeduplicationKey, x.LastModified, null))
            .ToListAsync(cancellationToken);
        return new AlertEventsPageVm(await WithResourceNamesAsync(items, cancellationToken), totalCount);
    }

    public async Task<IReadOnlyCollection<AlertSeverityCountVm>> CountOpenBySeverityAsync(Guid accountId, CancellationToken cancellationToken)
        => await (await VisibleEventsAsync(accountId, cancellationToken))
            .Where(x => x.Status == AlertStatuses.Open)
            .GroupBy(x => x.Severity)
            .Select(g => new AlertSeverityCountVm(g.Key, g.Count()))
            .ToListAsync(cancellationToken);

    // The resource every alert is about, by name, so the list never shows a bare id. Manager's own records are
    // named from their tables, which stay current after a rename; resources other modules own are named from the
    // payload their producer wrote, which carries the display names it had at hand.
    private async Task<IReadOnlyCollection<AlertEventVm>> WithResourceNamesAsync(List<AlertEventVm> items, CancellationToken cancellationToken)
    {
        if (items.Count == 0)
        {
            return items;
        }

        var payloads = items.ToDictionary(x => x.AlertEventId, x => ParsePayload(x.PayloadJson));
        var names = await OwnRecordNamesAsync(items, payloads, cancellationToken);

        return items.Select(x =>
        {
            var name = names.GetValueOrDefault(NameKey(x, payloads[x.AlertEventId])) ?? PayloadName(payloads[x.AlertEventId]);
            return name is null ? x : x with { ResourceName = name };
        }).ToList();
    }

    private const string StaffQualificationResource = "StaffQualification";
    private const string LegacyQualificationResource = "DriverQualification";
    private const string DeviceResource = "SynchronizedDevice";

    private static readonly string[] PayloadNameKeys = ["tripCode", "geofenceName", "name", "subject", "channel", "serial"];

    private static string NameKey(AlertEventVm item, IReadOnlyDictionary<string, string> payload) => item.ResourceType switch
    {
        DeviceResource => $"{DeviceResource}:{payload.GetValueOrDefault("operatorid")}:{payload.GetValueOrDefault("identifier")}",
        LegacyQualificationResource => $"{StaffQualificationResource}:{item.ResourceId}",
        _ => $"{item.ResourceType}:{item.ResourceId}",
    };

    private async Task<Dictionary<string, string>> OwnRecordNamesAsync(
        List<AlertEventVm> items, IReadOnlyDictionary<Guid, IReadOnlyDictionary<string, string>> payloads, CancellationToken cancellationToken)
    {
        List<Guid> Ids(params string[] types) => [.. items
            .Where(x => types.Contains(x.ResourceType))
            .Select(x => Guid.TryParse(x.ResourceId, out var id) ? id : Guid.Empty)
            .Where(id => id != Guid.Empty)
            .Distinct()];

        var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        void Add(string type, string id, string? name)
        {
            if (!string.IsNullOrWhiteSpace(name))
            {
                names[$"{type}:{id}"] = name;
            }
        }

        if (Ids("Transporter") is { Count: > 0 } transporters)
        {
            foreach (var t in await Context.Transporters.Where(t => transporters.Contains(t.TransporterId)).Select(t => new { t.TransporterId, t.Name }).ToListAsync(cancellationToken))
            {
                Add("Transporter", t.TransporterId.ToString(), t.Name);
            }
        }
        if (Ids("Operator") is { Count: > 0 } operators)
        {
            foreach (var o in await Context.Operators.Where(o => operators.Contains(o.OperatorId)).Select(o => new { o.OperatorId, o.Name }).ToListAsync(cancellationToken))
            {
                Add("Operator", o.OperatorId.ToString(), o.Name);
            }
        }
        if (Ids("Document") is { Count: > 0 } documents)
        {
            foreach (var d in await Context.Documents.Where(d => documents.Contains(d.DocumentId)).Select(d => new { d.DocumentId, d.Title, d.FileName }).ToListAsync(cancellationToken))
            {
                Add("Document", d.DocumentId.ToString(), string.IsNullOrWhiteSpace(d.Title) ? d.FileName : d.Title);
            }
        }
        if (Ids(StaffQualificationResource, LegacyQualificationResource) is { Count: > 0 } qualifications)
        {
            var rows = await Context.StaffQualifications.Where(q => qualifications.Contains(q.StaffQualificationId))
                .Join(Context.StaffMembers, q => q.StaffId, s => s.StaffId, (q, s) => new { q.StaffQualificationId, s.Name, q.QualificationType })
                .ToListAsync(cancellationToken);
            foreach (var q in rows)
            {
                Add(StaffQualificationResource, q.StaffQualificationId.ToString(), $"{q.Name} · {q.QualificationType}");
            }
        }

        var devices = items.Where(x => x.ResourceType == DeviceResource)
            .Select(x => (Operator: Guid.TryParse(payloads[x.AlertEventId].GetValueOrDefault("operatorid"), out var o) ? o : Guid.Empty,
                Identifier: int.TryParse(payloads[x.AlertEventId].GetValueOrDefault("identifier"), out var i) ? i : (int?)null))
            .Where(d => d.Operator != Guid.Empty && d.Identifier is not null)
            .Distinct()
            .ToList();
        if (devices.Count > 0)
        {
            var operatorIds = devices.Select(d => d.Operator).Distinct().ToList();
            var identifiers = devices.Select(d => d.Identifier!.Value).Distinct().ToList();
            foreach (var d in await Context.Devices.Where(d => operatorIds.Contains(d.OperatorId) && identifiers.Contains(d.Identifier))
                         .Select(d => new { d.OperatorId, d.Identifier, d.Name }).ToListAsync(cancellationToken))
            {
                Add(DeviceResource, $"{d.OperatorId}:{d.Identifier}", d.Name);
            }
        }

        return names;
    }

    private static string? PayloadName(IReadOnlyDictionary<string, string> payload)
        => PayloadNameKeys.Select(k => payload.GetValueOrDefault(k.ToLowerInvariant())).FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));

    // Producers serialize with camelCase or PascalCase; only top-level string and number values can be a name.
    private static IReadOnlyDictionary<string, string> ParsePayload(string? json)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(json) || json[0] != '{')
        {
            return values;
        }

        try
        {
            using var document = System.Text.Json.JsonDocument.Parse(json);
            foreach (var property in document.RootElement.EnumerateObject())
            {
                var text = property.Value.ValueKind switch
                {
                    System.Text.Json.JsonValueKind.String => property.Value.GetString(),
                    System.Text.Json.JsonValueKind.Number => property.Value.GetRawText(),
                    _ => null,
                };
                if (!string.IsNullOrWhiteSpace(text))
                {
                    values[property.Name.ToLowerInvariant()] = text;
                }
            }
        }
        catch (System.Text.Json.JsonException)
        {
        }

        return values;
    }

    private async Task<IQueryable<Entities.AlertEvent>> VisibleEventsAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var scopedAccountId = RequireAccountAccess(accountId);
        var query = Context.AlertEvents.Where(x => x.AccountId == scopedAccountId);

        // Alert-feed visibility follows the source resource: non-privileged users see
        // transporter-mapped events for their group-visible transporters only; events without a
        // group-mappable resource (account-level events such as credential expiry) stay visible to
        // administrators/managers only.
        if (!IsPrivileged)
        {
            if (Principal.PrincipalType != PrincipalType.User || !Principal.UserId.HasValue)
            {
                return query.Where(_ => false);
            }

            var visibleIds = await visibleTransporters.GetVisibleTransporterIdsAsync(Principal.UserId.Value, scopedAccountId, cancellationToken);
            var visibleKeys = visibleIds.Select(id => id.ToString()).ToList();
            query = query.Where(x => x.ResourceType == "Transporter" && visibleKeys.Contains(x.ResourceId));
        }

        return query;
    }
}
