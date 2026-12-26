using TrackHub.Router.Application.Sync;

namespace TrackHub.Router.SyncWorker;

public sealed class SyncRecordFlushService(IServiceScopeFactory scopeFactory) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        await scope.ServiceProvider.GetRequiredService<FoldingSyncTelemetryRecorder>().FlushAsync(cancellationToken);
    }
}
