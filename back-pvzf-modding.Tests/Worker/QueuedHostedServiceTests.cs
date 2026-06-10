using BoilerplateJWT.Infrastructure.Services.External.Worker;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace BoilerplateJWT.Tests.Worker
{
    /// <summary>
    /// Tests de <see cref="QueuedHostedService"/> : exécution des work items dequeués, résilience
    /// (un item qui jette ne tue pas le worker) et arrêt gracieux sur annulation.
    /// </summary>
    public class QueuedHostedServiceTests
    {
        private static QueuedHostedService Build(IBackgroundTaskQueue queue) =>
            new(queue, NullLogger<QueuedHostedService>.Instance);

        [Fact]
        public async Task Executes_EnqueuedWorkItems()
        {
            BackgroundTaskQueue queue = new();
            QueuedHostedService service = Build(queue);
            using CancellationTokenSource cts = new();

            TaskCompletionSource ran = new(TaskCreationOptions.RunContinuationsAsynchronously);
            queue.Enqueue(_ =>
            {
                ran.TrySetResult();
                return Task.CompletedTask;
            });

            Task loop = service.StartAsync(cts.Token);
            await ran.Task.WaitAsync(TimeSpan.FromSeconds(5));

            await cts.CancelAsync();
            await service.StopAsync(CancellationToken.None);
            Assert.True(loop.IsCompleted);
        }

        [Fact]
        public async Task FailingWorkItem_DoesNotStopWorker()
        {
            BackgroundTaskQueue queue = new();
            QueuedHostedService service = Build(queue);
            using CancellationTokenSource cts = new();

            TaskCompletionSource second = new(TaskCreationOptions.RunContinuationsAsynchronously);
            queue.Enqueue(_ => throw new InvalidOperationException("boom"));
            queue.Enqueue(_ =>
            {
                second.TrySetResult();
                return Task.CompletedTask;
            });

            await service.StartAsync(cts.Token);

            // Le second item s'exécute malgré l'exception du premier.
            await second.Task.WaitAsync(TimeSpan.FromSeconds(5));

            await cts.CancelAsync();
            await service.StopAsync(CancellationToken.None);
        }

        [Fact]
        public async Task Cancellation_StopsGracefully()
        {
            BackgroundTaskQueue queue = new();
            QueuedHostedService service = Build(queue);
            using CancellationTokenSource cts = new();

            await service.StartAsync(cts.Token);
            await cts.CancelAsync();

            // StopAsync ne doit pas jeter : la boucle a observé l'annulation et s'est arrêtée.
            await service.StopAsync(CancellationToken.None);
        }
    }
}
