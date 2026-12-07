using WatchLists.Services.ReliableSync;

namespace WatchList.Web;

public sealed class WebSyncConnection : IDisposable
{
    private readonly WebCloudPairingStore _store;
    private readonly HttpClient _http = WebCloudFeed.CreateClient();

    internal WebSyncConnection(WebCloudPairingStore store) => _store = store;

    public async Task<IReliableSyncRemote> OpenAsync(CancellationToken cancellationToken)
    {
        var pairing = _store.Read();
        var database = pairing.Profile.Validate(WebCloudFeed.AllowEmulator);
        var identity = new FirebaseIdentityClient(_http);
        var session = await identity.RefreshAsync(pairing.Profile, database, pairing.Credential.RefreshToken, cancellationToken);
        if (session.UserId != pairing.Credential.UserId)
            throw new InvalidDataException("The Firebase account changed.");

        return new FirebaseReliableSyncRemote(_http, database, pairing.Profile, session);
    }

    public void Dispose() => _http.Dispose();
}
