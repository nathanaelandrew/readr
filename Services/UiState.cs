namespace Readr.Services;

/// <summary>Small app-wide UI state: opening the "add book" sheet and showing toasts.</summary>
public class UiState
{
    public event Action? AddBookRequested;
    public event Action? ToastChanged;

    public string? Toast { get; private set; }
    public string ToastIcon { get; private set; } = "sprout";

    private CancellationTokenSource? _toastCts;

    public void RequestAddBook() => AddBookRequested?.Invoke();

    public async void ShowToast(string message, string icon = "sprout")
    {
        _toastCts?.Cancel();
        _toastCts = new CancellationTokenSource();
        var token = _toastCts.Token;

        Toast = message;
        ToastIcon = icon;
        ToastChanged?.Invoke();

        try
        {
            await Task.Delay(3200, token);
            Toast = null;
            ToastChanged?.Invoke();
        }
        catch (TaskCanceledException) { }
    }
}
