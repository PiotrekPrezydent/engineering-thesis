using Dara.Shared.Contracts.Types;

namespace Dara.Shared.Contracts.Plugins;

public record InstallationVariableResponse(Guid VariableId, string Key, TypeDescription Type, string ValueJson, bool IsDefault);
