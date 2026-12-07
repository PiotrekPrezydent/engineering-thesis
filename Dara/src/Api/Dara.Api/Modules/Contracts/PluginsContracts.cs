namespace Dara.Api.Modules.Contracts;

// requests of the plugins endpoints

// storage servers
public sealed record ListStorageServersRequest(string? Type);

public sealed record AddStorageServerRequest(string Name, string Type, string Address, IReadOnlyDictionary<string, string>? Settings);

public sealed record GetStorageServerRequest(Guid StorageServerId);

public sealed record DeleteStorageServerRequest(Guid StorageServerId);

// plugin collections
public sealed record ListPluginCollectionsRequest(bool? SubscribedOnly);

public sealed record CreatePluginCollectionRequest(string Name, Guid StorageServerId);

public sealed record GetPluginCollectionRequest(Guid CollectionId);

public sealed record DeletePluginCollectionRequest(Guid CollectionId);

public sealed record SubscribePluginCollectionRequest(Guid CollectionId);

public sealed record UnsubscribePluginCollectionRequest(Guid CollectionId);

// plugins
public sealed record ListPluginsRequest(Guid? CollectionId);

public sealed record GetPluginRequest(Guid PluginId);

public sealed record UpdatePluginRequest(string? Name, string? Description, bool? AutoUpdate);

public sealed record DeletePluginRequest(Guid PluginId);

public sealed record DescribeFunctionRequest(string Description);

public sealed record DescribeParameterRequest(string Description);

public sealed record BindParameterRequest(Guid VariableId);

public sealed record UnbindParameterRequest(Guid PluginId, string FunctionName, string ParameterName);

public sealed record AddPluginVariableRequest(string Name, string? DefaultValue, bool IsSecret);

public sealed record DeletePluginVariableRequest(Guid PluginId, Guid VariableId);

// plugin installations
public sealed record ListPluginInstallationsRequest(Guid? PluginId);

public sealed record GetPluginInstallationRequest(Guid InstallationId);

public sealed record InstallPluginRequest(Guid PluginId, Guid? ReleaseId);

public sealed record UninstallPluginRequest(Guid InstallationId);

public sealed record UpdatePluginInstallationRequest(bool? Enabled, bool? AutoUpdate, Guid? ReleaseId);

public sealed record UpdateInstalledFunctionRequest(bool Enabled);

public sealed record SetInstallationVariableRequest(string Value);

public sealed record ResetInstallationVariableRequest(Guid InstallationId, Guid VariableId);

public sealed record ConfirmInstallationRequest(Guid? ReleaseId);

public sealed record ReportInstallationFailureRequest(string Reason);
