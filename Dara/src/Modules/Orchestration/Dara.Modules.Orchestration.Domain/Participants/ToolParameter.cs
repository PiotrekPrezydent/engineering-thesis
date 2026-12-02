using Dara.BuildingBlocks.Domain;
using Dara.Modules.Orchestration.Domain.Types;

namespace Dara.Modules.Orchestration.Domain.Participants;

// a parameter the model sees, default is the json value the device uses when the model leaves it out
public record ToolParameter(string Name, string Description, TypeDescription Type, bool IsRequired, string? DefaultJson) : IValueObject;
