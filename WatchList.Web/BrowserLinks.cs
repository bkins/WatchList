namespace WatchList.Web;

public static class BrowserLinks
{
    public static string? HttpUrl(string? value)
    {
        return Uri.TryCreate(value, UriKind.Absolute, out var uri)
            && uri.Scheme is "http" or "https"
            && uri.UserInfo.Length == 0
            ? uri.AbsoluteUri
            : null;
    }
}
