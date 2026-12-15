using System.Text.Json;
using Dara.Contracts.Plugins.Responses;
using Dara.Contracts.Types;

namespace Dara.Clients.Cli.Input;

// the typed value of an installation setting as the json the server keeps: a text parameter takes the typed characters
// as they are, any other type must be typed as json (42, true, [1,2], '{"a":1}'); the server checks it against the type
public static class SettingValueReader
{
    public static string ToValueJson(ParameterResponse parameter, string typed)
    {
        if (parameter.Type.Kind == TypeKind.String)
            return JsonSerializer.Serialize(typed);

        try
        {
            using var document = JsonDocument.Parse(typed);
            return document.RootElement.GetRawText();
        }
        catch (JsonException)
        {
            throw new CommandUsageException($"the value of {parameter.Name} must be json, e.g. 42, true or '[1,2]', not {typed}");
        }
    }
}
