using Dara.Server.BuildingBlocks.Domain.Exceptions;
using Dara.Server.Modules.Orchestration.Domain.Groups;
using Dara.Server.Modules.Orchestration.Domain.Participants;
using Dara.Server.Modules.Orchestration.Domain.Types;

namespace Dara.Server.Modules.Orchestration.UnitTests;

// a function of a plugin before an installation offers it
internal record SampleFunction(string Name, string Description, IReadOnlyList<ToolParameter> Parameters, TypeDescription? Returns);

// a client with the tools of one installation, as an agent run takes it
internal record SampleClient(ParticipantSnapshot Participant, IReadOnlyList<ParticipantToolSnapshot> Tools)
{
    public ParticipantId Id => Participant.ParticipantId;

    public ParticipantToolSnapshot Tool(string functionName) => Tools.Single(t => t.Name == functionName);
}

// two clients with a few functions and a group around them; each test breaks one thing
internal static class OrchestrationSamples
{
    public static StringType Text => new();

    public static IntegerType Integer => new();

    public static NumberType Number => new();

    public static BooleanType Boolean => new();

    public static ArrayType ListOf(TypeDescription items) => new(items);

    public static ToolParameter Required(string name, TypeDescription type) => new(name, $"{name} description", type, true, null);

    public static ToolParameter Optional(string name, TypeDescription type, string? defaultJson = null)
        => new(name, $"{name} description", type, false, defaultJson);

    public static SampleFunction Function(string name, params ToolParameter[] parameters) => new(name, $"{name} description", parameters, null);

    public static SampleFunction SaveFile => new("FileTools.SaveFile", "Saves a file",
    [
        Required("path", Text with { Pattern = "/.*" }),
        Required("content", Text),
        Optional("overwrite", Boolean, "false")
    ], Boolean);

    public static SampleFunction ReadFile => new("FileTools.ReadFile", "Reads a file", [Required("path", Text)], Text);

    public static SampleFunction GetBatteryLevel => new("Battery.GetLevel", "Battery level in percent",
        [], Integer with { Minimum = 0, Maximum = 100 });

    public static SampleFunction Ping => Function("Network.Ping");

    public static SampleFunction Notify => new("Notifications.Notify", "Shows a notification",
    [
        Required("message", Text with { MaxLength = 200 }),
        Optional("level", Integer with { Minimum = 1, Maximum = 3 }, "1")
    ], null);

    public static SampleFunction SetVolume => Function("Audio.SetVolume", Required("level", Number));

    public static SampleFunction ListFiles => new("FileTools.ListFiles", "Lists files of a folder",
        [Required("folder", Text)], ListOf(Text));

    public static SampleFunction SendFiles => Function("FileTools.SendFiles", Required("paths", ListOf(Text)));

    public static ParticipantTool ToolOf(SampleFunction function, InstallationId installation, ToolId? id = null)
        => ParticipantTool.Create(id ?? new ToolId(Guid.NewGuid()), installation, function.Name, function.Description,
            function.Parameters, function.Returns);

    public static SampleClient Client(string name, params SampleFunction[] functions)
    {
        var participant = Participant.Create(new ParticipantId(Guid.NewGuid()), name);
        var installation = new InstallationId(Guid.NewGuid());
        participant.ReplaceInstallationTools(installation, 1, functions.Select(f => ToolOf(f, installation)).ToList());

        return new SampleClient(participant.ToSnapshot(), participant.ToToolSnapshots());
    }

    public static SampleClient Phone => Client("Bob's phone", SaveFile, ReadFile, GetBatteryLevel, Ping);

    public static SampleClient Laptop => Client("Alice laptop", Notify, SetVolume, ListFiles, SendFiles);

    public static Group GroupOf(params SampleClient[] clients)
    {
        var group = Group.CreateDefault(new GroupId(Guid.NewGuid()), "Home", clients[0].Id);
        foreach (var client in clients.Skip(1))
            group.AddParticipant(client.Id);

        return group;
    }

    public static BuisnessRuleValidationException AssertBroken<TRule>(Action action)
    {
        var exception = Assert.Throws<BuisnessRuleValidationException>(action);
        Assert.IsType<TRule>(exception.BrokenRule);
        return exception;
    }
}
