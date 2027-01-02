using System.Diagnostics.CodeAnalysis;
using Dara.Clients.Sdk.Configuration;

namespace Dara.Clients.Desktop.Device;

// the address of the server as the user types it. Only the scheme, the computer and the port count, so the address of any
// page of the panel works too; without a scheme it is http on this computer and https elsewhere
public static class ServerAddress
{
    public static bool TryParse(string? text, [NotNullWhen(true)] out Uri? address, [NotNullWhen(false)] out string? problem)
    {
        address = null;
        problem = null;
        text = text?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            problem = "Enter the address of the server.";
            return false;
        }

        if (!text.Contains("://") && Uri.TryCreate("http://" + text, UriKind.Absolute, out var local))
            text = (local.IsLoopback ? "http://" : "https://") + text;

        if (!Uri.TryCreate(text, UriKind.Absolute, out var typed) || typed.Scheme is not ("http" or "https") || typed.Host.Length == 0)
        {
            problem = "This is not the address of a server. Write it like https://dara.example.com or http://127.0.0.1:5273.";
            return false;
        }

        if (!DaraClientOptions.IsSecure(typed))
        {
            problem = "This address would send the sign-in and the plugins over the network as plain text. Use https.";
            return false;
        }

        address = new UriBuilder(typed.Scheme, typed.Host, typed.Port).Uri;
        return true;
    }

    // without the slash at the end, as a person writes it
    public static string Show(Uri address) => address.GetLeftPart(UriPartial.Authority);
}
