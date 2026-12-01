using Dara.Server.BuildingBlocks.Domain;
using Dara.Server.Modules.Orchestration.Domain.Participants;
using Dara.Server.Modules.Orchestration.Domain.Types;

namespace Dara.Server.Modules.Orchestration.Domain.AgentRuns;

// a tool frozen at the start of a run, with the name of its device for the prompt
public record RunTool(
    ToolId ToolId,
    ParticipantId ParticipantId,
    string ParticipantName,
    string Name,
    string Description,
    IReadOnlyList<ToolParameter> Parameters,
    TypeDescription? Returns) : IValueObject
{
    public static RunTool From(ParticipantToolSnapshot tool, string participantName)
    {
        return new RunTool(tool.ToolId, tool.ParticipantId, participantName, tool.Name, tool.Description, tool.Parameters, tool.Returns);
    }
}
