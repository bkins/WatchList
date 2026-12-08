using WatchLists.MVVM.Models;
using WatchLists.Services.MuseImport;

namespace WatchList.Web;

public sealed record BrowseTitle(WatchItem Item, IReadOnlyList<MovieRecommendation> Recommendations)
{
    public Guid Id => Item.Id;
    public string Title => Item.Title;
    public string DisplayCategory => string.IsNullOrWhiteSpace(Item.Category) ? "Currently Watching" : Item.Category;

    public bool Matches(string search)
    {
        return search.Length == 0
            || Title?.Contains(search, StringComparison.OrdinalIgnoreCase) == true
            || Recommendations.SelectMany(RecommendationMetadata.SearchValues)
                              .Any(value => value.Contains(search, StringComparison.OrdinalIgnoreCase));
    }
}
