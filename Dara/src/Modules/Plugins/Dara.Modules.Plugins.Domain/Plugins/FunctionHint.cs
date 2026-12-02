using Dara.BuildingBlocks.Domain;

namespace Dara.Modules.Plugins.Domain.Plugins;

// texts from [Description] attributes, only to prefill empty documentation
public record FunctionHint(string FunctionName, string? Description, IReadOnlyList<ParameterHint> Parameters) : IValueObject;
