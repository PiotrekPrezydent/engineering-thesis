using Dara.Shared.Contracts.Functions;

namespace Dara.Server.Modules.Orchestration.Application.Participants.ReplacePluginFunctions;

// an enabled function of an enabled plugin, the id is the id of the installed function
public record PluginFunctionSnapshot(Guid FunctionId, FunctionDescription Description);
