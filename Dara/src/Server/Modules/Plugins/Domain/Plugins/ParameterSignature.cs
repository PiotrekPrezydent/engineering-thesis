using Dara.Server.BuildingBlocks.Domain;
using Dara.Server.Modules.Plugins.Domain.Types;

namespace Dara.Server.Modules.Plugins.Domain.Plugins;

// required when the c# parameter has no default value, as in meai; default json is that c# value
public record ParameterSignature(string Name, TypeDescription Type, bool IsRequired, string? DefaultJson) : IValueObject;
