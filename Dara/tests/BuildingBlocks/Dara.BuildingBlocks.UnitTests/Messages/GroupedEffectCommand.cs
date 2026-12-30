using System.Text.Json.Serialization;
using Dara.BuildingBlocks.Application.Commands;

namespace Dara.BuildingBlocks.UnitTests.Messages;

public record GroupedEffectCommand(string Name, string Group) : IConcurrencyLimitedInternalCommand
{
    [JsonIgnore]
    public string ConcurrencyGroup => Group;
}
