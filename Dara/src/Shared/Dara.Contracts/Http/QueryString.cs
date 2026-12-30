using System.Text;

namespace Dara.Contracts.Http;

// builds the addresses with a query, parameters without a value are left out
internal static class QueryString
{
    public static string Append(string address, params ReadOnlySpan<(string Name, string? Value)> parameters)
    {
        var result = new StringBuilder(address);
        var separator = '?';

        foreach (var (name, value) in parameters)
        {
            if (value is null)
                continue;

            result.Append(separator).Append(name).Append('=').Append(Uri.EscapeDataString(value));
            separator = '&';
        }

        return result.ToString();
    }
}
