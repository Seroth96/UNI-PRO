using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Microsoft.Extensions.Options;

namespace Backend.Data;

public class BlobBackupOptions
{
    public bool Enabled { get; set; }
    public string? ConnectionString { get; set; }
    public string ContainerName { get; set; } = "backups";
    public int DailyRetentionDays { get; set; } = 30;
}

public interface IBackupStore
{
    Task<IReadOnlyList<string>> ListAsync(string prefix, CancellationToken ct);

    Task UploadAsync(string name, Stream content, CancellationToken ct);

    Task DeleteAsync(string name, CancellationToken ct);
}

public class AzureBlobBackupStore(IOptions<BlobBackupOptions> options) : IBackupStore
{
    private BlobContainerClient? container;

    private async Task<BlobContainerClient> ContainerAsync(CancellationToken ct)
    {
        if (container is null)
        {
            var client = new BlobContainerClient(options.Value.ConnectionString, options.Value.ContainerName);
            await client.CreateIfNotExistsAsync(cancellationToken: ct);
            container = client;
        }

        return container;
    }

    public async Task<IReadOnlyList<string>> ListAsync(string prefix, CancellationToken ct)
    {
        var client = await ContainerAsync(ct);
        List<string> names = [];
        await foreach (var blob in client.GetBlobsAsync(BlobTraits.None, BlobStates.None, prefix, ct))
        {
            names.Add(blob.Name);
        }

        return names;
    }

    public async Task UploadAsync(string name, Stream content, CancellationToken ct)
    {
        var client = await ContainerAsync(ct);
        try
        {
            await client.GetBlobClient(name).UploadAsync(content, overwrite: false, ct);
        }
        catch (RequestFailedException ex) when (ex.ErrorCode == BlobErrorCode.BlobAlreadyExists)
        {
        }
    }

    public async Task DeleteAsync(string name, CancellationToken ct)
    {
        var client = await ContainerAsync(ct);
        await client.GetBlobClient(name).DeleteIfExistsAsync(cancellationToken: ct);
    }
}
