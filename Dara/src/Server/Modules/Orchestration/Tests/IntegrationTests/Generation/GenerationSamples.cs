using Dara.Server.Modules.Orchestration.Application.AgentRuns.GenerateExecutionPlan;
using Dara.Server.Modules.Orchestration.Domain.AgentRuns;
using Dara.Server.Modules.Orchestration.Domain.Participants;
using Dara.Server.Modules.Orchestration.Domain.Types;
using Dara.Server.Modules.Orchestration.Infrastructure.AgentRuns.Generation;

namespace Dara.Server.Modules.Orchestration.IntegrationTests.Generation;

// tools of two devices as a run freezes them
internal static class GenerationSamples
{
    public static readonly ParticipantId PhoneId = new(Guid.NewGuid());
    public static readonly ParticipantId LaptopId = new(Guid.NewGuid());

    public static RunTool Tool(ParticipantId participantId, string participantName, string name, IReadOnlyList<ToolParameter> parameters,
        TypeDescription? returns = null, string? description = null)
    {
        return new RunTool(new ToolId(Guid.NewGuid()), participantId, participantName, name, description ?? $"{name} description",
            parameters, returns);
    }

    public static ToolParameter Required(string name, TypeDescription type) => new(name, $"{name} description", type, true, null);

    public static ToolParameter Optional(string name, TypeDescription type, string? defaultJson) => new(name, $"{name} description", type, false, defaultJson);

    public static RunTool SaveFile { get; } = Tool(PhoneId, "Bob's phone", "FileTools.SaveFile",
        [Required("path", new StringType { Pattern = "/.*" }), Required("content", new StringType())], new BooleanType());

    public static RunTool GetLevel { get; } = Tool(PhoneId, "Bob's phone", "Battery.GetLevel", [],
        new IntegerType { Minimum = 0, Maximum = 100 });

    public static RunTool Notify { get; } = Tool(LaptopId, "Alice laptop", "Notifications.Notify",
        [Required("message", new StringType { MaxLength = 200 }), Optional("level", new IntegerType { Minimum = 1, Maximum = 3 }, "1")]);

    public static IReadOnlyList<RunTool> Tools { get; } = [SaveFile, GetLevel, Notify];

    public static PlanGenerationRequest Request(string apiKey = "test-key", string provider = GoogleChatClientProvider.Name,
        string model = "gemini-test", IReadOnlyList<RunTool>? tools = null)
    {
        return new PlanGenerationRequest("save my battery level", "Bob's phone",
            new RunSettings("Home", provider, model, new Uri("http://localhost:11434")), apiKey, tools ?? Tools);
    }
}
