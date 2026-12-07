using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace WatchList.Web.Pages;

public sealed class EditTitleModel(WebSyncConnection connection) : PageModel
{
    public Guid Id { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string Version { get; private set; } = string.Empty;
    public bool Liked { get; private set; }
    public string? Message { get; private set; }

    public async Task<IActionResult> OnGetAsync(Guid id, CancellationToken cancellationToken)
    {
        Id = id;
        try
        {
            var remote = await connection.OpenAsync(cancellationToken);
            var item = await SyncTitleEditor.ReadAsync(remote, id, cancellationToken);
            if (item is null)
                return NotFound();

            Title = item.Title;
            Version = SyncTitleEditor.Version(item);
            Liked = item.IsLiked;
        }
        catch (Exception exception) when (IsSyncFailure(exception, cancellationToken))
        {
            Message = "The synced title is unavailable. Reload the page to try again.";
            Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        }

        return Page();
    }

    public async Task<IActionResult> OnPostAsync(Guid id, string version, bool liked, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid || id == Guid.Empty || string.IsNullOrWhiteSpace(version) || version.Length != 64)
            return BadRequest();

        try
        {
            var remote = await connection.OpenAsync(cancellationToken);
            var result = await SyncTitleEditor.SaveAsync(remote, id, version, liked, cancellationToken);
            if (result == TitleSaveStatus.Saved)
            {
                TempData["TitleSaved"] = "Like preference saved to the shared list.";
                return RedirectToPage("/Index");
            }

            if (result == TitleSaveStatus.Conflict)
            {
                Response.StatusCode = StatusCodes.Status409Conflict;
                Message = "The title changed since you opened it. Review the latest version before saving again.";
                Id = id;
                return Page();
            }
        }
        catch (Exception exception) when (IsSyncFailure(exception, cancellationToken))
        {
            // Save status is unknown until Firebase can be read again.
        }

        Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        Id = id;
        Version = version;
        Liked = liked;
        Message = "The save could not be confirmed. You can retry the same change or reload the title.";
        return Page();
    }

    private static bool IsSyncFailure(Exception exception, CancellationToken cancellationToken)
    {
        return exception is HttpRequestException or IOException or InvalidDataException or UnauthorizedAccessException
                            or System.Text.Json.JsonException or System.Security.Cryptography.CryptographicException
               || exception is OperationCanceledException && !cancellationToken.IsCancellationRequested;
    }
}
