namespace WatchLists.MVVM.Models;

public static class WatchRatings
{
    public static IList<string> Labels { get; } =
        Array.AsReadOnly(new[] { "Unrated", "Didn't like it", "Liked it", "Loved it" });

    public static WatchRating Resolve(bool isLiked, WatchRating? extendedRating)
        => extendedRating ?? (isLiked ? WatchRating.Liked : WatchRating.Unrated);

    public static (bool IsLiked, WatchRating? ExtendedRating) Store(WatchRating rating)
    {
        return rating switch
        {
            WatchRating.Unrated  => (false, null)
          , WatchRating.Disliked => (false, WatchRating.Disliked)
          , WatchRating.Liked    => (true, null)
          , WatchRating.Loved    => (true, WatchRating.Loved)
          , _ => throw new ArgumentOutOfRangeException(nameof(rating))
        };
    }
}
