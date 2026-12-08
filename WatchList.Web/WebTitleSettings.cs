using System.Text.Json;

namespace WatchList.Web;

public sealed class WebTitleSettings(string directory)
{
    public string WatchedCategory
    {
        get
        {
            try
            {
                var value = JsonSerializer.Deserialize<string>(File.ReadAllText(Path.Combine(directory, "WatchedCategory.json")));
                if (!string.IsNullOrWhiteSpace(value))
                    return value;
            }
            catch (Exception exception) when (exception is IOException or JsonException or UnauthorizedAccessException)
            {
                // Match the native default when the setting cannot be read.
            }

            return "Finished Watching";
        }
    }
}
