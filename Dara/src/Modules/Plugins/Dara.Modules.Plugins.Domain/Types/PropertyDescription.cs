namespace Dara.Modules.Plugins.Domain.Types;

// one property of an object type, the name is camelCase like in json
public sealed record PropertyDescription(string Name, TypeDescriptor Type, bool IsRequired) : IValueObject;
