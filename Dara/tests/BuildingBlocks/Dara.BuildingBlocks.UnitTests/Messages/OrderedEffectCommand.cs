using System.Text.Json.Serialization;
using Dara.BuildingBlocks.Application.Commands;

namespace Dara.BuildingBlocks.UnitTests.Messages;

public record OrderedEffectCommand(string Name, string Key) : IOrderedInternalCommand
{
    [JsonIgnore]
    public string OrderingKey => Key;
}
