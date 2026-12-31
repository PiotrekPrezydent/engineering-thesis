using Dara.Modules.Groups.Domain.AgentOwners;
using Dara.Modules.Groups.Domain.Members;
using Dara.Modules.Groups.Domain.Members.Events;
using Dara.Modules.Groups.Domain.Members.Rules;
using Dara.Modules.Groups.Domain.Members.Tools;
using static Dara.Modules.Groups.UnitTests.GroupsSamples;
using static Dara.Testing.BusinessRuleAssert;

namespace Dara.Modules.Groups.UnitTests.Members;

public class MemberTests
{
    private static readonly InstallationId Files = new(Guid.NewGuid());
    private static readonly InstallationId Battery = new(Guid.NewGuid());

    private static Member NewMember()
        => Member.Create(new MemberId(Guid.NewGuid()), new UserId(Guid.NewGuid()), ClientKind.PluginHost, "Phone");

    private static MemberInstallation Installation(Member member, InstallationId id) => member.Installations.Single(i => i.Id == id);

    private static IEnumerable<string> ToolNames(Member member) => member.Installations.SelectMany(i => i.Tools).Select(t => t.MethodKey);

    [Fact]
    public void ToolsComeWithTheirInstallationAndFullDescription()
    {
        var member = NewMember();
        var saveFile = SaveFile;

        var applied = member.ReplaceInstallationTools(Files, 1, [ToolOf(saveFile), ToolOf(ReadFile)]);

        Assert.True(applied);
        var installation = Assert.Single(member.Installations);
        Assert.Equal(Files, installation.Id);
        Assert.Equal(2, installation.Tools.Count);
        var tool = installation.Tools.Single(t => t.MethodKey == "FileTools.SaveFile");
        Assert.Equal("FileTools.SaveFile", tool.MethodKey);
        Assert.Equal("Saves a file", tool.Description);
        Assert.Equal(saveFile.Parameters, tool.Parameters);
        Assert.Equal(saveFile.Returns, tool.Returns);
    }

    [Fact]
    public void NewerStateReplacesTheToolsOfItsInstallationOnly()
    {
        var member = NewMember();
        member.ReplaceInstallationTools(Files, 6, [ToolOf(SaveFile), ToolOf(ReadFile)]);
        member.ReplaceInstallationTools(Battery, 1, [ToolOf(GetBatteryLevel)]);

        // read file was disabled, ping was enabled, save file has a new description
        var applied = member.ReplaceInstallationTools(Files, 7, [ToolOf(SaveFile with { Description = "Saves on the phone" }), ToolOf(Ping)]);

        Assert.True(applied);
        Assert.Equal(["Battery.GetLevel", "FileTools.SaveFile", "Network.Ping"], ToolNames(member).Order());
        Assert.Equal("Saves on the phone", Installation(member, Files).Tools[0].Description);
        Assert.Equal(7, Installation(member, Files).Sequence);
        Assert.Equal(1, Installation(member, Battery).Sequence);
    }

    [Fact]
    public void OlderOrTheSameStateIsIgnored()
    {
        var member = NewMember();
        member.ReplaceInstallationTools(Files, 3, [ToolOf(SaveFile)]);

        var older = member.ReplaceInstallationTools(Files, 2, [ToolOf(ReadFile)]);
        var same = member.ReplaceInstallationTools(Files, 3, []);

        Assert.False(older);
        Assert.False(same);
        Assert.Equal("FileTools.SaveFile", Assert.Single(ToolNames(member)));
        Assert.Equal(3, Assert.Single(member.Installations).Sequence);
    }

    [Fact]
    public void EmptyListRemovesTheInstallationToolsAndALateOlderStateDoesNotBringThemBack()
    {
        var member = NewMember();
        member.ReplaceInstallationTools(Files, 1, [ToolOf(SaveFile)]);
        member.ReplaceInstallationTools(Battery, 1, [ToolOf(GetBatteryLevel)]);

        var removed = member.ReplaceInstallationTools(Files, 2, []);
        var late = member.ReplaceInstallationTools(Files, 1, [ToolOf(SaveFile)]);

        Assert.True(removed);
        Assert.False(late);
        Assert.Equal("Battery.GetLevel", Assert.Single(ToolNames(member)));
        Assert.Equal(2, Installation(member, Files).Sequence);
    }

    [Fact]
    public void ToolsCanComeBeforeTheClientAndTheClientComesLater()
    {
        var member = Member.CreatePending(new MemberId(Guid.NewGuid()));
        member.ReplaceInstallationTools(Files, 1, [ToolOf(SaveFile)]);

        Assert.False(member.IsRegistered);

        var userId = new UserId(Guid.NewGuid());
        member.Register(userId, ClientKind.PluginHost, "Bob's phone");

        Assert.True(member.IsRegistered);
        Assert.Equal((userId, "Bob's phone"), (member.UserId, member.Name));
        Assert.Single(ToolNames(member));
    }

    [Fact]
    public void RepeatedRegistrationChangesNothing()
    {
        var member = NewMember();
        var userId = member.UserId;

        member.Register(new UserId(Guid.NewGuid()), ClientKind.Basic, "Another name");

        Assert.Equal((userId, ClientKind.PluginHost, "Phone"), (member.UserId, member.Kind, member.Name));
    }

    [Fact]
    public void OnlyAPluginHostHasTools()
    {
        var member = Member.Create(new MemberId(Guid.NewGuid()), new UserId(Guid.NewGuid()), ClientKind.Basic, "Browser");

        AssertBroken<ToolsRequirePluginHostRule>(() => member.ReplaceInstallationTools(Files, 1, [ToolOf(SaveFile)]));

        Assert.Empty(ToolNames(member));
    }

    [Fact]
    public void RevokedClientLosesItsToolsAndGetsNoNewOnes()
    {
        var member = NewMember();
        member.ReplaceInstallationTools(Files, 1, [ToolOf(SaveFile)]);

        var successor = new MemberId(Guid.NewGuid());
        member.MarkRevoked(successor);
        member.MarkRevoked(successor);

        // the event hands its groups over, so a repeat says nothing new
        Assert.Equal(successor, Assert.IsType<MemberRevokedDomainEvent>(Assert.Single(member.DomainEvents)).SuccessorId);
        Assert.True(member.IsRevoked);
        Assert.Empty(ToolNames(member));
        Assert.False(member.ReplaceInstallationTools(Files, 2, [ToolOf(SaveFile)]));
        Assert.Empty(ToolNames(member));
    }
}
