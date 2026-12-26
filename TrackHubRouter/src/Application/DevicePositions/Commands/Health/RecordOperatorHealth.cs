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

using Common.Application.Attributes;
using Common.Domain.Http;
using System.Diagnostics;
using Ardalis.GuardClauses;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using TrackHub.Router.Domain.Constants;
using TrackHub.Router.Domain.Enumerators;
using TrackHub.Router.Domain.Extensions;
using TrackHub.Router.Domain.Models;

namespace TrackHub.Router.Application.DevicePositions.Commands.Health;

// In-process only (no [Authorize]): the SyncWorker's operator-health loop dispatches it. The
// account rides inside OperatorVm, so the account-scope resolver sees it and the worker — which runs
// entirely under client credentials (AuthorityServer:IsService) and therefore has no account claim —
// would fail closed without this declaration.
[AllowCrossAccount("SyncWorker operator-health loop: one global syncworker_client identity enumerates every account's operators and probes them in turn, so the OperatorVm's AccountId is by definition not the worker's own (it has none).")]
public readonly record struct RecordOperatorHealthCommand(
    OperatorVm Operator,
    string CheckType = OperatorHealthCheckTypes.Ping) : IRequest<OperatorRunOutcome>;

public class RecordOperatorHealthCommandHandler(
    IConfiguration configuration,
    IConnectivityRegistry connectivityRegistry,
    ISyncTelemetryRecorder recorder, // unchanged checks are folded by the worker
    IAlertEventWriter alertWriter,
    IProviderCapabilityCatalog capabilityCatalog,
    ILogger<RecordOperatorHealthCommandHandler> logger) : IRequestHandler<RecordOperatorHealthCommand, OperatorRunOutcome>
{
    private string? EncryptionKey { get; } = configuration["AppSettings:EncryptionKey"];

    public async Task<OperatorRunOutcome> Handle(RecordOperatorHealthCommand request, CancellationToken cancellationToken)
    {
        Guard.Against.Null(EncryptionKey, message: "Credential key not found.");
        if (request.Operator.Credential is null)
        {
            return OperatorRunOutcome.Skipped;
        }

        // A provider that declares no ConnectivityPing is a DECLARED capability gap, not an
        // outage — probing it would fabricate OFFLINE marks and critical alerts for a limitation
        // of the provider's API. The health loop skips it quietly.
        var protocol = (ProtocolType)request.Operator.ProtocolTypeId;
        if (!capabilityCatalog.Supports(protocol, ProviderCapability.ConnectivityPing))
        {
            logger.LogDebug(
                "Health probe skipped for operator {OperatorId} (account {AccountId}): provider {Protocol} declares no connectivity ping.",
                request.Operator.OperatorId, request.Operator.AccountId, protocol);
            return OperatorRunOutcome.Skipped;
        }

        var startedAt = DateTimeOffset.UtcNow;
        var correlationId = Guid.NewGuid().ToString();
        var stopwatch = Stopwatch.StartNew();
        var status = "HEALTHY";
        string? errorCode = null;
        string? errorMessage = null;
        var previousStatus = request.Operator.HealthStatus;

        try
        {
            var tester = connectivityRegistry.GetTester((ProtocolType)request.Operator.ProtocolTypeId);
            await tester.Ping(request.Operator.Credential.Value.Decrypt(EncryptionKey), cancellationToken);
        }
        catch (Exception ex)
        {
            status = "OFFLINE";
            errorCode = NonRoutableHostException.Caused(ex) ? RouterErrorCodes.ProviderHostNotAllowed : ex.GetType().Name; // the device sync's code for a refused host
            errorMessage = ex.Message;
            logger.LogWarning(ex, "Operator {OperatorId} connectivity probe failed.", request.Operator.OperatorId);
        }
        finally
        {
            stopwatch.Stop();
        }

        try
        {
            await recorder.RecordHealthCheckAsync(new OperatorHealthCheckDto(
                AccountId: request.Operator.AccountId,
                OperatorId: request.Operator.OperatorId,
                CheckType: request.CheckType,
                Status: status,
                LatencyMs: (int)stopwatch.ElapsedMilliseconds,
                StartedAt: startedAt,
                CompletedAt: DateTimeOffset.UtcNow,
                ErrorCode: errorCode,
                ErrorMessage: errorMessage,
                RetryCount: 0,
                CorrelationId: correlationId), SyncRecordValues.AutomaticTrigger, previousStatus, cancellationToken);

            if (status == "OFFLINE")
            {
                await alertWriter.RecordAsync(new AlertEventDto(
                    AccountId: request.Operator.AccountId,
                    EventType: "GpsOperatorOffline",
                    Severity: "Critical",
                    SourceModule: "TrackHub.Router.SyncWorker",
                    ResourceType: "Operator",
                    ResourceId: request.Operator.OperatorId.ToString(),
                    Status: "Open",
                    PayloadJson: BuildAlertPayload(errorCode, errorMessage ?? "Operator connectivity probe failed"),
                    DeduplicationKey: $"operator-offline:{request.Operator.OperatorId}"), cancellationToken);
            }
            else if (!string.Equals(previousStatus, "HEALTHY", StringComparison.OrdinalIgnoreCase)
                     && !string.IsNullOrEmpty(previousStatus))
            {
                // Recovery closes the outage alert and records itself once, already resolved: an
                // informational event nobody has to act on.
                await alertWriter.ResolveAsync(request.Operator.AccountId, "Operator", request.Operator.OperatorId.ToString(), ["GpsOperatorOffline"], cancellationToken);
                await alertWriter.RecordAsync(new AlertEventDto(
                    AccountId: request.Operator.AccountId,
                    EventType: "GpsOperatorRecovered",
                    Severity: "Info",
                    SourceModule: "TrackHub.Router.SyncWorker",
                    ResourceType: "Operator",
                    ResourceId: request.Operator.OperatorId.ToString(),
                    Status: "Resolved",
                    PayloadJson: BuildAlertPayload(null, "Operator connectivity restored"),
                    DeduplicationKey: $"operator-recovered:{request.Operator.OperatorId}:{startedAt.UtcTicks}"), cancellationToken);
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to record health check for operator {OperatorId}.", request.Operator.OperatorId);
        }

        return status == "HEALTHY" ? OperatorRunOutcome.Succeeded : OperatorRunOutcome.Failed;
    }

    private static string BuildAlertPayload(string? errorCode, string? message)
    {
        return System.Text.Json.JsonSerializer.Serialize(new
        {
            errorCode,
            message
        });
    }
}
