using System.Security.Cryptography;

namespace Dara.Api.IntegrationTests.Hosting;

// everything a route can name
public sealed record Ids(
    Guid User,
    Guid Client,
    Guid ApiKey,
    Guid Configuration,
    Guid Group,
    Guid Member,
    Guid AgentRun,
    Guid ToolCall,
    Guid Server,
    Guid Plugin,
    Guid Release,
    string FileHash,
    Guid Installation)
{
    // ids of nothing
    public static Ids Unknown() => new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
        Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32)), Guid.NewGuid());
}
