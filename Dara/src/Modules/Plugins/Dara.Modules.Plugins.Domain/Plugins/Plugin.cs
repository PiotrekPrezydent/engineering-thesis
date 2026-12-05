using Dara.Modules.Plugins.Domain.Common;
using System.Diagnostics.CodeAnalysis;
using Dara.BuildingBlocks.Domain;
using Dara.Modules.Plugins.Domain.PluginCollections;
using Dara.Modules.Plugins.Domain.PluginCollections.Rules;
using Dara.Modules.Plugins.Domain.Plugins.Events;
using Dara.Modules.Plugins.Domain.Plugins.Rules;
using Dara.Modules.Plugins.Domain.Types;

namespace Dara.Modules.Plugins.Domain.Plugins;

// stable identity of a plugin in a collection: every uploaded release, documentation by function name and variables
public class Plugin : Entity, IAggregateRoot
{
    public PluginId Id { get; private set; }

    public PluginCollectionId CollectionId { get; private set; }

    // the account that added the plugin, it owns the plugin even when it only edits the collection
    public UserId CreatorId { get; private set; }

    public string Name { get; private set; }

    public string? Description { get; private set; }

    // soft delete, queued commands and run history still point at the plugin
    public bool IsRemoved { get; private set; }

    // the author lets new releases reach clients that turned auto update on
    public bool AllowsAutoUpdate { get; private set; }

    public PluginReleaseId CurrentReleaseId { get; private set; }

    public PluginRelease CurrentRelease => _releases.Single(r => r.Id == CurrentReleaseId);

    // installations may use older releases, so every release stays
    public IReadOnlyList<PluginRelease> Releases => _releases.AsReadOnly();
    private List<PluginRelease> _releases;

    public IReadOnlyList<FunctionDocumentation> Documentation => _documentation.AsReadOnly();
    private List<FunctionDocumentation> _documentation;

    public IReadOnlyList<PluginVariable> Variables => _variables.AsReadOnly();
    private List<PluginVariable> _variables;

    // ef core fills the properties
#pragma warning disable CS8618
    private Plugin() { }
#pragma warning restore CS8618

    private Plugin(PluginCollection collection, UserId creatorId, string name, AssemblyContents contents)
    {
        Id = new PluginId(Guid.NewGuid());
        CollectionId = collection.Id;
        CreatorId = creatorId;
        Name = name.Trim();
        _releases = [];
        _documentation = [];
        _variables = [];

        AddRelease(collection, contents);

        AddDomainEvent(new PluginCreatedDomainEvent(Id, CollectionId, CreatorId));
    }

    // only through PluginCollection.AddPlugin, which checks the name in the collection
    internal static Plugin Create(PluginCollection collection, UserId creatorId, string name, AssemblyContents contents)
    {
        return new Plugin(collection, creatorId, name, contents);
    }

    public PluginRelease? FindRelease(PluginReleaseId releaseId)
    {
        return _releases.FirstOrDefault(r => r.Id == releaseId);
    }

    public FunctionDocumentation? FindDocumentation(string functionName)
    {
        return _documentation.FirstOrDefault(d => d.FunctionName == functionName);
    }

    public PluginVariable? FindVariable(PluginVariableId variableId)
    {
        return _variables.FirstOrDefault(v => v.Id == variableId);
    }

    // the new release becomes current, installations move to it by auto update or by hand; the collection of the plugin
    // says where its file is stored
    public void UploadRelease(PluginCollection collection, AssemblyContents contents)
    {
        CheckRule(new PluginMustNotBeRemovedRule(IsRemoved));
        CheckRule(new ReleaseMustBeStoredByPluginCollectionRule(CollectionId, collection.Id));

        var release = AddRelease(collection, contents);

        AddDomainEvent(new PluginReleasePublishedDomainEvent(Id, release.Id));
    }

    // collection plugins are the plugins of the collection the handler loaded
    public void ChangeDetails(IReadOnlyList<Plugin> collectionPlugins, string name, string? description)
    {
        CheckRule(new PluginMustNotBeRemovedRule(IsRemoved));
        CheckRule(new PluginNameMustBeProvidedRule(name));
        CheckRule(new PluginNameMustBeUniqueInCollectionRule(
            collectionPlugins.Where(p => p.CollectionId == CollectionId && p.Id != Id).ToList(), name));

        Name = name.Trim();
        Description = description;
    }

    public void DescribeFunction(string functionName, string description)
    {
        CheckFunction(functionName);

        FindDocumentation(functionName)!.Describe(description);

        AddDomainEvent(new PluginDocumentationChangedDomainEvent(Id));
    }

    public void DescribeParameter(string functionName, string parameterName, string description)
    {
        CheckParameter(functionName, parameterName);

        FindDocumentation(functionName)!.DescribeParameter(parameterName, description);

        AddDomainEvent(new PluginDocumentationChangedDomainEvent(Id));
    }

    // the parameter type must accept the variable type in every release that has the parameter
    public void BindParameter(string functionName, string parameterName, PluginVariableId variableId, BindingMode mode)
    {
        CheckParameter(functionName, parameterName);
        CheckRule(new VariableMustExistRule(_variables, variableId));

        var variable = FindVariable(variableId)!;
        foreach (var parameter in ParameterInReleases(functionName, parameterName))
        {
            CheckRule(new BoundParameterTypeMustMatchVariableRule(parameter.Type, variable.Type));
        }

        FindDocumentation(functionName)!.Bind(parameterName, new ParameterBinding(variableId, mode));

        AddDomainEvent(new PluginDocumentationChangedDomainEvent(Id));
    }

    public void UnbindParameter(string functionName, string parameterName)
    {
        CheckParameter(functionName, parameterName);

        FindDocumentation(functionName)!.Unbind(parameterName);

        AddDomainEvent(new PluginDocumentationChangedDomainEvent(Id));
    }

    // the default value gives every installation a value at once
    public PluginVariableId DefineVariable(string key, TypeDescription type, string defaultJson)
    {
        CheckRule(new PluginMustNotBeRemovedRule(IsRemoved));
        CheckRule(new VariableKeyMustBeProvidedRule(key));
        CheckRule(new VariableKeyMustBeUniqueRule(_variables, key));
        CheckRule(new VariableTypeMustBeSimpleRule(type));
        CheckRule(new ValueMustMatchTypeRule(type, defaultJson));

        var variable = PluginVariable.Create(key, type, defaultJson);
        _variables.Add(variable);

        return variable.Id;
    }

    // bindings go first; values left in installations are ignored
    public void RemoveVariable(PluginVariableId variableId)
    {
        CheckRule(new PluginMustNotBeRemovedRule(IsRemoved));
        CheckRule(new VariableMustExistRule(_variables, variableId));
        CheckRule(new VariableMustNotBeBoundRule(_documentation, variableId));

        _variables.RemoveAll(v => v.Id == variableId);
    }

    // counts when a release is published, so turning it off later changes no installation
    public void SetAutoUpdatePolicy(bool allowsAutoUpdate)
    {
        CheckRule(new PluginMustNotBeRemovedRule(IsRemoved));

        AllowsAutoUpdate = allowsAutoUpdate;
    }

    // installations go by internal commands, one per client, the row stays as removed
    public void Remove()
    {
        CheckRule(new PluginMustNotBeRemovedRule(IsRemoved));

        IsRemoved = true;

        AddDomainEvent(new PluginRemovedFromCollectionDomainEvent(Id, CollectionId));
    }

    [MemberNotNull(nameof(CurrentReleaseId))]
    private PluginRelease AddRelease(PluginCollection collection, AssemblyContents contents)
    {
        CheckRule(new PluginHashMustBeSha256Rule(contents.Hash));
        CheckRule(new ReleaseMustDifferFromEarlierRule(_releases, contents.Hash));
        CheckRule(new FunctionNamesMustBeUniqueRule(contents.Functions));
        CheckBindingsStillFit(contents.Functions);

        var release = PluginRelease.Create(contents, Id, collection.FileStorageServerId, collection.ContainerPath);
        _releases.Add(release);
        CurrentReleaseId = release.Id;

        AddMissingDocumentation(contents);

        return release;
    }

    // a binding made for earlier releases must fit the parameter of the same name in the new one
    private void CheckBindingsStillFit(IReadOnlyList<FunctionSignature> functions)
    {
        foreach (var function in functions)
        {
            var bindings = FindDocumentation(function.Name)?.Parameters.Where(p => p.Binding is not null) ?? [];
            foreach (var bound in bindings)
            {
                if (function.FindParameter(bound.ParameterName) is { } parameter && FindVariable(bound.Binding!.VariableId) is { } variable)
                {
                    CheckRule(new BoundParameterTypeMustMatchVariableRule(parameter.Type, variable.Type));
                }
            }
        }
    }

    // functions known by name keep their documentation, new ones get an empty entry; hints fill empty fields
    private void AddMissingDocumentation(AssemblyContents contents)
    {
        foreach (var function in contents.Functions)
        {
            var documentation = FindDocumentation(function.Name);
            if (documentation is null)
            {
                documentation = FunctionDocumentation.Create(function.Name);
                _documentation.Add(documentation);
            }

            if (contents.Hints.FirstOrDefault(h => h.FunctionName == function.Name) is { } hint)
            {
                documentation.Prefill(hint);
            }
        }
    }

    private IEnumerable<ParameterSignature> ParameterInReleases(string functionName, string parameterName)
    {
        return _releases
            .Select(r => r.FindFunction(functionName)?.FindParameter(parameterName))
            .OfType<ParameterSignature>();
    }

    // a function of any release, documentation covers older releases too
    private void CheckFunction(string functionName)
    {
        CheckRule(new PluginMustNotBeRemovedRule(IsRemoved));
        CheckRule(new FunctionMustExistRule(_releases, functionName));
    }

    private void CheckParameter(string functionName, string parameterName)
    {
        CheckFunction(functionName);
        CheckRule(new ParameterMustExistRule(_releases, functionName, parameterName));
    }
}
