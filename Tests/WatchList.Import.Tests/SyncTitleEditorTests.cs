extern alias WatchListWeb;

using Moq;
using Xunit;
using Sync = WatchListWeb::WatchLists.Services.ReliableSync;
using WriteResult = WatchListWeb::WatchLists.Services.MuseImport.CloudSyncWriteResult;
using WatchListWeb::WatchList.Web;

namespace WatchList.Import.Tests;

public sealed class SyncTitleEditorTests
{
    [Fact]
    public async Task SaveAsync_LostAcknowledgementAndRetry_ChangesExistingTitleOnce()
    {
        var item = CreateItem();
        var snapshot = new Sync.SyncSnapshot([item], []);
        var envelope = Sync.SyncEnvelope.Create(snapshot);
        var remote = new Mock<Sync.IReliableSyncRemote>();
        remote.Setup(service => service.FetchAsync(It.IsAny<CancellationToken>()))
              .ReturnsAsync(() => new Sync.SyncRemoteRead(envelope, envelope.Revision));
        remote.Setup(service => service.WriteAsync(It.IsAny<Sync.SyncEnvelope>(), envelope.Revision, It.IsAny<CancellationToken>()))
              .Callback<Sync.SyncEnvelope, string, CancellationToken>((updated, etag, cancellationToken) => envelope = updated)
              .ReturnsAsync(WriteResult.Failed);
        var version = SyncTitleEditor.Version(item);

        var result = await SyncTitleEditor.SaveAsync(remote.Object, item.Id, version, true, CancellationToken.None);
        var retry = await SyncTitleEditor.SaveAsync(remote.Object, item.Id, version, true, CancellationToken.None);

        Assert.Equal(TitleSaveStatus.Saved, result);
        Assert.Equal(TitleSaveStatus.Saved, retry);
        var saved = Assert.Single(envelope.Decode().Items);
        Assert.Equal(item with { IsLiked = true, LastUpdated = saved.LastUpdated }, saved);
        remote.Verify(service => service.WriteAsync(It.IsAny<Sync.SyncEnvelope>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task SaveAsync_TitleChangedSinceFormOpened_ReturnsConflictWithoutWrite()
    {
        var item = CreateItem();
        var envelope = Sync.SyncEnvelope.Create(new Sync.SyncSnapshot([item with { Category = "Later" }], []));
        var remote = new Mock<Sync.IReliableSyncRemote>(MockBehavior.Strict);
        remote.Setup(service => service.FetchAsync(It.IsAny<CancellationToken>()))
              .ReturnsAsync(new Sync.SyncRemoteRead(envelope, envelope.Revision));

        var result = await SyncTitleEditor.SaveAsync(remote.Object, item.Id, SyncTitleEditor.Version(item), true, CancellationToken.None);

        Assert.Equal(TitleSaveStatus.Conflict, result);
    }

    [Fact]
    public async Task SaveAsync_FirebaseRejectsStaleRevision_ReturnsConflict()
    {
        var item = CreateItem();
        var envelope = Sync.SyncEnvelope.Create(new Sync.SyncSnapshot([item], []));
        var remote = new Mock<Sync.IReliableSyncRemote>(MockBehavior.Strict);
        remote.Setup(service => service.FetchAsync(It.IsAny<CancellationToken>()))
              .ReturnsAsync(new Sync.SyncRemoteRead(envelope, envelope.Revision));
        remote.Setup(service => service.WriteAsync(It.IsAny<Sync.SyncEnvelope>(), envelope.Revision, It.IsAny<CancellationToken>()))
              .ReturnsAsync(WriteResult.Conflict);

        var result = await SyncTitleEditor.SaveAsync(remote.Object, item.Id, SyncTitleEditor.Version(item), true, CancellationToken.None);

        Assert.Equal(TitleSaveStatus.Conflict, result);
    }

    private static Sync.SyncItem CreateItem()
    {
        return Sync.SyncItem.From(new WatchListWeb::WatchLists.MVVM.Models.WatchItem
                                  {
                                      Id          = Guid.NewGuid()
                                    , Title       = "Fixture title"
                                    , Category    = "Watching"
                                    , LastUpdated = DateTime.UtcNow
                                  });
    }
}
