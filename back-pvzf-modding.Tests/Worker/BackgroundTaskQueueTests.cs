using BoilerplateJWT.Infrastructure.Services.External.Worker;
using Xunit;

namespace BoilerplateJWT.Tests.Worker
{
    /// <summary>
    /// Tests de <see cref="BackgroundTaskQueue"/> : FIFO, blocage du consommateur tant qu'aucun
    /// item n'est disponible, et respect de l'annulation pendant l'attente.
    /// </summary>
    public class BackgroundTaskQueueTests
    {
        [Fact]
        public async Task Dequeue_ReturnsItems_InFifoOrder()
        {
            BackgroundTaskQueue queue = new();
            Func<CancellationToken, Task> a = _ => Task.CompletedTask;
            Func<CancellationToken, Task> b = _ => Task.CompletedTask;

            queue.Enqueue(a);
            queue.Enqueue(b);

            Assert.Same(a, await queue.DequeueAsync(CancellationToken.None));
            Assert.Same(b, await queue.DequeueAsync(CancellationToken.None));
        }

        [Fact]
        public async Task Dequeue_BlocksUntilEnqueue()
        {
            BackgroundTaskQueue queue = new();
            Func<CancellationToken, Task> work = _ => Task.CompletedTask;

            Task<Func<CancellationToken, Task>> pending = queue.DequeueAsync(CancellationToken.None);
            Assert.False(pending.IsCompleted); // rien à consommer

            queue.Enqueue(work);

            Func<CancellationToken, Task> dequeued = await pending;
            Assert.Same(work, dequeued);
        }

        [Fact]
        public async Task Dequeue_RespectsCancellation()
        {
            BackgroundTaskQueue queue = new();
            using CancellationTokenSource cts = new();
            cts.Cancel();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(
                () => queue.DequeueAsync(cts.Token));
        }
    }
}
