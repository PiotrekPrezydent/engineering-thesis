using Dara.BuildingBlocks.Infrastructure.Common.Types;
using Dara.BuildingBlocks.Infrastructure.Common.Visitors;
using Dara.BuildingBlocks.Infrastructure.Processing.Commands;
using Dara.Analyzers.Attributes;

namespace Dara.BuildingBlocks.Infrastructure.Configuration.Processing;

// commands of a module; its internal commands live with the outbox and the inbox in
// ModuleMessagingConfiguration, because their worker shares the options of those workers
[GenerateBuilder]
public partial class ModuleProcessingConfiguration : IVisitable<ModuleProcessingConfiguration>
{
    [ObsoleteMethodOnRepeatedType(typeof(ICommandExecutor))]
    public ITypeKey<ICommandExecutor> CommandExecutor { get; set; }

    public void Accept(IVisitor<ModuleProcessingConfiguration> visitor)
    {
        visitor.Visit(this);
    }
}
