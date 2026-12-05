using WatchLists.Services.ReliableSync;

namespace WatchList.Web;

internal sealed record WebCloudPairing(FirebaseSyncProfile Profile, FirebaseCredential Credential);
