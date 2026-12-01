namespace Dara.Shared.Contracts.Plugins;

// only functions available now, from the confirmed release; the type name is the full name
public record ClientFunctionDto(Guid FunctionId, string TypeName, string MethodName, IReadOnlyList<ClientBindingDto> Bindings);
