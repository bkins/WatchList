using System.Text;
using WatchLists.Services.ReliableSync;

namespace WatchList.Web;

internal static class WebCloudSetup
{
    public static async Task PairAsync(WebCloudPairingStore store, string desktopDatabasePath)
    {
        if (Console.IsInputRedirected)
            throw new InvalidOperationException("Use an interactive Windows terminal for pairing.");

        var profilePath = Path.Combine(Path.GetDirectoryName(desktopDatabasePath)!, "ReliableSyncProfile.json");
        var profile = File.Exists(profilePath)
            ? SyncJson.Read<FirebaseSyncProfile>(await File.ReadAllTextAsync(profilePath))
            : new FirebaseSyncProfile(Prompt("Firebase database root"), Prompt("Firebase API key"),
                                      Prompt("Firebase email"), Prompt("Pairing code"), false);
        var database = profile.Validate(WebCloudFeed.AllowEmulator);
        Console.Write("Firebase password: ");
        var password = ReadPassword();
        using var http = WebCloudFeed.CreateClient();
        var session = await new FirebaseIdentityClient(http).SignInAsync(profile, database, password, CancellationToken.None);
        var remote = new FirebaseReliableSyncRemote(http, database, profile, session);
        var existing = await remote.FetchAsync(CancellationToken.None);
        _ = existing.Envelope?.Decode() ?? throw new InvalidDataException("Sync the phone to this pairing before pairing WatchList Web.");
        store.Save(new WebCloudPairing(profile, new FirebaseCredential(session.UserId, session.RefreshToken)));
        Console.WriteLine("WatchList Web is paired. Restart the web host to read synced titles.");
    }

    private static string Prompt(string label)
    {
        Console.Write($"{label}: ");
        return Console.ReadLine()?.Trim() ?? string.Empty;
    }

    private static string ReadPassword()
    {
        var password = new StringBuilder();
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter)
            {
                Console.WriteLine();
                return password.ToString();
            }
            if (key.Key == ConsoleKey.Backspace && password.Length > 0)
                password.Length--;
            else if (!char.IsControl(key.KeyChar))
                password.Append(key.KeyChar);
        }
    }
}
