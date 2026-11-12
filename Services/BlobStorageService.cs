
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;

namespace EventSignup.Services
{
    public class BlobStorageService
    {
        private readonly BlobServiceClient _blobServiceClient;

        private const string ContainerName = "event-banners";

        public BlobStorageService(IConfiguration configuration)
        {
            string connectionString =
                configuration["AzureStorage:ConnectionString"]
                ?? throw new InvalidOperationException(
                    "Azure Storage connection string is missing.");

            _blobServiceClient =
                new BlobServiceClient(connectionString);
        }

        public async Task<string> UploadAsync(IFormFile file)
        {
            BlobContainerClient containerClient =
                _blobServiceClient.GetBlobContainerClient(ContainerName);

            await containerClient.CreateIfNotExistsAsync(
                PublicAccessType.Blob);

            string extension = Path.GetExtension(file.FileName);

            string blobName = $"{Guid.NewGuid()}{extension}";

            BlobClient blobClient =
                containerClient.GetBlobClient(blobName);

            using (Stream stream = file.OpenReadStream())
            {
                await blobClient.UploadAsync(
                    stream,
                    new BlobUploadOptions
                    {
                        HttpHeaders = new BlobHttpHeaders
                        {
                            ContentType = file.ContentType
                        }
                    });
            }

            return blobClient.Uri.ToString();
        }
    }
}
