using BoilerplateJWT.Infrastructure.Services.External.Upload;
using BoilerplateJWT.Tests.TestDoubles;
using SixLabors.ImageSharp;
using Xunit;

namespace BoilerplateJWT.Tests.Upload
{
    /// <summary>
    /// <see cref="ImageDecodeGuard"/> : budget de pixels lu sur l'en-tête, et nombre de décodages
    /// simultanés borné (les suivants attendent un créneau, ils ne sont ni rejetés ni lancés).
    /// </summary>
    public sealed class ImageDecodeGuardTests
    {
        [Fact]
        public async Task RunAsync_BeyondTheSlots_WaitsUntilOneIsReleased()
        {
            ImageDecodeGuard guard = new(ImageDecodeGuard.DefaultMaxDecodedPixels, maxConcurrentDecodes: 1);
            TaskCompletionSource firstRunning = new(TaskCreationOptions.RunContinuationsAsynchronously);
            TaskCompletionSource releaseFirst = new(TaskCreationOptions.RunContinuationsAsynchronously);
            bool secondStarted = false;

            Task first = guard.RunAsync(async () =>
            {
                firstRunning.SetResult();
                await releaseFirst.Task;
            });
            await firstRunning.Task;
            Task second = guard.RunAsync(() =>
            {
                secondStarted = true;
                return Task.CompletedTask;
            });

            Assert.False(secondStarted);
            Assert.False(second.IsCompleted);

            releaseFirst.SetResult();
            await Task.WhenAll(first, second);
            Assert.True(secondStarted);
        }

        [Fact]
        public async Task RunAsync_ReleasesItsSlot_WhenTheDecodeFails()
        {
            ImageDecodeGuard guard = new(ImageDecodeGuard.DefaultMaxDecodedPixels, maxConcurrentDecodes: 1);

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => guard.RunAsync(() => Task.FromException(new InvalidOperationException())));

            Assert.Equal(42, await guard.RunAsync(() => Task.FromResult(42)));
        }

        [Fact]
        public void Fits_CountsEveryFrameOfAnAnimation()
        {
            ImageInfo info = Image.Identify(TestImages.AnimatedGif(frames: 3));
            long onePicture = 16 * 16;

            Assert.Equal(3 * onePicture, ImageDecodeGuard.DecodedPixels(info));
            Assert.True(new ImageDecodeGuard(3 * onePicture, 1).Fits(info));
            Assert.False(new ImageDecodeGuard(3 * onePicture - 1, 1).Fits(info));
        }
    }
}
