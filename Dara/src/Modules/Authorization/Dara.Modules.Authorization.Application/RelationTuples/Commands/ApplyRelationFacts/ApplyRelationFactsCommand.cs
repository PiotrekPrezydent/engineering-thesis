using System.Text.Json.Serialization;
using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Integration.Authorization;

namespace Dara.Modules.Authorization.Application.RelationTuples.Commands.ApplyRelationFacts;

// the relations a module added and removed in one save, in their order; SourceSequence orders the saves of one module
public record ApplyRelationFactsCommand(string Module, long SourceSequence, IReadOnlyList<RelationFactData> Facts) : IOrderedInternalCommand
{
    // one change of the graph at a time, so the check of the sequence and the write have no race
    [JsonIgnore]
    public string OrderingKey => "authorization:graph";
}
