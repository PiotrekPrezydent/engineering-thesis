using System.Text.Json.Nodes;
using Dara.Measurements.Servers;

namespace Dara.Measurements.Series;

public static class SeriesSettings
{
    // what every series depends on, whatever it measures
    public static JsonObject Common(ServerBuild build, string sqlServer)
    {
        return new JsonObject
        {
            ["commit"] = build.Commit,
            ["configuration"] = build.Configuration,
            ["build"] = build.Hash,
            ["sqlServer"] = sqlServer,
            ["server"] = new JsonObject(ServerStack.ChangedSettings.Select(s => KeyValuePair.Create(s.Key, (JsonNode?)s.Value)))
        };
    }
}
