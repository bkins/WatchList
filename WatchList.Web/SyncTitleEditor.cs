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

    public static async Task<TitleSaveStatus> SaveDraftAsync(IReliableSyncRemote remote
                                                           , Guid                id
                                                           , string?             version
                                                           , TitleDraft          draft
                                                           , string              watchedCategory
                                                           , CancellationToken   cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(draft.Title);
        var read = await remote.FetchAsync(cancellationToken);
        var snapshot = read.Envelope?.Decode();
        if (snapshot is null)
            return TitleSaveStatus.Unconfirmed;

        var current = snapshot.Items.SingleOrDefault(item => item.Id == id);
        if (current?.IsDeleted == true || (current is null && version is not null))
            return TitleSaveStatus.Conflict;

        var edited = draft.Apply(id, version is null ? null : current, watchedCategory);
        if (current is not null)
            edited = edited with { LastUpdated = current.LastUpdated };
        if (edited == current)
            return TitleSaveStatus.Saved;

        if (current is not null && Version(current) != version)
            return TitleSaveStatus.Conflict;

        edited = edited with { LastUpdated = DateTime.UtcNow };
        var items = current is null ? snapshot.Items.Append(edited)
                                    : snapshot.Items.Select(item => item.Id == id ? edited : item);
        return await WriteChangesAsync(remote, read, snapshot with { Items = items.ToArray() }, [edited], cancellationToken);
    }

    public static async Task<TitleSaveStatus> DeleteAsync(IReliableSyncRemote           remote
                                                        , IReadOnlyDictionary<Guid, string> versions
                                                        , CancellationToken                 cancellationToken)
    {
        var read = await remote.FetchAsync(cancellationToken);
        var snapshot = read.Envelope?.Decode();
        if (snapshot is null)
            return TitleSaveStatus.Unconfirmed;

        var selected = snapshot.Items.Where(item => versions.ContainsKey(item.Id)).ToArray();
        if (selected.Length != versions.Count || selected.Any(item => !item.IsDeleted && Version(item) != versions[item.Id]))
            return TitleSaveStatus.Conflict;

        var changeTime = DateTime.UtcNow;
        var changes = selected.Where(item => !item.IsDeleted)
                              .Select(item => item with { IsDeleted = true, LastUpdated = changeTime })
                              .ToDictionary(item => item.Id);
        if (changes.Count == 0)
            return TitleSaveStatus.Saved;

        var next = snapshot with { Items = snapshot.Items.Select(item => changes.GetValueOrDefault(item.Id, item)).ToArray() };
        return await WriteChangesAsync(remote, read, next, changes.Values, cancellationToken);
    }

    private static async Task<TitleSaveStatus> WriteChangesAsync(IReliableSyncRemote           remote
                                                               , SyncRemoteRead                read
                                                               , SyncSnapshot                  next
                                                               , IReadOnlyCollection<SyncItem> changes
                                                               , CancellationToken             cancellationToken)
    {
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
        catch (Exception exception) when (WebSyncFailure.IsRecoverable(exception, cancellationToken))
        {
            // The write may have arrived even when its acknowledgement did not.
        }

        var current = (await remote.FetchAsync(cancellationToken)).Envelope?.Decode();
        var expected = changes.ToDictionary(item => item.Id);
        var matches = current?.Items.Count(item => expected.GetValueOrDefault(item.Id) == item);
        return matches == changes.Count ? TitleSaveStatus.Saved : TitleSaveStatus.Unconfirmed;
    }

    private static SyncItem? Find(SyncSnapshot? snapshot, Guid id)
        => snapshot?.Items.SingleOrDefault(item => item.Id == id && !item.IsDeleted);
}
