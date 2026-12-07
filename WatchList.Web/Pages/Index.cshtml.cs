using Microsoft.AspNetCore.Mvc.RazorPages;
using SQLite;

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
    public bool Unavailable { get; private set; }
    public int ListCount { get; private set; }
    public string? Freshness { get; private set; }
    public bool EditingEnabled => editingConnection is not null;

    public void OnGet(string? search, string? category)
    {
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
            Categories = titles.Select(title => title.DisplayCategory)
                               .Distinct(StringComparer.Ordinal)
                               .Order(StringComparer.CurrentCultureIgnoreCase)
                               .ToArray();
            Category = Categories.Contains(category, StringComparer.Ordinal) ? category! : string.Empty;

            Titles = titles.Where(title => Category.Length == 0 || title.DisplayCategory == Category)
                           .Where(title => title.Title?.Contains(Search, StringComparison.CurrentCultureIgnoreCase) == true
                                           || Search.Length == 0)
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
}
