using System.Security.Cryptography;
using System.Text;
using WatchLists.Services.MuseImport;
using WatchLists.Services.ReliableSync;

namespace WatchList.Web;

public sealed class SyncTitleEditor
{
    public static string Version(SyncItem item)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(SyncJson.Write(item))));

    public static async Task<SyncItem?> ReadAsync(IReliableSyncRemote remote, Guid id, CancellationToken cancellationToken)
        => Find((await remote.FetchAsync(cancellationToken)).Envelope?.Decode(), id);

    public static async Task<TitleSaveStatus> SaveAsync(IReliableSyncRemote remote
                                                      , Guid                id
                                                      , string              version
                                                      , bool                liked
                                                      , CancellationToken   cancellationToken)
    {
        var read = await remote.FetchAsync(cancellationToken);
        var snapshot = read.Envelope?.Decode();
        var item = Find(snapshot, id);
        if (snapshot is null || item is null)
            return TitleSaveStatus.Conflict;

        if (item.IsLiked == liked)
            return TitleSaveStatus.Saved;

        if (Version(item) != version)
            return TitleSaveStatus.Conflict;

        var edited = item with
                     {
                         IsLiked     = liked
                       , LastUpdated = DateTime.UtcNow
                     };
        var next = snapshot with { Items = snapshot.Items.Select(current => current.Id == id ? edited : current).ToArray() };
        SyncJson.Validate(next);
        var envelope = SyncEnvelope.Create(next, read.Envelope!.SchemaVersion);
        try
        {
            var result = await remote.WriteAsync(envelope, read.Etag, cancellationToken);
            if (result == CloudSyncWriteResult.Success)
                return TitleSaveStatus.Saved;

            if (result == CloudSyncWriteResult.Conflict)
                return TitleSaveStatus.Conflict;
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or System.Text.Json.JsonException
                                          || exception is OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            // The write may have arrived even when its acknowledgement did not.
        }

        var currentItem = await ReadAsync(remote, id, cancellationToken);
        return currentItem?.IsLiked == liked ? TitleSaveStatus.Saved : TitleSaveStatus.Unconfirmed;
    }

    private static SyncItem? Find(SyncSnapshot? snapshot, Guid id)
        => snapshot?.Items.SingleOrDefault(item => item.Id == id && !item.IsDeleted);
}
