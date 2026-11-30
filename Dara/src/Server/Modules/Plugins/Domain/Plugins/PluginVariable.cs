using Dara.Server.BuildingBlocks.Domain;
using Dara.Server.Modules.Plugins.Domain.Types;

namespace Dara.Server.Modules.Plugins.Domain.Plugins;

// a setting of the plugin with a simple type; installations keep only values the user changed
public class PluginVariable : Entity
{
    // bindings and installation values point at the id, so the key can change
    public PluginVariableId Id { get; private set; }

    public string Key { get; private set; }

    public TypeDescription Type { get; private set; }

    // json value every installation has until the user changes it
    public string DefaultJson { get; private set; }

    // ef core fills the properties
#pragma warning disable CS8618
    private PluginVariable() { }
#pragma warning restore CS8618

    private PluginVariable(string key, TypeDescription type, string defaultJson)
    {
        Id = new PluginVariableId(Guid.NewGuid());
        Key = key.Trim();
        Type = type;
        DefaultJson = defaultJson;
    }

    internal static PluginVariable Create(string key, TypeDescription type, string defaultJson)
    {
        return new PluginVariable(key, type, defaultJson);
    }
}
