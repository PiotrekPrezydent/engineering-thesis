using System.Text.Json.Serialization;
using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Plugins.Application.Cascades.CreateCollectionSubscriber;

// queued on a new account; tolerant, it is retried until it succeeds
public record CreateCollectionSubscriberCommand(Guid UserId) : IOrderedInternalCommand
{
    // queued commands of one user run in order
    [JsonIgnore]
    public string OrderingKey => $"user:{UserId}";
}
