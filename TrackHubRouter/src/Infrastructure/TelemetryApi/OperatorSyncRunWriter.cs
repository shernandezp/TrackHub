namespace TrackHub.Router.Infrastructure.TelemetryApi;

// asService: RecordOperatorSyncRunCommand is gated on OperatorSyncRuns/Write, a service grant no
// portal role holds, so forwarding the triggering user's token would refuse a manual sync's run
// record. Background syncs never propagate headers (headerPropagation: false).
public class OperatorSyncRunWriter(IGraphQLClientFactory graphQLClient)
    : GraphQLService(graphQLClient.CreateClient(Clients.Telemetry, asService: true)), IOperatorSyncRunWriter
{
    internal const string RecordOperatorSyncRunMutation = @"
                mutation($command: RecordOperatorSyncRunCommandInput!) {
                    recordOperatorSyncRun(command: $command) { operatorSyncRunId }
                }";

    public async Task RecordAsync(OperatorSyncRunDto dto, CancellationToken cancellationToken)
    {
        var request = new GraphQLRequest
        {
            Query = RecordOperatorSyncRunMutation,
            Variables = new
            {
                command = new
                {
                    run = new
                    {
                        accountId = dto.AccountId,
                        operatorId = dto.OperatorId,
                        triggerType = dto.TriggerType,
                        result = dto.Result,
                        startedAt = dto.StartedAt,
                        completedAt = dto.CompletedAt,
                        devicesSeen = dto.DevicesSeen,
                        devicesAdded = dto.DevicesAdded,
                        devicesUpdated = dto.DevicesUpdated,
                        devicesRemoved = dto.DevicesRemoved,
                        devicesIgnored = dto.DevicesIgnored,
                        positionsRead = dto.PositionsRead,
                        positionsAccepted = dto.PositionsAccepted,
                        positionsRejected = dto.PositionsRejected,
                        errorCode = dto.ErrorCode,
                        errorMessage = dto.ErrorMessage,
                        correlationId = dto.CorrelationId,
                        attempts = dto.Attempts
                    }
                }
            }
        };
        await MutationAsync<object>(request, cancellationToken);
    }
}
