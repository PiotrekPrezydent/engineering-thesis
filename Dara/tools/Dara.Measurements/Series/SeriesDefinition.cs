using System.Text.Json.Nodes;

namespace Dara.Measurements.Series;

// Settings has everything that shapes a result (parameters, versions of the code, the sql server, the answer key), Units
// the order drawn with Seed
public sealed record SeriesDefinition(
    string Id,
    string Mode,
    bool IsTrial,
    DateTime CreatedAt,
    int Seed,
    JsonObject Settings,
    IReadOnlyList<string> Units);
