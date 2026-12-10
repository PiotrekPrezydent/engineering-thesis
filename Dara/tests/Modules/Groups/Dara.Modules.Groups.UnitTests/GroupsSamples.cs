using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.Modules.Groups.Domain.AgentOwners;
using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Domain.Groups;
using Dara.Modules.Groups.Domain.Members;
using Dara.Modules.Groups.Domain.Members.Tools;
using Dara.Modules.Groups.Domain.Types;

namespace Dara.Modules.Groups.UnitTests;

// a method of a plugin before an installation offers it
internal record SampleFunction(string Name, string Description, IReadOnlyList<ToolParameter> Parameters, TypeDescriptor? Returns);

// a client with the tools of one installation
internal record SampleClient(Member Member)
{
    public MemberId Id => Member.Id;

    // as an agent run takes it
    public MemberSnapshot Snapshot => new(Member.Id, Member.UserId, Member.Name,
        Member.Installations.SelectMany(i => i.Tools.Select(t => RunTool.From(i.Id, t))).ToList());

    public RunTool Tool(string functionName) => Snapshot.Tools.Single(t => t.ToolId.MethodKey == functionName);
}

// two clients with a few functions and a group around them; each test breaks one thing
internal static class GroupsSamples
{
    public static StringType Text => new();

    public static IntegerType Integer => new();

    public static NumberType Number => new();

    public static BooleanType Boolean => new();

    public static ArrayType ListOf(TypeDescriptor items) => new(items);

    public static ToolParameter Required(string name, TypeDescriptor type) => new(name, $"{name} description", type, true, null);

    public static ToolParameter Optional(string name, TypeDescriptor type, string? defaultJson = null)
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

    public static MemberTool ToolOf(SampleFunction function)
        => new(function.Name, function.Description, function.Parameters, function.Returns);

    public static SampleClient Client(string name, params SampleFunction[] functions)
    {
        var member = Member.Create(new MemberId(Guid.NewGuid()), new UserId(Guid.NewGuid()), ClientKind.PluginHost, name);
        member.ReplaceInstallationTools(new InstallationId(Guid.NewGuid()), 1, functions.Select(ToolOf).ToList());
        return new SampleClient(member);
    }

    public static SampleClient Phone => Client("Bob's phone", SaveFile, ReadFile, GetBatteryLevel, Ping);
    public static SampleClient Laptop => Client("Alice laptop", Notify, SetVolume, ListFiles, SendFiles);

    // the first client is the owner
    public static Group GroupOf(params SampleClient[] clients)
    {
        var group = Group.Create(clients[0].Id, "Home");
        foreach (var client in clients.Skip(1))
            group.Join(client.Member, group.JoinCode.Value);

        return group;
    }

    public static BusinessRuleValidationException AssertBroken<TRule>(Action action)
    {
        var exception = Assert.Throws<BusinessRuleValidationException>(action);
        Assert.IsType<TRule>(exception.BrokenRule);
        return exception;
    }
}
