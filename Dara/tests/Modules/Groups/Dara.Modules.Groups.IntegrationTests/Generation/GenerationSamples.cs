using Dara.Modules.Groups.Application.AgentRuns.Planning;
using Dara.Modules.Groups.Domain.AgentOwners;
using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Domain.Members;
using Dara.Modules.Groups.Domain.Members.Tools;
using Dara.Modules.Groups.Domain.Types;
using Dara.Modules.Groups.Infrastructure.AgentRuns.Planning.Providers;
using Dara.Testing;

namespace Dara.Modules.Groups.IntegrationTests.Generation;

// tools of two devices as a run freezes them
internal static class GenerationSamples
{
    public static readonly MemberId PhoneId = new(Guid.NewGuid());
    public static readonly MemberId LaptopId = new(Guid.NewGuid());
    private static readonly UserId OwnerId = new(Guid.NewGuid());

    // a tool with the member that runs it; every tool comes from an installation of its own
    public sealed record SampleTool(MemberId MemberId, string MemberName, RunTool Tool)
    {
        public ToolId ToolId => Tool.ToolId;

        public static implicit operator RunTool(SampleTool tool) => tool.Tool;
    }

    public static SampleTool Tool(MemberId memberId, string memberName, string methodKey, IReadOnlyList<ToolParameter> parameters,
        TypeDescriptor? returns = null, string? description = null)
    {
        return new SampleTool(memberId, memberName,
            new RunTool(new ToolId(new InstallationId(Guid.NewGuid()), methodKey), description ?? $"{methodKey} description", parameters, returns));
    }

    // members in the order of their first tool
    public static GroupSnapshot GroupOf(IEnumerable<SampleTool> tools, string name = "Home")
    {
        return new GroupSnapshot(name, tools
            .GroupBy(t => t.MemberId)
            .Select(g => new MemberSnapshot(g.Key, OwnerId, g.First().MemberName, g.Select(t => t.Tool).ToList()))
            .ToList());
    }

    public static ToolParameter Required(string name, TypeDescriptor type) => new(name, $"{name} description", type, true, null);

    public static ToolParameter Optional(string name, TypeDescriptor type, string? defaultJson) => new(name, $"{name} description", type, false, defaultJson);

    public static SampleTool SaveFile { get; } = Tool(PhoneId, "Bob's phone", "FileTools.SaveFile",
        [Required("path", new StringType { Pattern = "/.*" }), Required("content", new StringType())], new BooleanType());

    public static SampleTool GetLevel { get; } = Tool(PhoneId, "Bob's phone", "Battery.GetLevel", [],
        new IntegerType { Minimum = 0, Maximum = 100 });

    public static SampleTool Notify { get; } = Tool(LaptopId, "Alice laptop", "Notifications.Notify",
        [Required("message", new StringType { MaxLength = 200 }), Optional("level", new IntegerType { Minimum = 1, Maximum = 3 }, "1")]);

    public static IReadOnlyList<SampleTool> Tools { get; } = [SaveFile, GetLevel, Notify];

    public static GroupSnapshot SampleGroup { get; } = GroupOf(Tools);

    public static PlanGenerationRequest Request(string? apiKey = "test-key", string provider = GoogleChatClientProvider.Name,
        string model = "gemini-test", GroupSnapshot? group = null, string prompt = "save my battery level")
    {
        var configuration = new AgentConfigurationSnapshot(OwnerId, new AgentConfigurationId(Guid.NewGuid()), null, provider, model,
            new Uri("http://localhost:11434"), "");
        return new PlanGenerationRequest(new AgentRunId(Guid.NewGuid()), prompt, TestTime.Now, "Bob's phone", configuration, apiKey, group ?? SampleGroup);
    }
}
