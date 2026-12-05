namespace WatchList.Web;

public sealed record CloudBrowseState(IReadOnlyList<BrowseTitle>? Titles, string? Status);
