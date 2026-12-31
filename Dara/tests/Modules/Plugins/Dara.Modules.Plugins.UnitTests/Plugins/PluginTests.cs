using Dara.Modules.Plugins.Domain.FileStorageServers;
using Dara.Modules.Plugins.Domain.Plugins;
using Dara.Modules.Plugins.Domain.Plugins.Events;
using Dara.Modules.Plugins.Domain.Plugins.Rules;
using Dara.Modules.Plugins.Domain.Plugins.Signatures;
using static Dara.Modules.Plugins.UnitTests.PluginSamples;
using static Dara.Testing.BusinessRuleAssert;
using static Dara.Testing.TestTime;

namespace Dara.Modules.Plugins.UnitTests.Plugins;

public class PluginTests
{
    [Fact]
    public void NewPluginHasItsFirstReleaseAsCurrent()
    {
        var plugin = Sample(Contents('A'));

        var release = Assert.Single(plugin.Releases);
        Assert.Equal(release.Id, plugin.CurrentReleaseId);
        Assert.Equal(Hash('a'), release.Hash);
        Assert.Equal($"users/{plugin.OwnerId.Value}/{plugin.Id.Value}/{release.Id.Value}.dll", release.FileKey);
        Assert.Equal(["Files.Save"], release.Methods.Select(m => m.Key));
        Assert.False(plugin.IsRemoved);
        var created = Assert.IsType<PluginCreatedDomainEvent>(Assert.Single(plugin.DomainEvents));
        Assert.Equal((plugin.Id, plugin.ServerId, plugin.OwnerId), (created.PluginId, created.ServerId, created.OwnerId));
    }

    [Fact]
    public void MethodKeyIsClassAndMethod()
    {
        var signature = new MethodSignature("Dara.Samples.Lights.Room", "TurnOn", [], null);

        Assert.Equal("Room.TurnOn", signature.Key);
    }

    [Fact]
    public void FirstReleaseGetsTheDocumentationOfTheUpload()
    {
        var plugin = Sample(Contents(methods: [SaveFile, Method("Files", "Delete")]),
            [Describe("Files.Save", "Saves a file", DescribeParameter("path", "Where to save"))]);

        var documentation = Assert.Single(plugin.Documentations);
        Assert.Equal(documentation.Id, plugin.CurrentDocumentationId);
        Assert.Equal(plugin.CurrentReleaseId, documentation.ReleaseId);
        Assert.Equal("Saves a file", documentation.FindMethod("Files.Save")!.Description);
        Assert.Equal("Where to save", documentation.FindMethod("Files.Save")!.FindParameter("path")!.Description);
        Assert.Null(documentation.FindMethod("Files.Delete"));
        Assert.Empty(Assert.Single(Sample().Documentations).Methods);
    }

    [Fact]
    public void NewReleaseCopiesDocumentationThatFitsAndBecomesCurrent()
    {
        var plugin = Sample(Contents('a', [SaveFile, Method("Files", "Delete")]));
        plugin.ChangeDocumentation([
            Describe("Files.Save", "Saves text to a file", DescribeParameter("path", "Where to save"), DescribeParameter("overwrite", "Replace")),
            Describe("Files.Delete", "Deletes a file")], Now);
        var first = plugin.CurrentReleaseId;

        plugin.Upload(Contents('b', [Method("Files", "Save", Parameter("path")), Method("Files", "Copy")]));

        Assert.Equal(2, plugin.Releases.Count);
        Assert.NotEqual(first, plugin.CurrentReleaseId);
        var save = Assert.Single(plugin.GetDocumentationFor(plugin.CurrentReleaseId).Methods);
        Assert.Equal("Saves text to a file", save.Description);
        Assert.Equal("path", Assert.Single(save.Parameters).ParameterName);
        var published = Assert.IsType<PluginReleasePublishedDomainEvent>(plugin.DomainEvents.Last());
        Assert.Equal(plugin.CurrentReleaseId, published.ReleaseId);
    }

    [Fact]
    public void ReleaseMustDifferFromEarlierIgnoringCase()
    {
        var plugin = Sample(Contents('a'));

        AssertBroken<ReleaseMustDifferFromEarlierRule>(() => plugin.Upload(Contents('A')));
    }

    [Fact]
    public void HashMustBeSha256()
    {
        AssertBroken<PluginHashMustBeSha256Rule>(() => Sample(Contents() with { Hash = "abc" }));
        AssertBroken<PluginHashMustBeSha256Rule>(() => Sample(Contents() with { Hash = new string('g', 64) }));
    }

    [Fact]
    public void OverloadsAndNamesDifferingInCaseAreRejected()
    {
        var overload = Method("Files", "Save", Parameter("path"));
        var lowercase = Method("files", "save");

        AssertBroken<MethodKeysMustBeUniqueRule>(() => Sample(Contents(methods: [SaveFile, overload])));
        AssertBroken<MethodKeysMustBeUniqueRule>(() => Sample(Contents(methods: [SaveFile, lowercase])));
    }

    // the devices look for the file of a release on the server of the plugin
    [Fact]
    public void ReleaseGoesOnlyToTheServerOfThePlugin()
    {
        var plugin = Sample();

        AssertBroken<ReleaseMustBeStoredOnPluginServerRule>(() => plugin.UploadRelease(Server("Another storage"), Contents('b'), Now));

        Assert.Single(plugin.Releases);
    }

    [Fact]
    public void ChangedDocumentationReplacesTheWholeOneAndRaisesEvent()
    {
        var plugin = Sample(documentation: [Describe("Files.Save", "Saves a file", DescribeParameter("path", "Where to save"))]);
        var first = plugin.CurrentDocumentationId;
        plugin.ClearDomainEvents();

        plugin.ChangeDocumentation([Describe("Files.Save", "Saves text", DescribeParameter("content", "Text of the file"))], Now);

        Assert.NotEqual(first, plugin.CurrentDocumentationId);
        var save = plugin.GetDocumentationFor(plugin.CurrentReleaseId).FindMethod("Files.Save")!;
        Assert.Equal("Saves text", save.Description);
        Assert.Equal("Text of the file", save.FindParameter("content")!.Description);
        Assert.Null(save.FindParameter("path"));
        Assert.IsType<PluginDocumentationChangedDomainEvent>(Assert.Single(plugin.DomainEvents));
    }

    // an update without a difference must not wait for the consent of the other accounts
    [Fact]
    public void SameDocumentationInAnotherOrderIsNoChange()
    {
        var plugin = Sample(Contents('a', [SaveFile, Method("Files", "Delete")]),
        [
            Describe("Files.Save", "Saves a file", DescribeParameter("path", "Where to save"), DescribeParameter("content", "Text of the file")),
            Describe("Files.Delete", "Deletes a file")
        ]);
        var first = plugin.CurrentDocumentationId;
        plugin.ClearDomainEvents();

        plugin.ChangeDocumentation(
        [
            Describe("Files.Delete", "Deletes a file"),
            Describe("Files.Save", "Saves a file", DescribeParameter("content", "Text of the file"), DescribeParameter("path", "Where to save"))
        ], Now.AddMinutes(1));

        Assert.Equal(first, plugin.CurrentDocumentationId);
        Assert.Empty(plugin.DomainEvents);
    }

    [Theory]
    [InlineData("Saves text", "Where to save", true)]
    [InlineData("Saves a file", "The folder", true)]
    [InlineData("Saves a file", "Where to save", false)]
    public void EveryDifferenceInTheDocumentationIsAChange(string description, string parameterDescription, bool isConfigurable)
    {
        var plugin = Sample(documentation: [Describe("Files.Save", "Saves a file", DescribeParameter("path", "Where to save", isConfigurable: true))]);
        var first = plugin.CurrentDocumentationId;

        plugin.ChangeDocumentation(
            [Describe("Files.Save", description, DescribeParameter("path", parameterDescription, isConfigurable))], Now);

        Assert.NotEqual(first, plugin.CurrentDocumentationId);
    }

    [Fact]
    public void DescribedMethodAndParameterMustExistAndAreDescribedOnce()
    {
        var plugin = Sample();

        AssertBroken<MethodMustExistRule>(() => plugin.ChangeDocumentation([Describe("Files.Load", "x")], Now));
        AssertBroken<ParameterMustExistRule>(() => plugin.ChangeDocumentation([Describe("Files.Save", "x", DescribeParameter("size"))], Now));
        AssertBroken<DescribedKeysMustBeUniqueRule>(() => plugin.ChangeDocumentation([Describe("Files.Save", "x"), Describe("Files.Save", "y")], Now));
        AssertBroken<DescribedKeysMustBeUniqueRule>(() => plugin.ChangeDocumentation(
            [Describe("Files.Save", "x", DescribeParameter("path"), DescribeParameter("path", isHidden: true))], Now));
    }

    // accounts add plugins to it at the same time, a change of its row would let only one of them through
    [Fact]
    public void NewPluginChangesNothingOnTheDefaultServer()
    {
        var server = FileStorageServer.CreateDefault(new FileStorageServerId(Guid.NewGuid()), User(), "Dara storage", "dara-storage", "http://localhost:5290/dara-plugins", null);

        server.AddSample(ownerId: User());

        Assert.Null(server.LastPluginAddedAt);
    }

    // the page of a plugin shows when each release came
    [Fact]
    public void ReleasesDocumentationAndServerKeepTheTimesOfTheirChanges()
    {
        var server = Server();
        var plugin = Plugin.Create(server, server.OwnerId, [], "Files", null, Contents('a'), Now);
        var first = plugin.CurrentReleaseId;

        plugin.ChangeDocumentation([Describe("Files.Save", "Saves a file")], Now.AddMinutes(1));
        plugin.UploadRelease(server, Contents('b'), Now.AddMinutes(2));

        Assert.Equal([Now, Now.AddMinutes(2)], plugin.Releases.Select(r => r.UploadedAt));
        Assert.Equal([(first, Now), (first, Now.AddMinutes(1)), (plugin.CurrentReleaseId, Now.AddMinutes(2))],
            plugin.Documentations.Select(d => (d.ReleaseId, d.CreatedAt)));
        Assert.Equal(Now, server.LastPluginAddedAt);
    }

    [Fact]
    public void OlderReleaseKeepsItsLastDocumentation()
    {
        var plugin = Sample(Contents('a', [Method("Files", "Delete")]), [Describe("Files.Delete", "Deletes a file")]);
        plugin.ChangeDocumentation([Describe("Files.Delete", "Deletes a file for good")], Now.AddMinutes(1));
        var first = plugin.CurrentReleaseId;

        plugin.Upload(Contents('b', [SaveFile]));

        Assert.Equal("Deletes a file for good", Assert.Single(plugin.GetDocumentationFor(first).Methods).Description);
    }

    [Fact]
    public void OnlyMethodsOfTheCurrentReleaseAreDescribed()
    {
        var plugin = Sample(Contents('a', [SaveFile, Method("Files", "Delete")]));
        plugin.Upload(Contents('b', [SaveFile]));

        plugin.ChangeDocumentation([Describe("Files.Save", "Saves a file")], Now);

        AssertBroken<MethodMustExistRule>(() => plugin.ChangeDocumentation([Describe("Files.Delete", "x")], Now));
        Assert.Equal("Files.Save", Assert.Single(plugin.GetDocumentationFor(plugin.CurrentReleaseId).Methods).MethodKey);
    }

    [Fact]
    public void DocumentationOfTheUploadReplacesTheCopy()
    {
        var plugin = Sample(documentation: [Describe("Files.Save", "Mine", DescribeParameter("path", "Mine"))]);

        plugin.Upload(Contents('b'), [Describe("Files.Save", "Saves a file", DescribeParameter("content", "Body"))]);

        var save = plugin.GetDocumentationFor(plugin.CurrentReleaseId).FindMethod("Files.Save")!;
        Assert.Equal("Saves a file", save.Description);
        Assert.Null(save.FindParameter("path"));
        Assert.Equal("Body", save.FindParameter("content")!.Description);
    }

    [Fact]
    public void AddedPluginBelongsToTheServerAndItsOwner()
    {
        var server = Server();
        var owner = User();

        var plugin = server.AddSample(" Files ", ownerId: owner);

        Assert.Equal(server.Id, plugin.ServerId);
        Assert.Equal(owner, plugin.OwnerId);
        Assert.Equal("Files", plugin.Name);
    }

    // 1 to 100 characters
    [Theory]
    [InlineData(0)]
    [InlineData(101)]
    public void EmptyAndTooLongNamesAreRefused(int length)
    {
        AssertBroken<PluginNameMustBeValidRule>(() => Server().AddSample(new string('a', length)));
    }

    [Fact]
    public void NameOfSpacesIsEmpty()
    {
        AssertBroken<PluginNameMustBeValidRule>(() => Server().AddSample(" "));
    }

    [Fact]
    public void LongestNameIsKeptWithoutTheSpacesAroundIt()
    {
        var name = new string('a', 100);

        Assert.Equal(name, Server().AddSample($" {name} ").Name);
    }

    [Fact]
    public void PluginNameMustBeUniqueForItsOwnerOnTheServerIgnoringCase()
    {
        var server = Server();
        var files = server.AddSample("Files");

        AssertBroken<PluginNameMustBeUniqueOnServerRule>(() => server.AddSample("files", ownerPlugins: [files]));
    }

    [Fact]
    public void RemovedPluginFreesItsName()
    {
        var server = Server();
        var files = server.AddSample("Files");
        files.Remove();

        var again = server.AddSample("Files", ownerPlugins: [files]);

        Assert.NotEqual(files.Id, again.Id);
    }

    [Fact]
    public void PluginsOfOtherServersAndOwnersDoNotTakeTheName()
    {
        var server = Server();
        var onOtherServer = Server("Work").AddSample("Files", ownerId: server.OwnerId);
        var ofOtherOwner = server.AddSample("Files", ownerId: User());

        var plugin = server.AddSample("Files", ownerPlugins: [onOtherServer, ofOtherOwner]);

        Assert.Equal("Files", plugin.Name);
    }

    [Fact]
    public void DetailsChangeWithUniqueName()
    {
        var server = Server();
        var files = server.AddSample("Files");
        var lights = server.AddSample("Lights", Contents('b'), [files]);

        files.ChangeDetails([files, lights], "Files", "Documents on disk");

        Assert.Equal("Documents on disk", files.Description);
        AssertBroken<PluginNameMustBeUniqueOnServerRule>(() => files.ChangeDetails([files, lights], "lights", null));
    }

    [Fact]
    public void RemovedPluginRaisesEventAndRejectsChanges()
    {
        var plugin = Sample();
        plugin.ClearDomainEvents();

        plugin.Remove();

        Assert.True(plugin.IsRemoved);
        var removed = Assert.IsType<PluginRemovedDomainEvent>(Assert.Single(plugin.DomainEvents));
        Assert.Equal((plugin.Id, plugin.ServerId), (removed.PluginId, removed.ServerId));
        AssertBroken<PluginMustNotBeRemovedRule>(() => plugin.Remove());
        AssertBroken<PluginMustNotBeRemovedRule>(() => plugin.Upload(Contents('b')));
        AssertBroken<PluginMustNotBeRemovedRule>(() => plugin.ChangeDocumentation([], Now));
        AssertBroken<PluginMustNotBeRemovedRule>(() => plugin.ChangeDetails([], "x", null));
    }
}
