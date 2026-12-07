using System.Net;
using WatchLists.Services.ReliableSync;

namespace WatchList.Web;

internal sealed class WebCloudFeed(WebCloudPairingStore store, ILogger<WebCloudFeed> logger) : BackgroundService, ICloudBrowseFeed
{
#if DEBUG
    internal const bool AllowEmulator = true;
#else
    internal const bool AllowEmulator = false;
#endif
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan AuthenticationInterval = TimeSpan.FromMinutes(30);
    private CloudBrowseState _state = new(null, null);

    public CloudBrowseState State => Volatile.Read(ref _state);

    public static HttpClient CreateClient()
    {
        return new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
               {
                   Timeout = TimeSpan.FromSeconds(20)
               };
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!store.Exists)
            return;

        using var http = CreateClient();
        using var timer = new PeriodicTimer(PollInterval);
        var identity = new FirebaseIdentityClient(http);
        WebCloudPairing? pairing = null;
        FirebaseReliableSyncRemote? remote = null;
        var tokenExpires = DateTimeOffset.MinValue;
        Volatile.Write(ref _state, new CloudBrowseState(null, "Checking Firebase. Showing the Windows list for now."));

        do
        {
            try
            {
                pairing ??= store.Read();
                var database = pairing.Profile.Validate(AllowEmulator);
                if (remote is null || DateTimeOffset.UtcNow >= tokenExpires)
                {
                    var session = await identity.RefreshAsync(pairing.Profile, database, pairing.Credential.RefreshToken, stoppingToken);
                    if (session.UserId != pairing.Credential.UserId)
                        throw new InvalidDataException("The Firebase account changed.");

                    pairing = pairing with { Credential = new FirebaseCredential(session.UserId, session.RefreshToken) };
                    remote = new FirebaseReliableSyncRemote(http, database, pairing.Profile, session);
                    tokenExpires = DateTimeOffset.UtcNow + AuthenticationInterval;
                }

                var result = await remote.FetchAsync(stoppingToken);
                var snapshot = result.Envelope?.Decode() ?? throw new InvalidDataException("The paired Firebase list is missing.");
                var titles = snapshot.Items.Where(item => !item.IsDeleted)
                                     .Select(item => new BrowseTitle
                                                     {
                                                         Id       = item.Id
                                                       , Title    = item.Title
                                                       , Category = item.Category
                                                     })
                                     .ToArray();
                Volatile.Write(ref _state, new CloudBrowseState(titles, "Showing the synced list."));
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                remote = null;
                var last = State.Titles;
                var message = last is null
                    ? "Firebase is unavailable. Showing the Windows list."
                    : "Firebase is unavailable. Showing the last synced list.";
                Volatile.Write(ref _state, new CloudBrowseState(last, message));
                logger.LogWarning("The WatchList cloud refresh failed ({FailureType}).", exception.GetType().Name);
            }
        }
        while (!stoppingToken.IsCancellationRequested && await timer.WaitForNextTickAsync(stoppingToken));
    }
}
