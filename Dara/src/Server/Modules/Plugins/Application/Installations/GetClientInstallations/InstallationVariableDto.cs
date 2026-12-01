using Dara.Server.Modules.Plugins.Domain.Types;

namespace Dara.Server.Modules.Plugins.Application.Installations.GetClientInstallations;

public record InstallationVariableDto(Guid VariableId, string Key, TypeDescription Type, string ValueJson, bool IsDefault);
