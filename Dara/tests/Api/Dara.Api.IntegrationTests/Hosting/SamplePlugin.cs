using System.Text.Json;
using Dara.Contracts.Plugins.Requests;
using Dara.Contracts.Plugins.Values;

namespace Dara.Api.IntegrationTests.Hosting;

// a real plugin of the repository as an uploaded file
public static class SamplePlugin
{
    public static byte[] File => Read("Randomizer");

    // has a method that takes as long as it is told to
    public static byte[] ClockFile => Read("Clock");

    // the same plugin as another file: a .dll may have more bytes after its end
    public static byte[] OtherFile => [.. File, 0];

    // a new plugin; without a server it goes to the default one
    public static FormContent Form(string name, Guid? serverId = null, byte[]? file = null, ChangeDocumentationRequest? documentation = null)
    {
        var fields = new Dictionary<string, string> { [PluginFormFields.Name] = name };
        if (serverId is { } id)
            fields[PluginFormFields.ServerId] = id.ToString();
        if (documentation is not null)
            fields[PluginFormFields.Documentation] = JsonSerializer.Serialize(documentation, JsonSerializerOptions.Web);
        return new FormContent(fields, PluginFormFields.File, file ?? File);
    }

    // the next release of a plugin
    public static FormContent Release(byte[]? file = null) => new(new Dictionary<string, string>(), PluginFormFields.File, file ?? File);

    private static byte[] Read(string name) => System.IO.File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, $"Dara.Plugins.{name}.dll"));
}
