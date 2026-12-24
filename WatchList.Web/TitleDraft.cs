using WatchLists.MVVM.Models;
using WatchLists.Services.ReliableSync;

namespace WatchList.Web;

public sealed class TitleDraft
{
    public string? Title { get; set; }
    public string? Type { get; set; }
    public string? Category { get; set; }
    public string? StreamingService { get; set; }
    public string? DeepLinkUri { get; set; }
    public bool Watched { get; set; }
    public WatchRating Rating { get; set; }

    public static TitleDraft From(SyncItem item)
    {
        return new TitleDraft
               {
                   Title            = item.Title
                 , Type             = item.Type
                 , Category         = item.Category
                 , StreamingService = item.StreamingService
                 , DeepLinkUri       = item.DeepLinkUri
                 , Watched           = item.IsWatched
                 , Rating            = item.Rating
               };
    }

    public SyncItem Apply(Guid id, SyncItem? current, string watchedCategory)
    {
        var item = current ?? SyncItem.From(new WatchItem { Id = id });
        var category = Category?.Trim() ?? string.Empty;
        var previousCategory = item.PreviousCategory;
        if (Watched && !item.IsWatched)
        {
            previousCategory = category.Equals(watchedCategory, StringComparison.OrdinalIgnoreCase)
                ? string.Empty : category;
            category = watchedCategory;
        }
        else if (!Watched && item.IsWatched)
        {
            if (!string.IsNullOrWhiteSpace(previousCategory))
                category = previousCategory;

            previousCategory = string.Empty;
        }

        var rating = WatchRatings.Store(Rating);
        return item with
               {
                   Title            = Title?.Trim() ?? string.Empty
                 , Type             = Type?.Trim() ?? string.Empty
                 , Category         = category
                 , StreamingService = StreamingService?.Trim() ?? string.Empty
                 , DeepLinkUri       = DeepLinkUri?.Trim() ?? string.Empty
                 , PreviousCategory = previousCategory
                 , IsWatched        = Watched
                 , IsLiked          = rating.IsLiked
                 , ExtendedRating   = rating.ExtendedRating
               };
    }
}
