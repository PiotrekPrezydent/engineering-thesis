using System.Text.Json.Serialization;

namespace Dara.Clients.Sdk.Plugins.Execution.Isolated.Protocol;

// a message between the app and the process of a plugin; kind names the message in its json
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(LoadReleaseMessage), "load-release")]
[JsonDerivedType(typeof(ReleaseLoadedMessage), "release-loaded")]
[JsonDerivedType(typeof(InvokeMessage), "invoke")]
[JsonDerivedType(typeof(InvokeResultMessage), "invoke-result")]
[JsonDerivedType(typeof(CancelMessage), "cancel")]
[JsonDerivedType(typeof(ShutdownMessage), "shutdown")]
internal abstract record PipeMessage;
