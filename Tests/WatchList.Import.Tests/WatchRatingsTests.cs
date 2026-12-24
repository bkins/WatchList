using SQLite;
using WatchLists.MVVM.Models;
using WatchLists.Services.ReliableSync;
using WatchLists.Services.Restoration;
using Xunit;

namespace WatchList.Import.Tests;

public sealed class WatchRatingsTests
{
    [Fact]
    public void Validate_LegacyBackup_PreservesLikesAndLeavesAmbiguousValuesUnrated()
    {
        using var database = new SQLiteConnection(":memory:");
        database.CreateTable<WatchItem>();
        database.Insert(new WatchItem { Title = "Liked", IsLiked = true });
        database.Insert(new WatchItem { Title = "Ambiguous" });
        database.Execute("ALTER TABLE WatchItems DROP COLUMN ExtendedRating");

        var summary = WatchListBackupValidator.Validate(database);
        var legacy = SyncEnvelope.Create(ReliableSyncStore.ReadLocal(database));
        database.CreateTable<WatchItem>();
        var migrated = database.Table<WatchItem>().ToDictionary(item => item.Title, item => item.Rating);

        Assert.Equal(2, summary.Items);
        Assert.Equal(3, legacy.SchemaVersion);
        Assert.DoesNotContain("extendedRating", legacy.Payload);
        Assert.Equal(WatchRating.Liked, migrated["Liked"]);
        Assert.Equal(WatchRating.Unrated, migrated["Ambiguous"]);
    }

    [Theory]
    [InlineData(WatchRating.Unrated, 3)]
    [InlineData(WatchRating.Disliked, 5)]
    [InlineData(WatchRating.Liked, 3)]
    [InlineData(WatchRating.Loved, 5)]
    public void Encode_ReadFromSqliteAndSync_RoundTripsRating(WatchRating rating, int version)
    {
        using var database = new SQLiteConnection(":memory:");
        database.CreateTable<WatchItem>();
        var item = new WatchItem { Title = "Test title" };
        (item.IsLiked, item.ExtendedRating) = WatchRatings.Store(rating);
        database.Insert(item);

        var envelope = SyncEnvelope.Create(ReliableSyncStore.ReadLocal(database));
        var restored = Assert.Single(envelope.Decode().Items).ToWatchItem();

        Assert.Equal(version, envelope.SchemaVersion);
        Assert.Equal(rating, restored.Rating);
        if (version == 5)
            Assert.Throws<InvalidDataException>(() => (envelope with { SchemaVersion = 4 }).Decode());
    }

    [Fact]
    public void Merge_DislikeAndLoveChanges_ReportsRatingConflict()
    {
        var baseline = SyncItem.From(new WatchItem { Title = "Test title" });
        var local = baseline with { ExtendedRating = WatchRating.Disliked };
        var remote = baseline with { IsLiked = true, ExtendedRating = WatchRating.Loved };

        var merged = WatchItemThreeWayMerge.Merge(baseline, local, remote, SyncChoice.Cloud, out var conflict);

        Assert.True(conflict);
        Assert.Equal(WatchRating.Loved, merged!.Rating);
    }
}
