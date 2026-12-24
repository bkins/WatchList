extern alias WatchListWeb;

using Moq;
using Xunit;
using Rating = WatchListWeb::WatchLists.MVVM.Models.WatchRating;
using Sync = WatchListWeb::WatchLists.Services.ReliableSync;
using WriteResult = WatchListWeb::WatchLists.Services.MuseImport.CloudSyncWriteResult;
using WatchListWeb::WatchList.Web;

namespace WatchList.Import.Tests;

public sealed class SyncTitleEditorTests
{
    [Fact]
    public async Task SaveDraftAsync_LostAcknowledgementAndRetry_ChangesExistingTitleOnce()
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

        var result = await SyncTitleEditor.SaveDraftAsync(remote.Object, item.Id, version, new TitleDraft { Title = item.Title, Category = item.Category, Rating = Rating.Loved }, "Finished", CancellationToken.None);
        var retry = await SyncTitleEditor.SaveDraftAsync(remote.Object, item.Id, version, new TitleDraft { Title = item.Title, Category = item.Category, Rating = Rating.Loved }, "Finished", CancellationToken.None);

        Assert.Equal(TitleSaveStatus.Saved, result);
        Assert.Equal(TitleSaveStatus.Saved, retry);
        var saved = Assert.Single(envelope.Decode().Items);
        Assert.Equal(item with { IsLiked = true, ExtendedRating = Rating.Loved, LastUpdated = saved.LastUpdated }, saved);
        remote.Verify(service => service.WriteAsync(It.IsAny<Sync.SyncEnvelope>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task SaveDraftAsync_TitleChangedSinceFormOpened_ReturnsConflictWithoutWrite()
    {
        var item = CreateItem();
        var envelope = Sync.SyncEnvelope.Create(new Sync.SyncSnapshot([item with { Category = "Later" }], []));
        var remote = new Mock<Sync.IReliableSyncRemote>(MockBehavior.Strict);
        remote.Setup(service => service.FetchAsync(It.IsAny<CancellationToken>()))
              .ReturnsAsync(new Sync.SyncRemoteRead(envelope, envelope.Revision));

        var result = await SyncTitleEditor.SaveDraftAsync(remote.Object, item.Id, SyncTitleEditor.Version(item), new TitleDraft { Title = item.Title, Category = item.Category, Rating = Rating.Liked }, "Finished", CancellationToken.None);

        Assert.Equal(TitleSaveStatus.Conflict, result);
    }

    [Fact]
    public async Task SaveDraftAsync_FirebaseRejectsStaleRevision_ReturnsConflict()
    {
        var item = CreateItem();
        var envelope = Sync.SyncEnvelope.Create(new Sync.SyncSnapshot([item], []));
        var remote = new Mock<Sync.IReliableSyncRemote>(MockBehavior.Strict);
        remote.Setup(service => service.FetchAsync(It.IsAny<CancellationToken>()))
              .ReturnsAsync(new Sync.SyncRemoteRead(envelope, envelope.Revision));
        remote.Setup(service => service.WriteAsync(It.IsAny<Sync.SyncEnvelope>(), envelope.Revision, It.IsAny<CancellationToken>()))
              .ReturnsAsync(WriteResult.Conflict);

        var result = await SyncTitleEditor.SaveDraftAsync(remote.Object, item.Id, SyncTitleEditor.Version(item), new TitleDraft { Title = item.Title, Category = item.Category, Rating = Rating.Liked }, "Finished", CancellationToken.None);

        Assert.Equal(TitleSaveStatus.Conflict, result);
    }

    [Fact]
    public async Task SaveDraftAsync_AfterLostAddAcknowledgement_RetriesWithoutDuplicatingTitle()
    {
        var id = Guid.NewGuid();
        var draft = new TitleDraft { Title = "  Manual title  ", Category = "Queue", Watched = true, Rating = Rating.Liked };
        var envelope = Sync.SyncEnvelope.Create(Sync.SyncSnapshot.Empty);
        var remote = new Mock<Sync.IReliableSyncRemote>();
        remote.Setup(service => service.FetchAsync(It.IsAny<CancellationToken>()))
              .ReturnsAsync(() => new Sync.SyncRemoteRead(envelope, envelope.Revision));
        remote.Setup(service => service.WriteAsync(It.IsAny<Sync.SyncEnvelope>(), envelope.Revision, It.IsAny<CancellationToken>()))
              .Callback<Sync.SyncEnvelope, string, CancellationToken>((updated, etag, cancellationToken) => envelope = updated)
              .ReturnsAsync(WriteResult.Failed);

        var result = await SyncTitleEditor.SaveDraftAsync(remote.Object, id, null, draft, "Finished", CancellationToken.None);
        var retry = await SyncTitleEditor.SaveDraftAsync(remote.Object, id, null, draft, "Finished", CancellationToken.None);

        Assert.Equal(TitleSaveStatus.Saved, result);
        Assert.Equal(TitleSaveStatus.Saved, retry);
        var item = Assert.Single(envelope.Decode().Items);
        Assert.Equal(id, item.Id);
        Assert.Equal("Manual title", item.Title);
        Assert.Equal("Finished", item.Category);
        Assert.Equal("Queue", item.PreviousCategory);
        Assert.True(item.IsWatched);
        Assert.True(item.IsLiked);
        remote.Verify(service => service.WriteAsync(It.IsAny<Sync.SyncEnvelope>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void Apply_UnwatchingRestoresPreviousCategoryAndRetainsProviderMetadata()
    {
        var item = CreateItem() with { Category = "Finished", PreviousCategory = "Queue", IsWatched = true, Overview = "Saved overview", MovieId = 42 };
        var draft = TitleDraft.From(item);
        draft.Watched = false;

        var edited = draft.Apply(item.Id, item, "Finished");

        Assert.Equal(item with { Category = "Queue", PreviousCategory = string.Empty, IsWatched = false }, edited);
    }

    [Fact]
    public async Task DeleteAsync_StaleSelection_LeavesEntireBatchUntouched()
    {
        var first = CreateItem();
        var second = CreateItem();
        var envelope = Sync.SyncEnvelope.Create(new Sync.SyncSnapshot([first, second with { Title = "New title" }], []));
        var remote = new Mock<Sync.IReliableSyncRemote>(MockBehavior.Strict);
        remote.Setup(service => service.FetchAsync(It.IsAny<CancellationToken>()))
              .ReturnsAsync(new Sync.SyncRemoteRead(envelope, envelope.Revision));
        var selected = new Dictionary<Guid, string>
                       {
                           [first.Id]  = SyncTitleEditor.Version(first)
                         , [second.Id] = SyncTitleEditor.Version(second)
                       };

        var result = await SyncTitleEditor.DeleteAsync(remote.Object, selected, CancellationToken.None);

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
