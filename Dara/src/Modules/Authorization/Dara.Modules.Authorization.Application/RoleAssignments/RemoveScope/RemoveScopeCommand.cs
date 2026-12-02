using System.Text.Json.Serialization;
using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Authorization.Application.RoleAssignments.RemoveScope;

// a resource is gone for good (ScopeRemovedIntegrationEvent)
public record RemoveScopeCommand(string ScopeCode, Guid ScopeId) : IOrderedInternalCommand
{
    [JsonIgnore]
    public string OrderingKey => $"scope:{ScopeId}";
}
