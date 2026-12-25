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

using System.Text.Json;

namespace TrackHub.TripManagement.Infrastructure.ManagerApi;

/// <summary>
/// Emits trip alert events to Manager's <c>recordAlertEvent</c> under the service's own
/// <c>trip_client</c> identity (never the caller's token). Event-type and severity literals are
/// supplied by the caller and must match Manager's AlertEventTypes/AlertSeverities catalogs.
/// </summary>
public class AlertEmitter(IGraphQLClientFactory graphQLClient)
    : GraphQLService(graphQLClient.CreateClient(Clients.Manager, asService: true)), IAlertEmitter
{
    internal const string RecordAlertEventMutation = @"
                mutation($command: RecordAlertEventCommandInput!) {
                    recordAlertEvent(command: $command) { alertEventId }
                }";

    internal const string ResolveAlertEventsMutation = @"
                mutation($command: ResolveAlertEventsCommandInput!) {
                    resolveAlertEvents(command: $command)
                }";

    private static readonly JsonSerializerOptions PayloadOptions = new(JsonSerializerDefaults.Web);

    public Task EmitAsync(string eventType, string severity, string deduplicationKey, TripAlertDto alert, CancellationToken cancellationToken)
        => SendAsync(eventType, severity, deduplicationKey, alert, "Open", cancellationToken);

    public Task ResolveAsync(string eventType, string severity, string deduplicationKey, TripAlertDto alert, CancellationToken cancellationToken)
        => SendAsync(eventType, severity, deduplicationKey, alert, "Resolved", cancellationToken);

    public async Task ResolveForTripAsync(Guid accountId, Guid tripId, IReadOnlyCollection<string> eventTypes, CancellationToken cancellationToken)
        => await MutationAsync<object>(new GraphQLRequest
        {
            Query = ResolveAlertEventsMutation,
            Variables = new { command = new { accountId, resourceType = TripSharing.ResourceType, resourceId = tripId.ToString(), eventTypes } }
        }, cancellationToken);

    private async Task SendAsync(string eventType, string severity, string deduplicationKey, TripAlertDto alert, string status, CancellationToken cancellationToken)
    {
        var request = new GraphQLRequest
        {
            Query = RecordAlertEventMutation,
            Variables = new
            {
                command = new
                {
                    alertEvent = new
                    {
                        accountId = alert.AccountId,
                        eventType,
                        severity,
                        sourceModule = TripSharing.SourceModule,
                        resourceType = TripSharing.ResourceType,
                        resourceId = alert.TripId.ToString(),
                        status,
                        payloadJson = JsonSerializer.Serialize(new
                        {
                            alert.AccountId,
                            alert.TripId,
                            alert.TripStopId,
                            alert.TripCode,
                            alert.TransporterId,
                            alert.StaffId,
                            alert.StopName,
                            alert.OccurredAt,
                            alert.EtaAt,
                            alert.PlannedArrivalTo,
                            alert.DelayMinutes,
                            alert.Latitude,
                            alert.Longitude
                        }, PayloadOptions),
                        deduplicationKey
                    }
                }
            }
        };
        // The change is already saved, so its alert goes out even if the caller has left.
        await MutationAsync<object>(request, CancellationToken.None);
    }
}
