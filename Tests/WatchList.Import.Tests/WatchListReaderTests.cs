extern alias WatchListWeb;

using SQLite;
using WatchLists.MVVM.Models;
using Xunit;
using WatchListReader = WatchListWeb::WatchList.Web.WatchListReader;

namespace WatchList.Import.Tests;

public sealed class WatchListReaderTests
{
    [Fact]
    public void ReadTitles_WithDesktopDatabase_ExcludesDeletedAndSeesLaterCommits()
    {
        using var database = new DisposableImportDatabase();
        database.Connection.Insert(new WatchItem { Title = "First" });
        database.Connection.Insert(new WatchItem
                                   {
                                       Title     = "Deleted"
                                     , IsDeleted = true
                                   });
        var reader = new WatchListReader(database.DatabasePath);
        var before = DatabaseFingerprint(database.DatabasePath);

        var firstRead = reader.ReadTitles();
        var after = DatabaseFingerprint(database.DatabasePath);
        database.Connection.Insert(new WatchItem
                                   {
                                       Title    = "Second"
                                     , Category = "Favorites"
                                   });
        var secondRead = reader.ReadTitles();

        Assert.Equal(before, after);
        var first = Assert.Single(firstRead);
        Assert.Equal("First", first.Title);
        Assert.Equal("Currently Watching", first.DisplayCategory);
        Assert.Equal(2, secondRead.Count);
        Assert.Contains(secondRead, title => title.Title == "Second" && title.DisplayCategory == "Favorites");
    }

    [Fact]
    public void ReadTitles_WithLegacyTableAndMissingDeleteFlag_ReadsWithoutMigrating()
    {
        using var database = new DisposableImportDatabase();
        database.Connection.DropTable<WatchItem>();
        database.Connection.Execute("CREATE TABLE WatchItems (Title TEXT, Category TEXT)");
        database.Connection.Execute("INSERT INTO WatchItems (Title, Category) VALUES ('Legacy', NULL)");
        var reader = new WatchListReader(database.DatabasePath);

        var title = Assert.Single(reader.ReadTitles());

        Assert.Equal("Legacy", title.Title);
        Assert.Equal("Currently Watching", title.DisplayCategory);
        Assert.DoesNotContain(database.Connection.GetTableInfo("WatchItems"), column => column.Name == "IsDeleted");
    }

    [Fact]
    public void ReadTitles_WithMissingDatabase_DoesNotCreateAFile()
    {
        using var database = new DisposableImportDatabase();
        var missingPath = Path.Combine(database.DirectoryPath, "missing.db");
        var reader = new WatchListReader(missingPath);

        Assert.ThrowsAny<SQLiteException>(() => reader.ReadTitles());

        Assert.False(File.Exists(missingPath));
    }

    [Fact]
    public void ReadTitles_WithPendingRestore_ReportsUnavailability()
    {
        using var database = new DisposableImportDatabase();
        File.WriteAllText(database.DatabasePath + ".restore-pending", string.Empty);
        var reader = new WatchListReader(database.DatabasePath);

        Assert.Throws<IOException>(() => reader.ReadTitles());
    }

    private static byte[] DatabaseFingerprint(string path)
    {
        using var stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        return System.Security.Cryptography.SHA256.HashData(stream);
    }
}
