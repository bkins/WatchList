namespace WatchList.Web;

public sealed class BrowseTitle
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Category { get; set; }

    public string DisplayCategory => string.IsNullOrWhiteSpace(Category) ? "Currently Watching" : Category;
}
