using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Domain.AgentRuns.ToolCalls;
using Dara.Modules.Groups.Domain.Members.Tools;
using static Dara.Modules.Groups.UnitTests.GroupsSamples;

namespace Dara.Modules.Groups.UnitTests.AgentRuns;

public class ToolCallRulesTests
{
    private static readonly SampleClient PhoneClient = Phone;
    private static readonly SampleClient LaptopClient = Laptop;

    private static readonly IReadOnlyList<RunTool> Tools =
    [
        .. PhoneClient.Snapshot.Tools,
        .. LaptopClient.Snapshot.Tools
    ];

    private static ToolId IdOf(string functionName) => Tools.Single(t => t.ToolId.MethodKey == functionName).ToolId;

    // arguments as the model writes them, name and json value
    private static ToolCall Call(string functionName, params (string Name, string Json)[] arguments)
        => new(IdOf(functionName), arguments.Select(a => new ToolCallArgument(a.Name, ArgumentSourceParser.Parse(a.Json))).ToList());

    private static IReadOnlyList<string> Check(ToolCall call, params ToolCall[] earlier) => ToolCallRules.Check(Tools, call, earlier);

    [Fact]
    public void ValidCallHasNoProblems()
    {
        Assert.Empty(Check(Call("FileTools.SaveFile", ("path", "\"/a.txt\""), ("content", "\"x\""), ("overwrite", "true"))));
    }

    [Fact]
    public void OptionalArgumentsMayBeLeftOut()
    {
        Assert.Empty(Check(Call("FileTools.SaveFile", ("path", "\"/a.txt\""), ("content", "\"x\""))));
        Assert.Empty(Check(Call("Network.Ping")));
    }

    // a filled text has the same limit, so a literal is no way around it
    [Fact]
    public void WrittenArgumentIsNoLongerThanAFilledOne()
    {
        var tooLong = Call("FileTools.SaveFile", ("path", "\"/a.txt\""), ("content", $"\"{new string('x', ResultTemplate.MaxFilledLength)}\""));

        Assert.Equal([$"content must have at most {ResultTemplate.MaxFilledLength} characters"], Check(tooLong));
    }

    // that call has its own error
    [Fact]
    public void NothingIsSaidAboutTheResultOfAToolOutsideTheRun()
    {
        var unknown = new ToolCall(new ToolId(new InstallationId(Guid.NewGuid()), "Shell.Run"), []);

        Assert.Empty(Check(Call("FileTools.SaveFile", ("path", "\"/a.txt\""), ("content", "\"{{result:1}}\"")), unknown));
        Assert.Empty(Check(Call("FileTools.SaveFile", ("path", "\"/a.txt\""), ("content", "\"read: {{result:1}}\"")), unknown));
    }

    [Fact]
    public void ToolOutsideTheRunIsTheOnlyProblem()
    {
        var unknown = new ToolId(new InstallationId(Guid.NewGuid()), "Network.Ping");

        var problems = ToolCallRules.Check(Tools, new ToolCall(unknown, [new ToolCallArgument("x", new LiteralSource("1"))]), []);

        Assert.Equal([$"tool Network.Ping of installation {unknown.InstallationId.Value} is not part of this run"], problems);
    }

    [Theory]
    [InlineData("colour", "\"red\"", "colour is not a parameter of FileTools.SaveFile, it takes path, content, overwrite")]
    [InlineData("path", "\"a.txt\"", "path must match pattern /.*")]
    [InlineData("content", "5", "content must be a string")]
    [InlineData("content", "null", "content cannot be null")]
    [InlineData("overwrite", "\"yes\"", "overwrite must be true or false")]
    [InlineData("content", "not json", "content is not valid json")]
    public void WrongArgumentSaysWhatToFix(string name, string json, string problem)
    {
        var arguments = new Dictionary<string, string> { ["path"] = "\"/a.txt\"", ["content"] = "\"x\"", [name] = json };

        var problems = Check(Call("FileTools.SaveFile", arguments.Select(a => (a.Key, a.Value)).ToArray()));

        Assert.Equal([problem], problems);
    }

    [Theory]
    [InlineData("0", "level must be at least 1")]
    [InlineData("4", "level must be at most 3")]
    [InlineData("1.5", "level must be an integer")]
    public void NumbersKeepTheirLimits(string level, string problem)
    {
        Assert.Equal([problem], Check(Call("Notifications.Notify", ("message", "\"hi\""), ("level", level))));
    }

    [Fact]
    public void ProblemsInsideAValueStartWithTheArgumentName()
    {
        var problems = Check(Call("FileTools.SendFiles", ("paths", "[\"/a\", 5, true]")));

        Assert.Equal(["paths[1]: must be a string", "paths[2]: must be a string"], problems);
    }

    [Fact]
    public void AllProblemsComeAtOnce()
    {
        var problems = Check(Call("FileTools.SaveFile",
            ("path", "\"a.txt\""), ("path", "\"/b.txt\""), ("colour", "\"red\""), ("overwrite", "1")));

        Assert.Equal(
        [
            "path is given more than once",
            "path must match pattern /.*",
            "colour is not a parameter of FileTools.SaveFile, it takes path, content, overwrite",
            "overwrite must be true or false",
            "content is required"
        ], problems);
    }

    [Fact]
    public void FirstCallCannotUseResults()
    {
        var problems = Check(Call("FileTools.SaveFile", ("path", "\"/a.txt\""), ("content", "\"{{result:1}}\"")));

        Assert.Equal(["content uses result 1, but there are no earlier results"], problems);
    }

    [Theory]
    [InlineData("{{result:0}}", 0)]
    [InlineData("{{result:2}}", 2)]
    [InlineData("{{result:99999999999}}", int.MaxValue)]
    [InlineData("read: {{result:2}}", 2)]
    public void ResultMustComeFromAnEarlierCall(string value, int number)
    {
        var readFile = Call("FileTools.ReadFile", ("path", "\"/a.txt\""));

        var problems = Check(Call("Notifications.Notify", ("message", $"\"{value}\"")), readFile);

        Assert.Equal([$"message uses result {number}, but only results 1-1 exist"], problems);
    }

    [Fact]
    public void FittingResultsArePassedOn()
    {
        var readFile = Call("FileTools.ReadFile", ("path", "\"/a.txt\""));
        var listFiles = Call("FileTools.ListFiles", ("folder", "\"/notes\""));

        Assert.Empty(Check(Call("FileTools.SaveFile", ("path", "\"/b.txt\""), ("content", "\"{{result:1}}\"")), readFile));
        Assert.Empty(Check(Call("FileTools.SendFiles", ("paths", "\"{{result:2}}\"")), readFile, listFiles));
    }

    [Fact]
    public void ResultMustFitTheParameter()
    {
        var battery = Call("Battery.GetLevel");

        var problems = Check(Call("FileTools.SaveFile", ("path", "\"/a.txt\""), ("content", "\"{{result:1}}\"")), battery);

        Assert.Equal(["content cannot take the result of call 1: it returns an integer from 0 to 100, the parameter needs a string"], problems);
    }

    [Fact]
    public void BoundedResultMustFitTheBoundsOfTheParameter()
    {
        var battery = Call("Battery.GetLevel");

        var problems = Check(Call("Notifications.Notify", ("message", "\"hi\""), ("level", "\"{{result:1}}\"")), battery);

        Assert.Equal(["level cannot take the result of call 1: it returns an integer from 0 to 100, the parameter needs an integer from 1 to 3"], problems);
    }

    [Fact]
    public void UnboundedTextDoesNotFitABoundedText()
    {
        var readFile = Call("FileTools.ReadFile", ("path", "\"/a.txt\""));

        var problems = Check(Call("Notifications.Notify", ("message", "\"{{result:1}}\"")), readFile);

        Assert.Equal(["message cannot take the result of call 1: it returns a string, the parameter needs a string of at most 200 characters"],
            problems);
    }

    [Fact]
    public void CallWithoutAResultCannotBePassedOn()
    {
        var ping = Call("Network.Ping");

        var problems = Check(Call("FileTools.SaveFile", ("path", "\"/a.txt\""), ("content", "\"{{result:1}}\"")), ping);

        Assert.Equal(["content cannot take the result of call 1, it returns nothing"], problems);
    }

    [Fact]
    public void ResultsInsideATextArgumentAreKept()
    {
        var battery = Call("Battery.GetLevel");
        var readFile = Call("FileTools.ReadFile", ("path", "\"/a.txt\""));

        Assert.Empty(Check(Call("Notifications.Notify", ("message", "\"battery {{result:1}}%: {{result:2}}\"")), battery, readFile));
    }

    [Fact]
    public void TextWithResultsFitsTextArgumentsOnly()
    {
        var battery = Call("Battery.GetLevel");

        var problems = Check(Call("Audio.SetVolume", ("level", "\"{{result:1}} percent\"")), battery);

        Assert.Equal(["level is not text, it cannot hold a text with results; give the whole value as {{result:N}}"], problems);
    }

    [Fact]
    public void CallWithoutAResultCannotGoIntoText()
    {
        var ping = Call("Network.Ping");

        var problems = Check(Call("Notifications.Notify", ("message", "\"ping: {{result:1}}\"")), ping);

        Assert.Equal(["message uses result 1, but call 1 returns nothing"], problems);
    }

    [Theory]
    [InlineData("[\"{{result:1}}\"]")]
    [InlineData("[\"/a\", \"copy of {{result:1}}\"]")]
    public void ResultInsideAnArrayIsNotSupported(string paths)
    {
        var readFile = Call("FileTools.ReadFile", ("path", "\"/a.txt\""));

        var problems = Check(Call("FileTools.SendFiles", ("paths", paths)), readFile);

        Assert.Equal(["paths: {{result:N}} can be a whole argument or a part of a text argument, not a part of an object or an array"],
            problems);
    }
}
