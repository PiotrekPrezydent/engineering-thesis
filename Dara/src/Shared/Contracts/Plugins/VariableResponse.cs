using Dara.Shared.Contracts.Types;

namespace Dara.Shared.Contracts.Plugins;

public record VariableResponse(Guid Id, string Key, TypeDescription Type, string DefaultJson);
