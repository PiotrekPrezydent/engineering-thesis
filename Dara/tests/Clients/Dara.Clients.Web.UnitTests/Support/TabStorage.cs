using Microsoft.JSInterop;

namespace Dara.Clients.Web.UnitTests.Support;

// the scripts of the page: what the tab keeps about the acting client (daraActing of panel.js)
public sealed class TabStorage : IJSRuntime
{
    public string? ActingClient { get; set; }

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
    {
        switch (identifier)
        {
            case "daraActing.load":
                return ValueTask.FromResult((TValue)(object?)ActingClient!);
            case "daraActing.save":
                ActingClient = (string?)args![0];
                break;
            case "daraActing.forget":
                ActingClient = null;
                break;
        }

        return default;
    }

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) =>
        InvokeAsync<TValue>(identifier, args);
}
