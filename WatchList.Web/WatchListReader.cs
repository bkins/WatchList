using SQLite;
using WatchLists.MVVM.Models;
using WatchLists.Services.MuseImport;

namespace WatchList.Web;

public sealed class WatchListReader(string databasePath)
{
    public List<BrowseTitle> ReadTitles()
    {
        ThrowIfRestorePending();
        using var connection = Open();
        var hasDeletedFlag = connection.GetTableInfo("WatchItems")
                                       .Any(column => column.Name.Equals("IsDeleted", StringComparison.OrdinalIgnoreCase));
        var items = connection.Query(new TableMapping(typeof(WatchItem)), hasDeletedFlag
            ? "SELECT * FROM WatchItems WHERE IsDeleted = 0 OR IsDeleted IS NULL"
            : "SELECT * FROM WatchItems").Cast<WatchItem>();
        var recommendations = ReadExisting<MovieRecommendation>(connection)
                              .Where(link => link.IsRemoved != true)
                              .ToLookup(link => link.WatchItemId);
        var titles = items.Select(item => new BrowseTitle(item, recommendations[item.Id].ToArray())).ToList();

        ThrowIfRestorePending();
        return titles;
    }

    public List<UnverifiedMuseRecommendation> ReadUnverified()
    {
        ThrowIfRestorePending();
        using var connection = Open();
        var entries = ReadExisting<UnverifiedMuseRecommendation>(connection);
        ThrowIfRestorePending();
        return entries;
    }

    private SQLiteConnection Open()
    {
        return new SQLiteConnection(databasePath, SQLiteOpenFlags.ReadOnly)
               {
                   BusyTimeout = TimeSpan.FromSeconds(2)
               };
    }

    private static List<T> ReadExisting<T>(SQLiteConnection connection) where T : new()
    {
        var mapping = new TableMapping(typeof(T));
        return connection.GetTableInfo(mapping.TableName).Count == 0
            ? []
            : connection.Query(mapping, $"SELECT * FROM \"{mapping.TableName}\"").Cast<T>().ToList();
    }

    private void ThrowIfRestorePending()
    {
        if (File.Exists(databasePath + ".restore-pending"))
            throw new IOException("WatchList has a pending database restore.");
    }
}
