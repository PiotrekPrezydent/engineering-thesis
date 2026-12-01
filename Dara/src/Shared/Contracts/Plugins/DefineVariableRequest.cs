namespace Dara.Shared.Contracts.Plugins;

// the kind is string, integer, number or boolean, any case; the default is json text
public record DefineVariableRequest(string Key, string Kind, bool IsNullable, string DefaultJson);
