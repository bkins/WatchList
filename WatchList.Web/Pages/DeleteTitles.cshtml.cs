using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WatchLists.Services.ReliableSync;

namespace WatchList.Web.Pages;

public sealed class DeleteTitlesModel(WebSyncConnection connection, ICloudBrowseFeed feed) : PageModel
{
    public BrowseTitle[] Titles { get; private set; } = [];
    public bool Confirming { get; private set; }
    public bool CanDelete { get; private set; }
    public string? Message { get; private set; }

    [BindProperty]
    public string[] Selected { get; set; } = [];

    public void OnGet(string? search, string? category, bool watched, bool selectAll)
    {
        var titles = feed.State.Titles;
        if (titles is null)
        {
            Message = "The synced list is unavailable. Try again shortly.";
            Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            return;
        }

        Titles = titles.Where(title => string.IsNullOrEmpty(category) || title.DisplayCategory == category)
                       .Where(title => !watched || title.Item.IsWatched)
                       .Where(title => title.Matches(search?.Trim() ?? string.Empty))
                       .OrderBy(title => title.Title, StringComparer.CurrentCultureIgnoreCase)
                       .ToArray();
        if (selectAll)
            Selected = Titles.Select(Selection).ToArray();
    }

    public async Task<IActionResult> OnPostPreviewAsync(CancellationToken cancellationToken)
    {
        if (Selected.Length == 0)
        {
            Message = "Select at least one title before reviewing deletion.";
            return Page();
        }

        if (!ReadSelection(out var versions))
            return BadRequest();

        try
        {
            var remote = await connection.OpenAsync(cancellationToken);
            var snapshot = (await remote.FetchAsync(cancellationToken)).Envelope?.Decode();
            var items = snapshot?.Items.Where(item => !item.IsDeleted && versions.ContainsKey(item.Id)).ToArray();
            if (items is null || items.Length != versions.Count || items.Any(item => versions[item.Id] != SyncTitleEditor.Version(item)))
            {
                Response.StatusCode = StatusCodes.Status409Conflict;
                Message = "The selected titles have changed. Return to the list and select them again.";
                return Page();
            }

            Titles = items.Select(item => new BrowseTitle(item.ToWatchItem(), [])).ToArray();
            Confirming = true;
            CanDelete = true;
        }
        catch (Exception exception) when (WebSyncFailure.IsRecoverable(exception, cancellationToken))
        {
            Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            Message = "The synced list is unavailable. Return to the list and try again shortly.";
        }

        return Page();
    }

    public async Task<IActionResult> OnPostConfirmAsync(CancellationToken cancellationToken)
    {
        if (Selected.Length == 0)
        {
            Message = "Select at least one title before reviewing deletion.";
            return Page();
        }

        if (!ReadSelection(out var versions))
            return BadRequest();

        Confirming = true;
        Titles = feed.State.Titles?.Where(title => versions.ContainsKey(title.Id)).ToArray() ?? [];
        try
        {
            var remote = await connection.OpenAsync(cancellationToken);
            var result = await SyncTitleEditor.DeleteAsync(remote, versions, cancellationToken);
            if (result == TitleSaveStatus.Saved)
            {
                TempData["TitleSaved"] = "Selection deleted from the shared list. Allow up to 30 seconds for the dashboard to refresh.";
                return RedirectToPage("/Index");
            }
            if (result == TitleSaveStatus.Conflict)
            {
                Response.StatusCode = StatusCodes.Status409Conflict;
                Message = "At least one selected title changed. Review the list before trying again.";
                return Page();
            }
        }
        catch (Exception exception) when (WebSyncFailure.IsRecoverable(exception, cancellationToken))
        {
            // Keep the same versioned selection available for retry.
        }

        CanDelete = true;
        Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        Message = "Deletion could not be confirmed. You can retry the same selection.";
        return Page();
    }

    public static string Selection(BrowseTitle title)
    {
        return $"{title.Id:N}:{SyncTitleEditor.Version(SyncItem.From(title.Item))}";
    }

    private bool ReadSelection(out Dictionary<Guid, string> versions)
    {
        versions = [];
        foreach (var selection in Selected)
        {
            var parts = selection.Split(':');
            if (parts.Length != 2 || !Guid.TryParseExact(parts[0], "N", out var id)
                || id == Guid.Empty || parts[1].Length != 64 || !versions.TryAdd(id, parts[1]))
                return false;
        }

        return versions.Count > 0;
    }
}
