using Dara.Server.Modules.Orchestration.Domain.Participants;
using static Dara.Server.Modules.Orchestration.UnitTests.OrchestrationSamples;

namespace Dara.Server.Modules.Orchestration.UnitTests.Participants;

public class ParticipantTests
{
    private static readonly InstallationId Files = new(Guid.NewGuid());
    private static readonly InstallationId Battery = new(Guid.NewGuid());

    private static Participant NewParticipant() => Participant.Create(new ParticipantId(Guid.NewGuid()), "Phone");

    [Fact]
    public void ToolsComeWithTheirInstallationAndFullDescription()
    {
        var participant = NewParticipant();
        var saveFile = ToolOf(SaveFile, Files);

        var applied = participant.ReplaceInstallationTools(Files, 1, [saveFile, ToolOf(ReadFile, Files)]);

        Assert.True(applied);
        var tool = participant.Tools.Single(t => t.Name == "FileTools.SaveFile");
        Assert.Equal(saveFile.Id, tool.Id);
        Assert.Equal(Files, tool.InstallationId);
        Assert.Equal("Saves a file", tool.Description);
        Assert.Equal(SaveFile.Parameters, tool.Parameters);
        Assert.Equal(SaveFile.Returns, tool.Returns);

        var snapshot = participant.ToToolSnapshots().Single(t => t.ToolId == saveFile.Id);
        Assert.Equal(participant.Id, snapshot.ParticipantId);
        Assert.Equal(Files, snapshot.InstallationId);
        Assert.Equal(SaveFile.Parameters, snapshot.Parameters);
        Assert.Equal(2, participant.ToToolSnapshots().Count);
        Assert.Equal(new ParticipantSnapshot(participant.Id, "Phone"), participant.ToSnapshot());
    }

    [Fact]
    public void NewerVersionReplacesTheToolsOfItsInstallationOnly()
    {
        var participant = NewParticipant();
        var saveFile = ToolOf(SaveFile, Files);
        participant.ReplaceInstallationTools(Files, 6, [saveFile, ToolOf(ReadFile, Files)]);
        participant.ReplaceInstallationTools(Battery, 1, [ToolOf(GetBatteryLevel, Battery)]);
        var keptInstance = participant.Tools.Single(t => t.Id == saveFile.Id);

        // read file was disabled, ping was enabled
        var applied = participant.ReplaceInstallationTools(Files, 7, [ToolOf(SaveFile, Files, saveFile.Id), ToolOf(Ping, Files)]);

        Assert.True(applied);
        Assert.Equal(["Battery.GetLevel", "FileTools.SaveFile", "Network.Ping"], participant.Tools.Select(t => t.Name).Order());
        Assert.Same(keptInstance, participant.Tools.Single(t => t.Id == saveFile.Id));
        Assert.Equal(7, participant.AppliedVersions.Single(v => v.InstallationId == Files).Version);
        Assert.Equal(1, participant.AppliedVersions.Single(v => v.InstallationId == Battery).Version);
    }

    [Fact]
    public void ToolThatStaysKeepsItsInstanceAndTakesTheNewDescription()
    {
        var participant = NewParticipant();
        var saveFile = ToolOf(SaveFile, Files);
        participant.ReplaceInstallationTools(Files, 1, [saveFile]);
        var changed = SaveFile with { Description = "Saves a file on the phone", Parameters = [Required("path", Text)] };

        participant.ReplaceInstallationTools(Files, 2, [ToolOf(changed, Files, saveFile.Id)]);

        var tool = Assert.Single(participant.Tools);
        Assert.Same(saveFile, tool);
        Assert.Equal("Saves a file on the phone", tool.Description);
        Assert.Equal("path", Assert.Single(tool.Parameters).Name);
    }

    [Fact]
    public void OlderOrTheSameVersionIsIgnored()
    {
        var participant = NewParticipant();
        participant.ReplaceInstallationTools(Files, 3, [ToolOf(SaveFile, Files)]);

        var older = participant.ReplaceInstallationTools(Files, 2, [ToolOf(ReadFile, Files)]);
        var same = participant.ReplaceInstallationTools(Files, 3, []);

        Assert.False(older);
        Assert.False(same);
        Assert.Equal("FileTools.SaveFile", Assert.Single(participant.Tools).Name);
        Assert.Equal(3, Assert.Single(participant.AppliedVersions).Version);
    }

    [Fact]
    public void EmptyListRemovesTheInstallationToolsAndALateOlderStateDoesNotBringThemBack()
    {
        var participant = NewParticipant();
        participant.ReplaceInstallationTools(Files, 1, [ToolOf(SaveFile, Files)]);
        participant.ReplaceInstallationTools(Battery, 1, [ToolOf(GetBatteryLevel, Battery)]);

        var removed = participant.ReplaceInstallationTools(Files, 2, []);
        var late = participant.ReplaceInstallationTools(Files, 1, [ToolOf(SaveFile, Files)]);

        Assert.True(removed);
        Assert.False(late);
        Assert.Equal("Battery.GetLevel", Assert.Single(participant.Tools).Name);
        Assert.Equal(2, participant.AppliedVersions.Single(v => v.InstallationId == Files).Version);
    }

    [Fact]
    public void ToolOfAnotherInstallationIsAProgrammingError()
    {
        var participant = NewParticipant();

        Assert.Throws<ArgumentException>(() => participant.ReplaceInstallationTools(Files, 1, [ToolOf(GetBatteryLevel, Battery)]));
        Assert.Empty(participant.Tools);
        Assert.Empty(participant.AppliedVersions);
    }

    [Fact]
    public void ToolsCanComeBeforeTheClientAndTheNameComesLater()
    {
        var participant = Participant.CreateDefault(new ParticipantId(Guid.NewGuid()));
        participant.ReplaceInstallationTools(Files, 1, [ToolOf(SaveFile, Files)]);

        participant.UpdateName("Bob's phone");

        Assert.Equal("Bob's phone", participant.ToSnapshot().Name);
        Assert.Single(participant.Tools);
    }

    [Fact]
    public void RevokedClientIsMarked()
    {
        var participant = NewParticipant();

        participant.MarkRevoked();

        Assert.True(participant.IsRevoked);
    }
}
