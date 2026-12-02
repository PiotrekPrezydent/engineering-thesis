using Dara.BuildingBlocks.Domain;

namespace Dara.Modules.Plugins.Domain.Plugins;

public record ParameterHint(string ParameterName, string Description) : IValueObject;
