using Common.Domain.Time;
using Common.Application.Interfaces;
using Common.Domain.Constants;
using TrackHub.Reporting.Domain.Interfaces;
using TrackHub.Reporting.Domain.Interfaces.Factory;
using TrackHub.Reporting.Domain.Interfaces.Manager;
using TrackHub.Reporting.Domain.Interfaces.Telemetry;
using TrackHub.Reporting.Domain.Models;
using TrackHub.Reporting.Domain.Options;
using TrackHub.Reporting.Domain.Records;

namespace TrackHub.Reporting.Application.Report.Factory.Gps;

public sealed class GpsSyncStatisticsReport(
    IUser user,
    IAccountFeatureReader features,
    IGpsManagerReader manager,
    IGpsTelemetryReader telemetry,
    ReportingLimitsOptions limits,
    IAccountTimeZoneResolver? zones = null) : IReport
{
    public string ReportCode => Reports.GpsSyncStatistics;

    public async Task<ReportDataset> GetDatasetAsync(FilterDto filters, CancellationToken cancellationToken)
    {
        var accountId = await GpsReportSupport.RequireAccountAsync(user, features, FeatureKeys.GpsIntegration, cancellationToken);
        var take = GpsReportSupport.ResolveTake(filters, limits);
        var filtered = await GpsReportSupport.DrainSyncRunsAsync(telemetry, accountId, null, filters, take, cancellationToken);
        var operators = (await manager.GetOperatorsAsync(cancellationToken))
            .ToDictionary(o => o.OperatorId, o => o.Name);

        var calendar = await (zones ?? UtcAccountTimeZoneResolver.Instance).ResolveAsync(accountId, cancellationToken);
        var rows = filtered
            .GroupBy(r => new { Date = calendar.StartOf(calendar.DateOf(r.StartedAt)), r.OperatorId })
            .Select(g =>
            {
                // Telemetry's OperatorSyncResult enum travels as SUCCEEDED / PARTIALLY_SUCCEEDED on the wire.
                // A summary row stands for several runs, so every figure is weighted by attempts
                var runs = g.Sum(x => x.Attempts);
                var successes = g
                    .Where(x => string.Equals(x.Result, "SUCCEEDED", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(x.Result, "PARTIALLY_SUCCEEDED", StringComparison.OrdinalIgnoreCase))
                    .Sum(x => x.Attempts);
                var completed = g.Where(x => x.CompletedAt.HasValue).ToArray();
                var completedRuns = completed.Sum(x => x.Attempts);
                return new GpsSyncStatisticsRowVm(
                    g.Key.Date,
                    operators.TryGetValue(g.Key.OperatorId, out var n) ? n : g.Key.OperatorId.ToString(),
                    runs,
                    successes,
                    runs - successes,
                    completedRuns > 0 ? completed.Sum(x => (x.CompletedAt!.Value - x.StartedAt).TotalMilliseconds * x.Attempts) / completedRuns : 0,
                    g.Sum(x => x.PositionsAccepted));
            })
            .OrderBy(r => r.Date)
            .ThenBy(r => r.Operator)
            .ToList();
        return ReportDataset.Create(filters, rows);
    }
}
