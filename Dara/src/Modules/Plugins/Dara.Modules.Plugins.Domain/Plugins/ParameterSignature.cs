using Dara.BuildingBlocks.Domain;
using Dara.Modules.Plugins.Domain.Types;

namespace Dara.Modules.Plugins.Domain.Plugins;

// required when the c# parameter has no default value, as in meai; default json is that c# value
public record ParameterSignature(string Name, TypeDescription Type, bool IsRequired, string? DefaultJson) : IValueObject;
