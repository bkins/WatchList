using SQLite;

namespace WatchList.Web;

public sealed class WatchListReader(string databasePath)
{
    public List<BrowseTitle> ReadTitles()
    {
        ThrowIfRestorePending();

        using var connection = new SQLiteConnection(databasePath, SQLiteOpenFlags.ReadOnly)
                               {
                                   BusyTimeout = TimeSpan.FromSeconds(2)
                               };
        var hasDeletedFlag = connection.GetTableInfo("WatchItems")
                                       .Any(column => column.Name.Equals("IsDeleted", StringComparison.OrdinalIgnoreCase));
        var titles = connection.Query<BrowseTitle>(hasDeletedFlag
            ? "SELECT Title, Category FROM WatchItems WHERE IsDeleted = 0 OR IsDeleted IS NULL"
            : "SELECT Title, Category FROM WatchItems");

        ThrowIfRestorePending();
        return titles;
    }

    private void ThrowIfRestorePending()
    {
        if (File.Exists(databasePath + ".restore-pending"))
            throw new IOException("WatchList has a pending database restore.");
    }
}
