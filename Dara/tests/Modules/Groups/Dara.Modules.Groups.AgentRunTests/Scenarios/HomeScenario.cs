using Dara.Modules.Groups.AgentRunTests.Hosting;
using Dara.Modules.Groups.AgentRunTests.Providers;
using Dara.Modules.Groups.Application.AgentOwners.Commands.AddAgentConfiguration;
using Dara.Modules.Groups.Application.AgentOwners.Commands.AddApiKey;
using Dara.Modules.Groups.Application.GroupMessages.Commands.SendGroupMessage;
using Dara.Modules.Groups.Application.Groups.Commands.ChooseGroupAgent;
using Dara.Modules.Groups.Application.Groups.Commands.CreateGroup;
using Dara.Modules.Groups.Application.Groups.Commands.JoinGroup;
using Dara.Modules.Groups.Application.Members.InternalCommands.CreateMember;
using Dara.Modules.Groups.Application.Members.InternalCommands.ReplaceMemberTools;
using Dara.Modules.Groups.Domain.GroupMessages;
using Dara.Modules.Plugins.Integration.Tools;
using Dara.Modules.Plugins.Integration.Types;

namespace Dara.Modules.Groups.AgentRunTests.Scenarios;

// alice's phone owns the group "Home" with alice's laptop, both plugin hosts with tools; the key and the agent configuration of
// one provider slot belong to alice's account and the group uses that configuration
public sealed class HomeScenario
{
    public const string SetBrightness = "Lights.SetBrightness";
    public const string TakePhoto = "Camera.TakePhoto";
    public const string GetPhotosFolder = "Photos.GetFolder";
    public const string SaveFile = "FileTools.SaveFile";

    public Guid OwnerId { get; } = Guid.NewGuid();
    public Guid PhoneId { get; } = Guid.NewGuid();
    public Guid LaptopId { get; } = Guid.NewGuid();
    public Guid GroupId { get; private set; }

    public IReadOnlyList<Guid> MemberIds => [PhoneId, LaptopId];

    public static async Task<HomeScenario> CreateAsync(AgentRunHost host, ProviderSlot slot)
    {
        var scenario = new HomeScenario();
        await AddMemberAsync(host, scenario.PhoneId, scenario.OwnerId, "Alice-Phone", [Tools.GetPhotosFolder(), Tools.SaveFile()]);
        await AddMemberAsync(host, scenario.LaptopId, scenario.OwnerId, "Alice-Laptop", [Tools.TakePhoto(), Tools.SetBrightness()]);

        var apiKeyId = await host.ExecuteAsync<AddApiKeyCommand, Guid>(
            new AddApiKeyCommand(scenario.OwnerId, $"slot {slot.Number}", slot.Provider!, slot.ApiKey!));
        var configurationId = await host.ExecuteAsync<AddAgentConfigurationCommand, Guid>(new AddAgentConfigurationCommand(
            scenario.OwnerId, $"slot {slot.Number}", slot.Provider!, slot.Model!, apiKeyId, slot.Endpoint?.ToString(), ""));

        var group = await host.ExecuteAsync<CreateGroupCommand, CreateGroupResult>(new CreateGroupCommand(scenario.PhoneId, "Home"));
        scenario.GroupId = group.GroupId;
        await host.ExecuteAsync(new JoinGroupCommand(scenario.GroupId, scenario.LaptopId, group.JoinCode));
        await host.ExecuteAsync(new ChooseGroupAgentCommand(scenario.GroupId, scenario.PhoneId, configurationId));

        return scenario;
    }

    // a prompt of the phone in the agent channel, the id of the run it started
    public async Task<Guid> PromptAsync(AgentRunHost host, string text)
    {
        var sent = await host.ExecuteAsync<SendGroupMessageCommand, SendGroupMessageResult>(
            new SendGroupMessageCommand(GroupId, PhoneId, nameof(MessageChannel.Agent), text));

        return sent.AgentRunId ?? throw new InvalidOperationException("the prompt started no run");
    }

    private static async Task AddMemberAsync(AgentRunHost host, Guid memberId, Guid userId, string name, IReadOnlyList<ToolDto> tools)
    {
        await host.ExecuteAsync(new CreateMemberCommand(memberId, userId, "PluginHost", name));
        await host.ExecuteAsync(new ReplaceMemberToolsCommand(memberId, Guid.NewGuid(), 1, tools));
    }

    // the methods of the plugins as their manifests describe them
    private static class Tools
    {
        public static ToolDto SetBrightness() => new(HomeScenario.SetBrightness, "Sets the brightness of the lamp in one room of the flat",
        [
            new ToolParameterDto("room", "room of the lamp, for example kitchen or bedroom", new TypeDto("string", false), true, null),
            new ToolParameterDto("level", "brightness in percent", new TypeDto("integer", false, Minimum: 0, Maximum: 100), true, null)
        ], new TypeDto("boolean", false));

        public static ToolDto TakePhoto() => new(HomeScenario.TakePhoto, "Takes a photo with the camera and returns the photo as text",
            [new ToolParameterDto("quality", "jpeg quality", new TypeDto("integer", false, Minimum: 1, Maximum: 100), false, null)],
            new TypeDto("string", false));

        public static ToolDto GetPhotosFolder() => new(HomeScenario.GetPhotosFolder, "Returns the path of the folder of photos", [],
            new TypeDto("string", false));

        public static ToolDto SaveFile() => new(HomeScenario.SaveFile, "Saves a text file at the path",
        [
            new ToolParameterDto("path", "absolute path of the file", new TypeDto("string", false, Pattern: "/.*"), true, null),
            new ToolParameterDto("content", "content of the file", new TypeDto("string", false), true, null)
        ], new TypeDto("boolean", false));
    }
}
