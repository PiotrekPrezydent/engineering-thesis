using Dara.Server.BuildingBlocks.Domain;

namespace Dara.Server.Modules.Orchestration.Domain.Types;

// one property of an object type, the name is camelCase like in json
public sealed record PropertyDescription(string Name, TypeDescription Type, bool IsRequired) : IValueObject;
