using System.Text.RegularExpressions;
using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Domain.Members;
using Dara.Modules.Groups.Domain.Members.Tools;
using Dara.Modules.Groups.Infrastructure.AgentRuns.Planning;
using Dara.Modules.Groups.Infrastructure.AgentRuns.Planning.Providers;
using static Dara.Modules.Groups.IntegrationTests.Generation.GenerationSamples;

namespace Dara.Modules.Groups.IntegrationTests.Generation;

public class ToolAliasBuilderTests
{
    private static readonly Regex ProviderLimits = new("^[A-Za-z][A-Za-z0-9_]{0,63}$");

    private static SampleTool On(MemberId participant, string participantName, string functionName)
        => Tool(participant, participantName, functionName, []);

    private static IReadOnlyList<string> AliasesOf(IReadOnlyList<SampleTool> tools)
    {
        var aliases = ToolAliasBuilder.Build(GroupOf(tools));
        return tools.Select(t => aliases[t.ToolId]).ToList();
    }

    [Theory]
    [InlineData("Bob's phone", "BobsPhone")]
    [InlineData("Łukasz Żółć", "LukaszZolc")]
    [InlineData("bob-laptop.home", "BobLaptopHome")]
    [InlineData("Zoë_tv", "ZoeTv")]
    [InlineData("Søren", "Sren")]
    [InlineData("123 tv", "P123Tv")]
    [InlineData("   ", "P")]
    [InlineData("!!!", "P")]
    public void ParticipantNameIsCleanedForTheProviders(string participantName, string participantPart)
    {
        var alias = Assert.Single(AliasesOf([On(new MemberId(Guid.NewGuid()), participantName, "Network.Ping")]));

        Assert.Equal($"{participantPart}_Network_Ping", alias);
        Assert.Matches(ProviderLimits, alias);
    }

    [Fact]
    public void DotOfClassAndMethodBecomesAnUnderscoreAndValidNamesDoNotChange()
    {
        var bob = new MemberId(Guid.NewGuid());

        var aliases = AliasesOf([On(bob, "Bob's phone", "FileTools.SaveFile"), On(bob, "Bob's phone", "_get_battery_level2")]);

        Assert.Equal(["BobsPhone_FileTools_SaveFile", "BobsPhone__get_battery_level2"], aliases);
    }

    [Fact]
    public void ParticipantNamesSameIgnoringCaseGetANumberAfterTheParticipant()
    {
        var first = new MemberId(Guid.NewGuid());
        var second = new MemberId(Guid.NewGuid());
        var third = new MemberId(Guid.NewGuid());

        var aliases = AliasesOf([
            On(first, "Bob", "Files.Save"),
            On(second, "bob", "Files.Save"),
            On(second, "bob", "Net.Ping"),
            On(third, "BOB", "Net.Ping")
        ]);

        // every word of a participant name starts with a capital letter, the rest keeps its case
        Assert.Equal(["Bob_Files_Save", "Bob2_Files_Save", "Bob2_Net_Ping", "BOB3_Net_Ping"], aliases);
    }

    [Fact]
    public void SameFunctionFromTwoPluginsOfOneParticipantGetsANumberAfterTheFunction()
    {
        var bob = new MemberId(Guid.NewGuid());

        var aliases = AliasesOf([On(bob, "Bob", "FileTools.SaveFile"), On(bob, "Bob", "FileTools.SaveFile")]);

        Assert.Equal(["Bob_FileTools_SaveFile", "Bob_FileTools_SaveFile2"], aliases.Order());
    }

    [Fact]
    public void TooLongAliasCutsTheParticipantPartFirst()
    {
        var longName = new string('a', 70);
        var longFunction = "F" + new string('x', 63);
        var first = new MemberId(Guid.NewGuid());
        var second = new MemberId(Guid.NewGuid());

        var aliases = AliasesOf([On(first, longName, longFunction), On(first, longName, "Save"), On(second, longName, "Save")]);

        Assert.All(aliases, alias => Assert.Matches(ProviderLimits, alias));
        // the long function keeps 62 characters, one letter of the participant stays
        Assert.Equal("A_" + longFunction[..62], aliases[0]);
        Assert.Equal("A" + new string('a', 58) + "_Save", aliases[1]);
        Assert.Equal("A" + new string('a', 57) + "2_Save", aliases[2]);
    }

    [Fact]
    public void CutNamesThatRepeatGetACounterAtTheEnd()
    {
        var prefix = "F" + new string('x', 62);
        var bob = new MemberId(Guid.NewGuid());

        var aliases = AliasesOf([On(bob, "Bob", prefix + "a"), On(bob, "Bob", prefix + "b")]);

        Assert.Equal(2, aliases.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.All(aliases, alias => Assert.Matches(ProviderLimits, alias));
    }

    [Fact]
    public void EveryToolOfTheRunGetsItsOwnAlias()
    {
        var aliases = ToolAliasBuilder.Build(SampleGroup);

        Assert.Equal("BobsPhone_FileTools_SaveFile", aliases[SaveFile.ToolId]);
        Assert.Equal("BobsPhone_Battery_GetLevel", aliases[GetLevel.ToolId]);
        Assert.Equal("AliceLaptop_Notifications_Notify", aliases[Notify.ToolId]);
    }
}
