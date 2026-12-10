using Dara.Modules.Groups.Application.AgentOwners.Commands.AddAgentConfiguration;
using Dara.Modules.Groups.Application.AgentOwners.Commands.AddApiKey;
using Dara.Modules.Groups.Application.Groups.Commands.ChooseGroupAgent;
using Dara.Modules.Groups.Application.Groups.Commands.CreateGroup;
using Dara.Modules.Groups.Application.Groups.Commands.JoinGroup;
using Dara.Modules.Groups.Application.Members.Commands.CreateMember;
using Dara.Modules.Groups.Application.Members.Commands.ReplaceMemberTools;
using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Domain.Groups;
using Dara.Modules.Plugins.Integration.Tools;
using Dara.Modules.Plugins.Integration.Types;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Groups.IntegrationTests;

// bob's phone owns the group "Home" with bob's laptop, both connected with tools of one installation; bob's account has a key and
// a configuration of the agent the group uses; eve's phone is in no group
public class PlanningScenario
{
    public const string ApiKey = "test-api-key-not-real-1234567890";
    public const string ModelName = "gemini-test";

    public static ToolDto SaveFile() => new("FileTools.SaveFile", "Saves a file",
    [
        new ToolParameterDto("path", "where", new TypeDto("string", false, Pattern: "/.*"), true, null),
        new ToolParameterDto("content", "what", new TypeDto("string", false), true, null)
    ], new TypeDto("boolean", false));

    public static ToolDto GetPhotosFolder() => new("Photos.GetFolder", "Folder of photos", [], new TypeDto("string", false));

    public static ToolDto TakePhoto() => new("Camera.TakePhoto", "Takes a photo with the camera",
        [new ToolParameterDto("quality", "jpeg quality", new TypeDto("integer", false, Minimum: 1, Maximum: 100), false, null)],
        new TypeDto("string", false));

    public Guid GroupId { get; private set; }
    public string JoinCode { get; private set; } = "";
    public Guid BobId { get; } = Guid.NewGuid();
    public Guid EveId { get; } = Guid.NewGuid();
    public Guid PhoneId { get; } = Guid.NewGuid();
    public Guid LaptopId { get; } = Guid.NewGuid();
    public Guid StrangerId { get; } = Guid.NewGuid();
    public Guid ApiKeyId { get; private set; }
    public Guid ConfigurationId { get; private set; }

    public Guid PhoneInstallationId { get; } = Guid.NewGuid();
    public Guid LaptopInstallationId { get; } = Guid.NewGuid();

    public static async Task<PlanningScenario> CreateAsync(GroupsModuleHost host, bool withAgent = true)
    {
        var scenario = new PlanningScenario();
        await AddMemberAsync(host, scenario.PhoneId, scenario.BobId, "Bob-Phone", scenario.PhoneInstallationId, [SaveFile(), GetPhotosFolder()]);
        await AddMemberAsync(host, scenario.LaptopId, scenario.BobId, "Bob-Laptop", scenario.LaptopInstallationId, [TakePhoto()]);
        await AddMemberAsync(host, scenario.StrangerId, scenario.EveId, "Eve-Phone", Guid.NewGuid(), [SaveFile()]);
        host.Connections.Connect(scenario.PhoneId, scenario.LaptopId, scenario.StrangerId);

        scenario.ApiKeyId = await host.ExecuteAsync<AddApiKeyCommand, Guid>(new AddApiKeyCommand(scenario.BobId, "main", "google", ApiKey));
        scenario.ConfigurationId = await host.ExecuteAsync<AddAgentConfigurationCommand, Guid>(
            new AddAgentConfigurationCommand(scenario.BobId, "default", "google", ModelName, scenario.ApiKeyId, null, ""));

        var group = await host.ExecuteAsync<CreateGroupCommand, CreateGroupResult>(new CreateGroupCommand(scenario.PhoneId, "Home"));
        scenario.GroupId = group.GroupId;
        scenario.JoinCode = group.JoinCode;
        await host.ExecuteAsync(new JoinGroupCommand(scenario.GroupId, scenario.LaptopId, scenario.JoinCode));

        if (withAgent)
            await host.ExecuteAsync(new ChooseGroupAgentCommand(scenario.GroupId, scenario.PhoneId, scenario.ConfigurationId));

        return scenario;
    }

    public async Task<IReadOnlyList<AgentRun>> ReadRunsAsync(GroupsModuleHost host)
    {
        var groupId = new GroupId(GroupId);
        return await host.ReadAsync<IReadOnlyList<AgentRun>>(async readModel => await readModel.Query<AgentRun>()
            .Include(r => r.Plan)
            .ThenInclude(p => p!.Steps)
            .Where(r => r.GroupId == groupId)
            .ToListAsync());
    }

    private static async Task AddMemberAsync(GroupsModuleHost host, Guid memberId, Guid userId, string name, Guid installationId,
        IReadOnlyList<ToolDto> tools)
    {
        await host.ExecuteAsync(new CreateMemberCommand(memberId, userId, "PluginHost", name));
        await host.ExecuteAsync(new ReplaceMemberToolsCommand(memberId, installationId, 1, tools));
    }
}
