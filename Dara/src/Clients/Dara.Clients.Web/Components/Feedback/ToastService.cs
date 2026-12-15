namespace Dara.Clients.Web.Components.Feedback;

// short messages (a success) shown by the Toasts component for a few seconds
public sealed class ToastService
{
    private readonly List<Toast> toasts = [];

    public IReadOnlyList<Toast> Items => toasts;
    public event Action? Changed;

    public void Success(string message) => Add(message, "success");
    public void Info(string message) => Add(message, "info");

    private void Add(string message, string kind)
    {
        var toast = new Toast(Guid.NewGuid(), message, kind);
        toasts.Add(toast);
        Changed?.Invoke();
        _ = RemoveLaterAsync(toast);
    }

    public void Dismiss(Toast toast)
    {
        if (toasts.Remove(toast))
            Changed?.Invoke();
    }

    private async Task RemoveLaterAsync(Toast toast)
    {
        await Task.Delay(TimeSpan.FromSeconds(4));
        Dismiss(toast);
    }
}

public sealed record Toast(Guid Id, string Message, string Kind);
