using System.Collections.Concurrent;

namespace BoilerplateJWT.Infrastructure.Services.External.Worker
{

    public class BackgroundTaskQueue : IBackgroundTaskQueue
    {
        private readonly ConcurrentQueue<Func<CancellationToken, Task>> _workItems = new();
        private readonly SemaphoreSlim _signal = new(0);

        public void Enqueue(Func<CancellationToken, Task> workItem)
        {
            _workItems.Enqueue(workItem);
            _signal.Release();
        }

        public async Task<Func<CancellationToken, Task>> DequeueAsync(CancellationToken cancellationToken)
        {
            // One signal is released per enqueued item, so a successful wait guarantees a
            // matching item exists. TryDequeue can still transiently miss it if the producer's
            // Enqueue is not yet fully visible; await another signal instead of spin-waiting.
            while (true)
            {
                await _signal.WaitAsync(cancellationToken);

                if (_workItems.TryDequeue(out var workItem))
                    return workItem;
            }
        }
    }

}