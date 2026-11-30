using Dara.Server.BuildingBlocks.Domain;

namespace Dara.Server.Modules.Plugins.Domain.Plugins;

// texts from [Description] attributes, only to prefill empty documentation
public record FunctionHint(string FunctionName, string? Description, IReadOnlyList<ParameterHint> Parameters) : IValueObject;
