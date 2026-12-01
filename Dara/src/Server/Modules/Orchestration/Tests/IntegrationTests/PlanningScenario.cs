using Dara.Server.Modules.Orchestration.Application.Groups.AddParticipantToGroup;
using Dara.Server.Modules.Orchestration.Application.Groups.CreateGroup;
using Dara.Server.Modules.Orchestration.Application.Groups.EditApiKey;
using Dara.Server.Modules.Orchestration.Application.Groups.EditChatClientProviderName;
using Dara.Server.Modules.Orchestration.Application.Groups.EditClientModelName;
using Dara.Server.Modules.Orchestration.Application.Participants.CreateParticipant;
using Dara.Server.Modules.Orchestration.Application.Participants.ReplaceInstallationTools;
using Dara.Server.Modules.Orchestration.Domain.AgentRuns;
using Dara.Server.Modules.Plugins.Integration;
using Microsoft.EntityFrameworkCore;

namespace Dara.Server.Modules.Orchestration.IntegrationTests;

// bob's phone owns the group "Home" with bob's laptop, both with tools of one installation and agent settings of the owner
public class PlanningScenario
{
    public const string ApiKey = "test-api-key-not-real-1234567890";
    public const string ModelName = "gemini-test";

    public static ToolDto SaveFile(Guid id) => new(id, "FileTools.SaveFile", "Saves a file",
    [
        new ToolParameterDto("path", "where", new TypeDto("string", false, Pattern: "/.*"), true, null),
        new ToolParameterDto("content", "what", new TypeDto("string", false), true, null)
    ], new TypeDto("boolean", false));

    public static ToolDto GetPhotosFolder(Guid id) => new(id, "Photos.GetFolder", "Folder of photos", [], new TypeDto("string", false));

    public static ToolDto TakePhoto(Guid id) => new(id, "Camera.TakePhoto", "Takes a photo with the camera",
        [new ToolParameterDto("quality", "jpeg quality", new TypeDto("integer", false, Minimum: 1, Maximum: 100), false, "80")],
        new TypeDto("string", false));

    public Guid GroupId { get; } = Guid.NewGuid();
    public Guid PhoneId { get; } = Guid.NewGuid();
    public Guid LaptopId { get; } = Guid.NewGuid();
    public Guid StrangerId { get; } = Guid.NewGuid();

    public Guid PhoneInstallationId { get; } = Guid.NewGuid();
    public Guid LaptopInstallationId { get; } = Guid.NewGuid();

    public Guid SaveFileId { get; } = Guid.NewGuid();
    public Guid GetPhotosFolderId { get; } = Guid.NewGuid();
    public Guid TakePhotoId { get; } = Guid.NewGuid();

    public IReadOnlyList<ToolDto> PhoneTools => [SaveFile(SaveFileId), GetPhotosFolder(GetPhotosFolderId)];
    public IReadOnlyList<ToolDto> LaptopTools => [TakePhoto(TakePhotoId)];

    public static async Task<PlanningScenario> CreateAsync(OrchestrationModuleHost host, bool withSettings = true)
    {
        var scenario = new PlanningScenario();
        await scenario.AddParticipantAsync(host, scenario.PhoneId, "Bob-Phone", scenario.PhoneInstallationId, scenario.PhoneTools);
        await scenario.AddParticipantAsync(host, scenario.LaptopId, "Bob-Laptop", scenario.LaptopInstallationId, scenario.LaptopTools);
        await scenario.AddParticipantAsync(host, scenario.StrangerId, "Eve-Phone", Guid.NewGuid(), [SaveFile(Guid.NewGuid())]);

        await host.ExecuteAsync(new CreateGroupCommand(scenario.GroupId, scenario.PhoneId, "Home"));
        await host.ExecuteAsync(new AddParticipantToGroupCommand(scenario.GroupId, scenario.LaptopId));

        if (withSettings)
        {
            await host.ExecuteAsync(new EditChatClientProviderNameCommand(scenario.GroupId, scenario.PhoneId, "google"));
            await host.ExecuteAsync(new EditClientModelNameCommand(scenario.GroupId, scenario.PhoneId, ModelName));
            await host.ExecuteAsync(new EditApiKeyCommand(scenario.GroupId, scenario.PhoneId, ApiKey));
        }

        return scenario;
    }

    public async Task<IReadOnlyList<AgentRun>> ReadRunsAsync(OrchestrationModuleHost host)
    {
        return await host.ReadAsync<IReadOnlyList<AgentRun>>(async readModel => await readModel.Query<AgentRun>()
            .Include(r => r.Plan)
            .ThenInclude(p => p!.Steps)
            .Where(r => r.GroupId.Match(GroupId))
            .ToListAsync());
    }

    private async Task AddParticipantAsync(OrchestrationModuleHost host, Guid participantId, string name, Guid installationId,
        IReadOnlyList<ToolDto> tools)
    {
        await host.ExecuteAsync(new CreateParticipantCommand(participantId, name));
        await host.ExecuteAsync(new ReplaceInstallationToolsCommand(participantId, installationId, 1, tools));
    }
}
