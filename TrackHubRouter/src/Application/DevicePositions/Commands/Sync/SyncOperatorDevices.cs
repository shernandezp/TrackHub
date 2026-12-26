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
using Ardalis.GuardClauses;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using TrackHub.Router.Domain.Constants;
using TrackHub.Router.Domain.Enumerators;
using TrackHub.Router.Domain.Exceptions;
using TrackHub.Router.Domain.Extensions;
using TrackHub.Router.Domain.Models;

namespace TrackHub.Router.Application.DevicePositions.Commands.Sync;

// In-process only (no [Authorize]); reached two ways. (1) The SyncWorker's device-sync loop, under
// a global syncworker_client identity with no account claim. (2) TriggerOperatorSyncCommand, the
// manual "sync now" user feature — that command carries a TOP-LEVEL AccountId which the guard still
// enforces, and its handler rejects an operator belonging to a different account before dispatching
// here, so this opt-out does not leave the user path open. The account rides inside OperatorVm.
[AllowCrossAccount("SyncWorker device-sync loop: one global syncworker_client identity enumerates every account's operators and pushes each one's device catalog, so the OperatorVm's AccountId is by definition not the worker's own (it has none). The manual-sync entry point stays guarded by TriggerOperatorSyncCommand's own top-level AccountId.")]
public readonly record struct SyncOperatorDevicesCommand(
    OperatorVm Operator,
    string TriggerType,
    string? CorrelationId = null,
    bool ResetDeviceCatalog = false,
    bool AutoAssignNewDevices = true) : IRequest<OperatorRunOutcome>;

public class SyncOperatorDevicesCommandHandler(
    IConfiguration configuration,
    IDeviceRegistry deviceRegistry,
    IDeviceSyncWriter deviceSyncWriter,
    ISyncTelemetryRecorder recorder, // unchanged runs and checks are folded by the worker
    IAlertEventWriter alertWriter,
    IOperatorSyncLock syncLock,
    IProviderCapabilityCatalog capabilityCatalog,
    ILogger<SyncOperatorDevicesCommandHandler> logger) : IRequestHandler<SyncOperatorDevicesCommand, OperatorRunOutcome>
{
    private string? EncryptionKey { get; } = configuration["AppSettings:EncryptionKey"];

    public async Task<OperatorRunOutcome> Handle(SyncOperatorDevicesCommand request, CancellationToken cancellationToken)
    {
        Guard.Against.Null(EncryptionKey, message: "Credential key not found.");
        if (request.Operator.Credential is null)
        {
            logger.LogWarning(
                "Device sync skipped for operator {OperatorId} (account {AccountId}): no stored credential. Correlation {CorrelationId}.",
                request.Operator.OperatorId, request.Operator.AccountId, request.CorrelationId);
            return OperatorRunOutcome.Skipped;
        }

        // A provider that declares no DeviceCatalog is a DECLARED capability gap, not a failure —
        // its devices are registered manually in the UI. The background loop skips quietly (no
        // FAILED run, no OFFLINE health mark, no recurring alert); a manual "sync now" gets the
        // client-facing provider-limitation error instead.
        var protocol = (ProtocolType)request.Operator.ProtocolTypeId;
        if (!capabilityCatalog.Supports(protocol, ProviderCapability.DeviceCatalog))
        {
            if (request.TriggerType == "MANUAL")
            {
                throw new ProviderCapabilityNotSupportedException(protocol, ProviderCapability.DeviceCatalog);
            }

            logger.LogDebug(
                "Device sync skipped for operator {OperatorId} (account {AccountId}): provider {Protocol} declares no device catalog.",
                request.Operator.OperatorId, request.Operator.AccountId, protocol);
            return OperatorRunOutcome.Skipped;
        }

        // Serialize per operator: a manual "sync now" and the background sync loop (or two manual
        // triggers) must not run concurrently for the same operator, or the ResetDeviceCatalog
        // wipe/rebuild races.
        using var operatorGate = await syncLock.AcquireAsync(request.Operator.OperatorId, cancellationToken);

        var startedAt = DateTimeOffset.UtcNow;
        var correlationId = request.CorrelationId ?? Guid.NewGuid().ToString();
        var result = "SUCCEEDED";
        string? errorCode = null;
        string? errorMessage = null;
        var devices = Array.Empty<DeviceVm>();
        var counts = default(DeviceSyncCountsVm);
        var providerReached = false;
        DateTimeOffset? providerCompletedAt = null;

        try
        {
            var reader = deviceRegistry.GetReader((ProtocolType)request.Operator.ProtocolTypeId);
            await reader.Init(request.Operator.Credential.Value.Decrypt(EncryptionKey), cancellationToken);
            devices = (await reader.GetDevicesAsync(cancellationToken))?.ToArray() ?? [];
            providerReached = true;
            providerCompletedAt = DateTimeOffset.UtcNow;

            var dtos = devices.Select(d => new SynchronizedDeviceDto(
                AccountId: request.Operator.AccountId,
                OperatorId: request.Operator.OperatorId,
                Serial: d.Serial,
                Name: d.Name,
                Identifier: d.Identifier,
                ProviderDisplayName: d.ProviderDisplayName ?? d.Name,
                DeviceTypeId: d.DeviceTypeId,
                Description: null,
                ProviderMetadataHash: d.ProviderMetadataHash,
                ProviderStatus: d.ProviderStatus));

            // Manager reconciles the catalog in one unit of work (a reset re-detects ignored devices
            // there, nothing is wiped) and returns the counts; the Router records the run.
            counts = await deviceSyncWriter.SynchronizeAsync(
                request.Operator.AccountId,
                request.Operator.OperatorId,
                dtos,
                correlationId,
                request.TriggerType,
                request.AutoAssignNewDevices,
                request.ResetDeviceCatalog,
                cancellationToken);
        }
        catch (Exception ex)
        {
            result = "FAILED";
            errorCode = NonRoutableHostException.Caused(ex) ? RouterErrorCodes.ProviderHostNotAllowed : ex.GetType().Name;
            errorMessage = ex.Message;
            logger.LogError(ex, "Device sync failed for operator {OperatorId} (account {AccountId}).",
                request.Operator.OperatorId, request.Operator.AccountId);
        }

        // Single sync-run writer: the Router records exactly one run per attempt, with
        // identical field completeness for success (Manager's counts) and failure (counts default to
        // zero, DevicesSeen reflects what the provider returned before the failure). Best-effort:
        // telemetry failures never fail the sync itself.
        var succeeded = result == "SUCCEEDED";
        logger.LogInformation(
            "Device sync {Result} for operator {OperatorId} (account {AccountId}): {Seen} seen, {Added} added, {Updated} updated, {Removed} removed in {ElapsedMs} ms. Trigger {TriggerType}, correlation {CorrelationId}.",
            result, request.Operator.OperatorId, request.Operator.AccountId,
            succeeded ? counts.DevicesSeen : devices.Length, counts.DevicesAdded, counts.DevicesUpdated, counts.DevicesRemoved,
            (int)(DateTimeOffset.UtcNow - startedAt).TotalMilliseconds, request.TriggerType, correlationId);
        try
        {
            var run = new OperatorSyncRunDto(
                AccountId: request.Operator.AccountId,
                OperatorId: request.Operator.OperatorId,
                TriggerType: request.TriggerType,
                Result: result,
                StartedAt: startedAt,
                CompletedAt: DateTimeOffset.UtcNow,
                DevicesSeen: succeeded ? counts.DevicesSeen : devices.Length,
                DevicesAdded: counts.DevicesAdded,
                DevicesUpdated: counts.DevicesUpdated,
                DevicesRemoved: counts.DevicesRemoved,
                DevicesIgnored: counts.DevicesIgnored,
                PositionsRead: 0,
                PositionsAccepted: 0,
                PositionsRejected: 0,
                ErrorCode: errorCode,
                ErrorMessage: errorMessage,
                CorrelationId: correlationId);
            await recorder.RecordSyncRunAsync(SyncRunKind.Device, run, cancellationToken);

            // Every sync attempt IS a connectivity observation: reaching the provider proves the
            // operator is up, failing to reach it proves it is not. Recording it here keeps the
            // derived Health status meaningful for accounts that only sync manually (no
            // background worker / gps.integration required). Uses the Router's service identity —
            // recordOperatorHealth is ServiceClient-only.
            var checkCompletedAt = providerCompletedAt ?? DateTimeOffset.UtcNow;
            await recorder.RecordHealthCheckAsync(new OperatorHealthCheckDto(
                AccountId: request.Operator.AccountId,
                OperatorId: request.Operator.OperatorId,
                CheckType: OperatorHealthCheckTypes.DeviceSync,
                Status: providerReached ? "HEALTHY" : "OFFLINE",
                LatencyMs: (int)(checkCompletedAt - startedAt).TotalMilliseconds,
                StartedAt: startedAt,
                CompletedAt: checkCompletedAt,
                ErrorCode: providerReached ? null : errorCode,
                ErrorMessage: providerReached ? null : errorMessage,
                RetryCount: 0,
                CorrelationId: correlationId), request.TriggerType, request.Operator.HealthStatus, cancellationToken);

            if (succeeded)
            {
                await recorder.ResolveSyncAlertAsync(SyncRunKind.Device, run, "GpsOperatorDeviceSyncFailed", request.Operator.LastManualSyncAt, cancellationToken);
            }
            else
            {
                await alertWriter.RecordAsync(new AlertEventDto(
                    AccountId: request.Operator.AccountId,
                    EventType: "GpsOperatorDeviceSyncFailed",
                    Severity: "Warning",
                    SourceModule: "TrackHub.Router.SyncWorker",
                    ResourceType: "Operator",
                    ResourceId: request.Operator.OperatorId.ToString(),
                    Status: "Open",
                    PayloadJson: System.Text.Json.JsonSerializer.Serialize(new { errorCode, message = errorMessage ?? "Device sync failed" }),
                    DeduplicationKey: $"device-sync-failed:{request.Operator.OperatorId}"), cancellationToken);
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to record device-sync telemetry for operator {OperatorId}.",
                request.Operator.OperatorId);
        }

        return succeeded ? OperatorRunOutcome.Succeeded : OperatorRunOutcome.Failed;
    }
}
