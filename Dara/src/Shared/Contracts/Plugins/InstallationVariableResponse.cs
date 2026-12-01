using Dara.Shared.Contracts.Functions;

namespace Dara.Shared.Contracts.Plugins;

public record InstallationVariableResponse(Guid VariableId, string Key, TypeDescription Type, string ValueJson, bool IsDefault);
