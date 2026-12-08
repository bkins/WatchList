using Microsoft.AspNetCore.Mvc.RazorPages;
using SQLite;
using WatchLists.Services.MuseImport;

namespace WatchList.Web.Pages;

public sealed class IndexModel(WatchListReader     reader
                             , ICloudBrowseFeed    cloudFeed
                             , ILogger<IndexModel> logger
                             , WebSyncConnection?  editingConnection = null) : PageModel
{
    public string Search { get; private set; } = string.Empty;
    public string Category { get; private set; } = string.Empty;
    public string[] Categories { get; private set; } = [];
    public BrowseTitle[] Titles { get; private set; } = [];
    public bool Watched { get; private set; }
    public bool Unavailable { get; private set; }
    public int ListCount { get; private set; }
    public int WatchedCount { get; private set; }
    public IReadOnlyDictionary<string, int> CategoryCounts { get; private set; } = new Dictionary<string, int>();
    public UnverifiedMuseRecommendation[] Unverified { get; private set; } = [];
    public bool UnverifiedUnavailable { get; private set; }
    public string? Freshness { get; private set; }
    public bool EditingEnabled => editingConnection is not null;

    public void OnGet(string? search, string? category, bool watched)
    {
        Watched = watched;
        Search = search?.Trim() ?? string.Empty;

        try
        {
            var cloud = cloudFeed.State;
            Freshness = cloud.Status;
            if (EditingEnabled && cloud.Titles is null)
            {
                Freshness = "The synced list is unavailable. Try again shortly.";
                Unavailable = true;
                Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
                return;
            }
            var titles = cloud.Titles ?? (IReadOnlyList<BrowseTitle>)reader.ReadTitles();
            ListCount = titles.Count;
            WatchedCount = titles.Count(title => title.Item.IsWatched);
            var unverified = ReadUnverified();
            var counts = titles.GroupBy(title => title.DisplayCategory, StringComparer.Ordinal)
                               .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);
            if (unverified.Count > 0)
                counts["Unverified"] = counts.GetValueOrDefault("Unverified") + unverified.Count;

            CategoryCounts = counts;
            Categories = counts.Keys.Order(StringComparer.CurrentCultureIgnoreCase).ToArray();
            Category = Categories.Contains(category, StringComparer.Ordinal) ? category! : string.Empty;
            if (!Watched && (Category.Length == 0 || Category == "Unverified"))
                Unverified = unverified.Where(entry => entry.Title.Contains(Search, StringComparison.OrdinalIgnoreCase))
                                       .OrderBy(entry => entry.Title, StringComparer.CurrentCultureIgnoreCase)
                                       .ToArray();

            Titles = titles.Where(title => Category.Length == 0 || title.DisplayCategory == Category)
                           .Where(title => !Watched || title.Item.IsWatched)
                           .Where(title => title.Matches(Search))
                           .OrderBy(title => title.Title, StringComparer.CurrentCultureIgnoreCase)
                           .ToArray();
        }
        catch (Exception exception) when (exception is SQLiteException or IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(exception, "The WatchList database could not be read.");
            Unavailable = true;
            Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        }
    }

    private List<UnverifiedMuseRecommendation> ReadUnverified()
    {
        try
        {
            return reader.ReadUnverified();
        }
        catch (Exception exception) when (exception is SQLiteException or IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(exception, "The Windows host's Unverified queue could not be read.");
            UnverifiedUnavailable = true;
            return [];
        }
    }
}
