using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace WatchList.Web.Pages;

public sealed class EditTitleModel(WebSyncConnection connection, WebTitleSettings settings) : PageModel
{
    [BindProperty]
    public Guid Id { get; set; }

    [BindProperty]
    public string? Version { get; set; }

    [BindProperty]
    public TitleDraft Draft { get; set; } = new();

    public bool CanSave { get; private set; }
    public bool ShowDraft { get; private set; }
    public string? Message { get; private set; }

    public async Task<IActionResult> OnGetAsync(Guid? id, CancellationToken cancellationToken)
    {
        if (id is null)
        {
            Id = Guid.NewGuid();
            CanSave = true;
            ShowDraft = true;
            return Page();
        }

        Id = id.Value;
        try
        {
            var remote = await connection.OpenAsync(cancellationToken);
            var item = await SyncTitleEditor.ReadAsync(remote, Id, cancellationToken);
            if (item is null)
                return NotFound();

            Version = SyncTitleEditor.Version(item);
            Draft = TitleDraft.From(item);
            CanSave = true;
            ShowDraft = true;
        }
        catch (Exception exception) when (WebSyncFailure.IsRecoverable(exception, cancellationToken))
        {
            Message = "The synced title is unavailable. Reload the page to try again.";
            Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        }

        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (Id == Guid.Empty || (Version is not null && Version.Length != 64))
            return BadRequest();

        CanSave = true;
        ShowDraft = true;
        if (string.IsNullOrWhiteSpace(Draft.Title))
            ModelState.AddModelError("Draft.Title", "Enter a title.");

        if (!ModelState.IsValid)
            return Page();

        try
        {
            var remote = await connection.OpenAsync(cancellationToken);
            var result = await SyncTitleEditor.SaveDraftAsync(remote, Id, Version, Draft, settings.WatchedCategory, cancellationToken);
            if (result == TitleSaveStatus.Saved)
            {
                TempData["TitleSaved"] = "Title saved to the shared list. Allow up to 30 seconds for the dashboard to refresh.";
                return RedirectToPage("/Index");
            }

            if (result == TitleSaveStatus.Conflict)
            {
                Response.StatusCode = StatusCodes.Status409Conflict;
                CanSave = false;
                Message = "The list changed during editing. Your draft is below. Open the latest version in a new tab before applying it.";
                return Page();
            }
        }
        catch (Exception exception) when (WebSyncFailure.IsRecoverable(exception, cancellationToken))
        {
            // Preserve the draft so the same request can be retried.
        }

        Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        Message = "The save could not be confirmed. You can retry the same change.";
        return Page();
    }
}
