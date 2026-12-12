using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Amazon.S3.Transfer;
using BoilerplateJWT.Infrastructure.Services.Application.Admin.Backups;
using Microsoft.Extensions.Options;

namespace BoilerplateJWT.Infrastructure.Services.External.Backup
{
    /// <summary>
    /// Bucket S3 compatible (Scaleway Object Storage). Client créé à la première utilisation :
    /// sans configuration, l'API démarre et ne contacte rien. La clé n'a que la lecture,
    /// l'écriture et la suppression d'objets du projet du bucket (pas de gestion du bucket).
    /// </summary>
    public sealed class S3BackupStore : IBackupStore, IDisposable
    {
        private readonly BackupS3Options _s3;
        private readonly Lazy<IAmazonS3> _client;

        public S3BackupStore(IOptions<BackupOptions> options)
        {
            _s3 = options.Value.S3;
            _client = new Lazy<IAmazonS3>(CreateClient, LazyThreadSafetyMode.ExecutionAndPublication);
        }

        public async Task UploadAsync(string key, string filePath, CancellationToken ct)
        {
            // TransferUtility : PUT simple sous le seuil, multipart au-delà. Le SDK joint une
            // somme de contrôle à chaque envoi, exigée par un bucket à verrouillage d'objet.
            using TransferUtility transfer = new(_client.Value);
            await Translate(() => transfer.UploadAsync(new TransferUtilityUploadRequest
            {
                BucketName = _s3.Bucket,
                Key = key,
                FilePath = filePath,
                ContentType = "application/octet-stream",
            }, ct));
        }

        public async Task<IReadOnlyList<BackupStoredObject>> ListAsync(string prefix, CancellationToken ct)
        {
            List<BackupStoredObject> objects = new();
            ListObjectsV2Request request = new() { BucketName = _s3.Bucket, Prefix = prefix };
            ListObjectsV2Response response;
            do
            {
                response = await Translate(() => _client.Value.ListObjectsV2Async(request, ct));
                foreach (S3Object item in response.S3Objects ?? [])
                {
                    objects.Add(new BackupStoredObject(
                        item.Key,
                        item.Size ?? 0,
                        new DateTimeOffset(DateTime.SpecifyKind(
                            (item.LastModified ?? DateTime.UnixEpoch).ToUniversalTime(), DateTimeKind.Utc))));
                }
                request.ContinuationToken = response.NextContinuationToken;
            }
            while (response.IsTruncated == true);

            return objects;
        }

        public Task DeleteAsync(string key, CancellationToken ct) =>
            Translate(() => _client.Value.DeleteObjectAsync(_s3.Bucket, key, ct));

        public void Dispose()
        {
            if (_client.IsValueCreated)
                _client.Value.Dispose();
        }

        private IAmazonS3 CreateClient()
        {
            if (!_s3.IsConfigured)
                throw new BackupException("Stockage des sauvegardes non configuré.");

            return new AmazonS3Client(
                new BasicAWSCredentials(_s3.AccessKeyId, _s3.SecretAccessKey),
                new AmazonS3Config
                {
                    ServiceURL = _s3.ServiceUrl,
                    AuthenticationRegion = _s3.Region,
                    ForcePathStyle = true,
                    MaxErrorRetry = 3,
                    Timeout = TimeSpan.FromMinutes(5),
                });
        }

        /// <summary>
        /// Refus du bucket → <see cref="BackupException"/> au message neutre : code et statut
        /// seulement, jamais la requête signée ni la clé.
        /// </summary>
        private static async Task<T> Translate<T>(Func<Task<T>> call)
        {
            try
            {
                return await call();
            }
            catch (AmazonServiceException ex)
            {
                throw new BackupException(
                    $"Object Storage a refusé la requête ({(int)ex.StatusCode} {ex.ErrorCode}).", ex);
            }
            catch (AmazonClientException ex)
            {
                throw new BackupException("Object Storage injoignable.", ex);
            }
        }

        private static async Task Translate(Func<Task> call) =>
            await Translate(async () => { await call(); return true; });
    }
}
