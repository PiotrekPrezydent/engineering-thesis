using Dara.Modules.Plugins.Domain.Types;

namespace Dara.Modules.Plugins.Domain.Plugins.Signatures;

// required when the c# parameter has no default value, as in meai; default json is that c# value
public record ParameterSignature(string Name, TypeDescriptor Type, bool IsRequired, string? DefaultJson) : IValueObject;
