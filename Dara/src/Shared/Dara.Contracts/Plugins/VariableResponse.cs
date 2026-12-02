using Dara.Contracts.Types;

namespace Dara.Contracts.Plugins;

public record VariableResponse(Guid Id, string Key, TypeDescription Type, string DefaultJson);
