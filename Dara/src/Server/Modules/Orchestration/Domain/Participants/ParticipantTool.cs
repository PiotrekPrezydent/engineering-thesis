using Dara.Server.BuildingBlocks.Domain;
using Dara.Server.Modules.Orchestration.Domain.Types;

namespace Dara.Server.Modules.Orchestration.Domain.Participants;

// an enabled function of an enabled installation the participant offers now
public class ParticipantTool : Entity
{
    public ToolId Id { get; private set; }

    public InstallationId InstallationId { get; private set; }

    // the name of the function in its plugin, Class.Method
    public string Name { get; private set; }

    public string Description { get; private set; }

    public IReadOnlyList<ToolParameter> Parameters { get; private set; }

    // null for a function without a result
    public TypeDescription? Returns { get; private set; }

#pragma warning disable CS8618
    private ParticipantTool()
    {
    }
#pragma warning restore CS8618

    private ParticipantTool(ToolId id, InstallationId installationId, string name, string description,
        IReadOnlyList<ToolParameter> parameters, TypeDescription? returns)
    {
        Id = id;
        InstallationId = installationId;
        Name = name;
        Description = description;
        Parameters = parameters;
        Returns = returns;
    }

    public static ParticipantTool Create(ToolId id, InstallationId installationId, string name, string description,
        IReadOnlyList<ToolParameter> parameters, TypeDescription? returns)
    {
        return new ParticipantTool(id, installationId, name, description, parameters.ToList(), returns);
    }

    // a tool that stays keeps its instance, ef cannot track a removed and an added row with one key
    internal void UpdateFrom(ParticipantTool tool)
    {
        Name = tool.Name;
        Description = tool.Description;
        Parameters = tool.Parameters;
        Returns = tool.Returns;
    }

    internal ParticipantToolSnapshot ToSnapshot(ParticipantId participantId)
    {
        return new ParticipantToolSnapshot(Id, participantId, InstallationId, Name, Description, Parameters, Returns);
    }
}
