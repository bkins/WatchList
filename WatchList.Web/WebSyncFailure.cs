using System.Security.Cryptography;
using System.Text.Json;

namespace WatchList.Web;

internal static class WebSyncFailure
{
    public static bool IsRecoverable(Exception exception, CancellationToken cancellationToken)
    {
        return exception is HttpRequestException or IOException or InvalidDataException or UnauthorizedAccessException
                            or JsonException or CryptographicException
               || exception is OperationCanceledException && !cancellationToken.IsCancellationRequested;
    }
}
