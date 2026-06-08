using Microsoft.Extensions.Logging;

namespace BoilerplateJWT.Infrastructure.Services.External.Worker
{
    public class QueuedHostedService : BackgroundService
    {
        private readonly IBackgroundTaskQueue _taskQueue;
        private readonly ILogger<QueuedHostedService> _logger;

        public QueuedHostedService(IBackgroundTaskQueue taskQueue, ILogger<QueuedHostedService> logger)
        {
            _taskQueue = taskQueue;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                Func<CancellationToken, Task> workItem;
                try
                {
                    workItem = await _taskQueue.DequeueAsync(stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    // Graceful shutdown: stop the loop without treating it as a failure.
                    break;
                }

                try
                {
                    await workItem(stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    // Work item observed the shutdown signal; not an error.
                    break;
                }
                catch (Exception ex)
                {
                    // A failing work item must not bring down the worker; log and keep processing.
                    _logger.LogError(ex, "Unhandled exception while executing a queued background work item.");
                }
            }
        }
    }
}
