using Dara.Contracts.Types;

namespace Dara.Contracts.Plugins;

public record InstallationVariableResponse(Guid VariableId, string Key, TypeDescription Type, string ValueJson, bool IsDefault);
