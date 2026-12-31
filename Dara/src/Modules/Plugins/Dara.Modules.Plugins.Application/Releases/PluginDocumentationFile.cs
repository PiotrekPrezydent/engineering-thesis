using System.Text;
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

    // JsonException when a field is missing or has a wrong type; the serializer lets a null into a list
    public static PluginDocumentationFile Read(byte[] content)
    {
        // editors of windows put a mark of the encoding first, the serializer takes it for a wrong json
        var json = content.AsSpan();
        if (json.StartsWith(Encoding.UTF8.Preamble))
        {
            json = json[Encoding.UTF8.Preamble.Length..];
        }

        var file = JsonSerializer.Deserialize<PluginDocumentationFile>(json, JsonOptions);
        if (file is null || file.Methods.Any(m => m is null || m.Parameters.Any(p => p is null)))
        {
            throw new JsonException("the documentation or a part of it is null");
        }

        return file;
    }
}
