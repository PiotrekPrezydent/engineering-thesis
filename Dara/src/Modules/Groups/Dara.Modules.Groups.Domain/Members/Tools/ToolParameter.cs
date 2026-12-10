using Dara.Modules.Groups.Domain.Types;

namespace Dara.Modules.Groups.Domain.Members.Tools;

// a parameter the model sees, default is the json value the device uses when the model leaves it out
public record ToolParameter(string Name, string Description, TypeDescriptor Type, bool IsRequired, string? DefaultJson) : IValueObject;
