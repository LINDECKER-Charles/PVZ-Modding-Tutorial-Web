using SixLabors.ImageSharp;

namespace BoilerplateJWT.Infrastructure.Services.External.Upload
{
    /// <summary>
    /// Garde mémoire des décodages ImageSharp, partagée par tout le processus (singleton) : budget
    /// de pixels vérifié sur l'en-tête avant toute allocation, et nombre de décodages simultanés
    /// borné. Un PNG de quelques Ko peut annoncer 60 000 × 60 000 px (plusieurs Go une fois
    /// décodé), et des envois concurrents multiplient d'autant la mémoire décodée.
    /// </summary>
    public sealed class ImageDecodeGuard
    {
        /// <summary>Pixels cumulés sur toutes les images d'une animation : ~160 Mo en Rgba32.</summary>
        public const long DefaultMaxDecodedPixels = 40_000_000;

        /// <summary>
        /// Deux décodages au budget plein (~320 Mo, plus les copies redimensionnées) tiennent sous
        /// la limite mémoire de 768 Mo du conteneur api (compose.deploy.yaml) ; les suivants attendent.
        /// </summary>
        public const int DefaultMaxConcurrentDecodes = 2;

        private readonly SemaphoreSlim _slots;

        public ImageDecodeGuard()
            : this(DefaultMaxDecodedPixels, DefaultMaxConcurrentDecodes)
        {
        }

        public ImageDecodeGuard(long maxDecodedPixels, int maxConcurrentDecodes)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxDecodedPixels);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxConcurrentDecodes);
            MaxDecodedPixels = maxDecodedPixels;
            _slots = new SemaphoreSlim(maxConcurrentDecodes, maxConcurrentDecodes);
        }

        public long MaxDecodedPixels { get; }

        public static long DecodedPixels(ImageInfo info) =>
            (long)info.Width * info.Height * Math.Max(1, info.FrameMetadataCollection.Count);

        /// <summary>Vrai si l'image décrite par son en-tête tient dans le budget de décodage.</summary>
        public bool Fits(ImageInfo info) => DecodedPixels(info) <= MaxDecodedPixels;

        /// <summary>Exécute <paramref name="decode"/> dès qu'un créneau de décodage est libre.</summary>
        public async Task<T> RunAsync<T>(Func<Task<T>> decode, CancellationToken ct = default)
        {
            await _slots.WaitAsync(ct);
            try
            {
                return await decode();
            }
            finally
            {
                _slots.Release();
            }
        }

        /// <inheritdoc cref="RunAsync{T}(Func{Task{T}}, CancellationToken)"/>
        public Task RunAsync(Func<Task> decode, CancellationToken ct = default) =>
            RunAsync(async () =>
            {
                await decode();
                return true;
            }, ct);
    }
}
