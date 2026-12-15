using System.Text.Json;

namespace Dara.Clients.Web.Api.Http;

// the one json setting of the panel for requests and answers: web defaults (camelCase, case-insensitive reading);
// statuses and kinds are strings in the contracts, so no enum converter is needed
public static class PanelJson
{
    public static JsonSerializerOptions Options { get; } = new(JsonSerializerDefaults.Web);
}
