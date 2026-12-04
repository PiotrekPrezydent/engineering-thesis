using Dara.Modules.Plugins.Domain.PluginCollections.Rules;
using Dara.Modules.Plugins.Domain.Plugins;
using Dara.Modules.Plugins.Domain.Plugins.Events;
using Dara.Modules.Plugins.Domain.Plugins.Rules;
using Dara.Modules.Plugins.Domain.Types;
using static Dara.Modules.Plugins.UnitTests.PluginSamples;

namespace Dara.Modules.Plugins.UnitTests.Plugins;

public class PluginTests
{
    private static readonly FunctionHint SaveHint = new("Files.Save", "Saves a file", [new("path", "Where to save")]);

    [Fact]
    public void NewPluginHasItsFirstReleaseAsCurrent()
    {
        var plugin = Sample(Contents('A'));

        var release = Assert.Single(plugin.Releases);
        Assert.Equal(release.Id, plugin.CurrentReleaseId);
        Assert.Equal(Hash('a'), release.Hash);
        Assert.Equal("1.0.0", release.Version);
        Assert.Equal(["Files.Save"], release.Functions.Select(f => f.Name));
        Assert.False(plugin.IsRemoved);
        Assert.False(plugin.AllowsAutoUpdate);
        var created = Assert.IsType<PluginCreatedDomainEvent>(Assert.Single(plugin.DomainEvents));
        Assert.Equal((plugin.Id, plugin.CollectionId), (created.PluginId, created.CollectionId));
    }

    [Fact]
    public void FunctionNameIsClassAndMethod()
    {
        var signature = new FunctionSignature("Dara.Samples.Lights.Room", "TurnOn", [], null);

        Assert.Equal("Room.TurnOn", signature.Name);
    }

    [Fact]
    public void EveryFunctionGetsDocumentationPrefilledByHints()
    {
        var plugin = Sample(Contents(functions: [SaveFile, Function("Files", "Delete")], hints: [SaveHint]));

        var save = plugin.FindDocumentation("Files.Save")!;
        Assert.Equal("Saves a file", save.Description);
        Assert.Equal("Where to save", save.FindParameter("path")!.Description);
        Assert.Equal("", plugin.FindDocumentation("Files.Delete")!.Description);
    }

    [Fact]
    public void NewReleaseKeepsDocumentationByNameAndBecomesCurrent()
    {
        var plugin = Sample();
        plugin.DescribeFunction("Files.Save", "Saves text to a file");
        var first = plugin.CurrentReleaseId;

        plugin.Upload(Contents('b', [SaveFile, Function("Files", "Delete")], [SaveHint with { Description = "Other" }], "1.1.0"));

        Assert.Equal(2, plugin.Releases.Count);
        Assert.NotEqual(first, plugin.CurrentReleaseId);
        Assert.Equal("1.1.0", plugin.CurrentRelease.Version);
        Assert.Equal("Saves text to a file", plugin.FindDocumentation("Files.Save")!.Description);
        Assert.Equal("", plugin.FindDocumentation("Files.Delete")!.Description);
        var published = Assert.IsType<PluginReleasePublishedDomainEvent>(plugin.DomainEvents.Last());
        Assert.Equal(plugin.CurrentReleaseId, published.ReleaseId);
    }

    [Fact]
    public void NewReleaseIsStoredWhereTheCollectionSaysNow()
    {
        var plugin = Sample();
        var first = plugin.CurrentRelease;

        plugin.Upload(Contents('b'));

        var collection = CollectionOf(plugin);
        Assert.Equal(collection.FileStorageServerId, plugin.CurrentRelease.FileStorageServerId);
        Assert.Equal(collection.ContainerPath, plugin.CurrentRelease.ContainerPath);
        Assert.Equal($"{plugin.Id.Value}/{Hash('b')}.dll", plugin.CurrentRelease.RemoteFileName);
        Assert.NotEqual(first.RemoteFileName, plugin.CurrentRelease.RemoteFileName);
    }

    [Fact]
    public void ReleaseMustBeStoredByTheCollectionOfItsPlugin()
    {
        var plugin = Sample();

        AssertBroken<ReleaseMustBeStoredByPluginCollectionRule>(() => plugin.UploadRelease(Collection("Other"), Contents('b')));
    }

    [Fact]
    public void ValidatedReleaseKeepsTheTimeOfTheCheck()
    {
        var release = Sample().CurrentRelease;
        var at = new DateTime(2026, 12, 3, 12, 0, 0, DateTimeKind.Utc);

        release.MarkValidated(at);

        Assert.Equal(at, release.LastValidatedAt);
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
        var overload = Function("Files", "Save", Parameter("path"));
        var lowercase = Function("files", "save");

        AssertBroken<FunctionNamesMustBeUniqueRule>(() => Sample(Contents(functions: [SaveFile, overload])));
        AssertBroken<FunctionNamesMustBeUniqueRule>(() => Sample(Contents(functions: [SaveFile, lowercase])));
    }

    [Fact]
    public void DescribingRaisesDocumentationChanged()
    {
        var plugin = Sample();

        plugin.DescribeFunction("Files.Save", " Saves a file ");
        plugin.DescribeParameter("Files.Save", "content", "Text of the file");

        Assert.Equal("Saves a file", plugin.FindDocumentation("Files.Save")!.Description);
        Assert.Equal("Text of the file", plugin.FindDocumentation("Files.Save")!.FindParameter("content")!.Description);
        Assert.Equal(2, plugin.DomainEvents.OfType<PluginDocumentationChangedDomainEvent>().Count());
    }

    [Fact]
    public void DescribedFunctionAndParameterMustExist()
    {
        var plugin = Sample();

        AssertBroken<FunctionMustExistRule>(() => plugin.DescribeFunction("Files.Load", "x"));
        AssertBroken<ParameterMustExistRule>(() => plugin.DescribeParameter("Files.Save", "size", "x"));
    }

    [Fact]
    public void FunctionOfOlderReleaseCanStillBeDescribed()
    {
        var plugin = Sample(Contents('a', [SaveFile, Function("Files", "Delete", Parameter("path"))]));
        plugin.Upload(Contents('b', [SaveFile]));

        plugin.DescribeParameter("Files.Delete", "path", "File to delete");

        Assert.Equal("File to delete", plugin.FindDocumentation("Files.Delete")!.FindParameter("path")!.Description);
    }

    [Fact]
    public void HintsFillOnlyEmptyFields()
    {
        var plugin = Sample();
        plugin.DescribeParameter("Files.Save", "path", "Mine");

        plugin.Upload(Contents('b', hints: [SaveHint with { Parameters = [new("path", "Hint"), new("content", "Body")] }]));

        var save = plugin.FindDocumentation("Files.Save")!;
        Assert.Equal("Saves a file", save.Description);
        Assert.Equal("Mine", save.FindParameter("path")!.Description);
        Assert.Equal("Body", save.FindParameter("content")!.Description);
    }

    [Fact]
    public void VariableGetsIdAndDefault()
    {
        var plugin = Sample();

        var id = plugin.DefineVariable(" docsPath ", Text, "\"C:/docs\"");

        var variable = plugin.FindVariable(id)!;
        Assert.Equal("docsPath", variable.Key);
        Assert.Equal("\"C:/docs\"", variable.DefaultJson);
    }

    [Fact]
    public void VariableRulesAreChecked()
    {
        var plugin = Sample();
        plugin.DefineVariable("docsPath", Text, "\"C:/docs\"");

        AssertBroken<VariableKeyMustBeProvidedRule>(() => plugin.DefineVariable(" ", Text, "\"x\""));
        AssertBroken<VariableKeyMustBeUniqueRule>(() => plugin.DefineVariable("DocsPath", Text, "\"x\""));
        AssertBroken<VariableTypeMustBeSimpleRule>(() => plugin.DefineVariable("paths", new ArrayType(Text), "[]"));
        AssertBroken<ValueMustMatchTypeRule>(() => plugin.DefineVariable("count", Integer, "\"12\""));
        AssertBroken<ValueMustMatchTypeRule>(() => plugin.DefineVariable("count", Integer, "not json"));
    }

    [Fact]
    public void BoundParameterIsDocumentedWithItsMode()
    {
        var plugin = Sample();
        var docsPath = plugin.DefineVariable("docsPath", Text, "\"C:/docs\"");
        plugin.ClearDomainEvents();

        plugin.BindParameter("Files.Save", "path", docsPath, BindingMode.Fixed);

        var binding = plugin.FindDocumentation("Files.Save")!.FindParameter("path")!.Binding;
        Assert.Equal(new ParameterBinding(docsPath, BindingMode.Fixed), binding);
        Assert.IsType<PluginDocumentationChangedDomainEvent>(Assert.Single(plugin.DomainEvents));
    }

    [Fact]
    public void BindingKeepsDescriptionAndDescribingKeepsBinding()
    {
        var plugin = Sample();
        var docsPath = plugin.DefineVariable("docsPath", Text, "\"C:/docs\"");
        plugin.DescribeParameter("Files.Save", "path", "Where to save");

        plugin.BindParameter("Files.Save", "path", docsPath, BindingMode.Preset);
        plugin.DescribeParameter("Files.Save", "path", "Folder");

        var path = plugin.FindDocumentation("Files.Save")!.FindParameter("path")!;
        Assert.Equal("Folder", path.Description);
        Assert.Equal(BindingMode.Preset, path.Binding!.Mode);
    }

    [Fact]
    public void ParameterTypeMustAcceptVariableType()
    {
        var count = Function("Lights", "Dim", Parameter("level", Integer with { Minimum = 0, Maximum = 10 }));
        var plugin = Sample(Contents(functions: [count]));
        var narrow = plugin.DefineVariable("narrow", Integer with { Minimum = 1, Maximum = 5 }, "3");
        var wide = plugin.DefineVariable("wide", Integer, "3");
        var text = plugin.DefineVariable("text", Text, "\"3\"");

        plugin.BindParameter("Lights.Dim", "level", narrow, BindingMode.Preset);

        AssertBroken<BoundParameterTypeMustMatchVariableRule>(() => plugin.BindParameter("Lights.Dim", "level", wide, BindingMode.Preset));
        AssertBroken<BoundParameterTypeMustMatchVariableRule>(() => plugin.BindParameter("Lights.Dim", "level", text, BindingMode.Fixed));
    }

    [Fact]
    public void BoundVariableMustExist()
    {
        var plugin = Sample();

        AssertBroken<VariableMustExistRule>(() => plugin.BindParameter("Files.Save", "path", new PluginVariableId(Guid.NewGuid()), BindingMode.Fixed));
    }

    [Fact]
    public void NewReleaseMustKeepBindingsFitting()
    {
        var plugin = Sample();
        var docsPath = plugin.DefineVariable("docsPath", Text, "\"C:/docs\"");
        plugin.BindParameter("Files.Save", "path", docsPath, BindingMode.Fixed);
        var changedPath = Function("Files", "Save", Parameter("path", Integer), Parameter("content"));

        AssertBroken<BoundParameterTypeMustMatchVariableRule>(() => plugin.Upload(Contents('b', [changedPath])));

        plugin.Upload(Contents('c', [Function("Files", "Save", Parameter("content"))]));
        Assert.Equal(2, plugin.Releases.Count);
    }

    [Fact]
    public void BoundVariableCannotBeRemovedUntilUnbound()
    {
        var plugin = Sample();
        var docsPath = plugin.DefineVariable("docsPath", Text, "\"C:/docs\"");
        plugin.BindParameter("Files.Save", "path", docsPath, BindingMode.Fixed);

        AssertBroken<VariableMustNotBeBoundRule>(() => plugin.RemoveVariable(docsPath));

        plugin.UnbindParameter("Files.Save", "path");
        plugin.RemoveVariable(docsPath);

        Assert.Empty(plugin.Variables);
        Assert.Null(plugin.FindDocumentation("Files.Save")!.FindParameter("path")!.Binding);
        AssertBroken<VariableMustExistRule>(() => plugin.RemoveVariable(docsPath));
    }

    [Fact]
    public void AutoUpdatePolicyCanBeChanged()
    {
        var plugin = Sample();

        plugin.SetAutoUpdatePolicy(true);

        Assert.True(plugin.AllowsAutoUpdate);
    }

    [Fact]
    public void DetailsChangeWithUniqueName()
    {
        var collection = Collection();
        var files = collection.AddSample("Files");
        var lights = collection.AddSample("Lights", Contents('b'), [files]);

        files.ChangeDetails([files, lights], "Files", "Documents on disk");

        Assert.Equal("Documents on disk", files.Description);
        AssertBroken<PluginNameMustBeUniqueInCollectionRule>(() => files.ChangeDetails([files, lights], "lights", null));
    }

    [Fact]
    public void RemovedPluginRaisesEventAndRejectsChanges()
    {
        var plugin = Sample();
        plugin.ClearDomainEvents();

        plugin.Remove();

        Assert.True(plugin.IsRemoved);
        var removed = Assert.IsType<PluginRemovedFromCollectionDomainEvent>(Assert.Single(plugin.DomainEvents));
        Assert.Equal(plugin.CollectionId, removed.CollectionId);
        AssertBroken<PluginMustNotBeRemovedRule>(() => plugin.Remove());
        AssertBroken<PluginMustNotBeRemovedRule>(() => plugin.Upload(Contents('b')));
        AssertBroken<PluginMustNotBeRemovedRule>(() => plugin.DescribeFunction("Files.Save", "x"));
        AssertBroken<PluginMustNotBeRemovedRule>(() => plugin.DefineVariable("x", Text, "\"x\""));
    }
}
