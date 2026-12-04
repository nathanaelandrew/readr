using Readr.Models;

namespace Readr.Services;

public enum ToastKind { Info, Error }

/// <summary>Open the shelf editor: Editing = null makes a new shelf. OnSaved gets the new/updated shelf.</summary>
public sealed record ShelfEditorRequest(Mood? Editing, Action<Mood>? OnSaved);

/// <summary>One message at the bottom of the screen, optionally with a button such as "Undo".</summary>
public sealed record ToastMessage(int Id, string Text, string Icon, ToastKind Kind, string? ActionLabel, Action? Action, int DurationMs);

/// <summary>Small app-wide UI state: opening the "add book" sheet and showing toasts.</summary>
public class UiState
{
    public event Action? AddBookRequested;
    public event Action? ToastChanged;
    public event Action<ShelfEditorRequest>? ShelfEditorRequested;
    public event Action? ShortcutsRequested;

    /// <summary>The toast on screen right now, or null.</summary>
    public ToastMessage? Toast { get; private set; }

    private CancellationTokenSource? _toastCts;
    private int _nextId;

    public void RequestAddBook() => AddBookRequested?.Invoke();

    /// <summary>Opens the keyboard shortcuts sheet.</summary>
    public void ShowShortcuts() => ShortcutsRequested?.Invoke();

    /// <param name="onCreated">Called with the new shelf, e.g. to put the current book on it.</param>
    public void RequestNewShelf(Action<Mood>? onCreated = null)
        => ShelfEditorRequested?.Invoke(new ShelfEditorRequest(null, onCreated));

    public void RequestEditShelf(Mood shelf, Action<Mood>? onSaved = null)
        => ShelfEditorRequested?.Invoke(new ShelfEditorRequest(shelf, onSaved));

    /// <param name="actionLabel">Text of an optional button, e.g. "Undo".</param>
    /// <param name="action">What the button does. The toast closes when it's pressed.</param>
    public void ShowToast(string message, string icon = "sprout",
                          string? actionLabel = null, Action? action = null, int durationMs = 3200)
        => Show(new ToastMessage(++_nextId, message, icon, ToastKind.Info, actionLabel, action, durationMs));

    /// <summary>Something went wrong. Stays a little longer so there's time to read it.</summary>
    public void ShowError(string message)
        => Show(new ToastMessage(++_nextId, message, "info", ToastKind.Error, null, null, 5000));

    public void DismissToast()
    {
        _toastCts?.Cancel();
        Toast = null;
        ToastChanged?.Invoke();
    }

    public void RunToastAction()
    {
        var action = Toast?.Action;
        DismissToast();
        action?.Invoke();
    }

    private void Show(ToastMessage toast)
    {
        _toastCts?.Cancel();
        _toastCts = new CancellationTokenSource();

        Toast = toast;
        ToastChanged?.Invoke();
        _ = HideLaterAsync(toast.Id, toast.DurationMs, _toastCts.Token);
    }

    private async Task HideLaterAsync(int id, int ms, CancellationToken token)
    {
        try { await Task.Delay(ms, token); }
        catch (TaskCanceledException) { return; }

        if (Toast?.Id != id) return;
        Toast = null;
        ToastChanged?.Invoke();
    }
}