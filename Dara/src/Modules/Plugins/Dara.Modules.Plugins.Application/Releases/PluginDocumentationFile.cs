using System.Text.Json;
using Dara.Modules.Plugins.Domain.Plugins.Documentation;

namespace Dara.Modules.Plugins.Application.Releases;

// documentation that lies next to a .dll on a server, the same json an upload takes; it hides the limits of the device from
// the model, so a file with broken documentation is not used without it
public record PluginDocumentationFile(IReadOnlyList<MethodDocumentation> Methods)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true
    };

    // lights.dll has lights.documentation.json
    public static string KeyFor(string assemblyKey)
    {
        return Path.ChangeExtension(assemblyKey, ".documentation.json");
    }

    // JsonException when a field is missing or has a wrong type
    public static PluginDocumentationFile Read(byte[] content)
    {
        return JsonSerializer.Deserialize<PluginDocumentationFile>(content, JsonOptions) ?? throw new JsonException("the documentation is null");
    }
}
