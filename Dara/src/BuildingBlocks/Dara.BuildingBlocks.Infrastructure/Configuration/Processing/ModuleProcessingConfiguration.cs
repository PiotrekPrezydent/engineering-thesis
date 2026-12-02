using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Infrastructure.Common.Types;
using Dara.BuildingBlocks.Infrastructure.Common.Visitors;
using Dara.BuildingBlocks.Infrastructure.Processing.Commands;
using Dara.BuildingBlocks.Infrastructure.Processing.DomainEvents;
using Dara.BuildingBlocks.Infrastructure.Processing.InternalCommands;
using Dara.Analyzers.Attributes;

namespace Dara.BuildingBlocks.Infrastructure.Configuration.Processing;

[GenerateBuilder]
public partial class ModuleProcessingConfiguration : IVisitable<ModuleProcessingConfiguration>
{
    [ObsoleteMethodOnRepeatedType(typeof(IDomainEventsDispatcher))]
    public ITypeKey<IDomainEventsDispatcher> DomainEventDispatcher{ get; set; }

    [ObsoleteMethodOnRepeatedType(typeof(ICommandExecutor))]
    public ITypeKey<ICommandExecutor> CommandExecutor { get; set; }

    [ObsoleteMethodOnRepeatedType(typeof(IInternalCommandScheduler))]
    public ITypeKey<IInternalCommandScheduler> InternalCommandScheduler { get; set; }

    [ObsoleteMethodOnRepeatedType(typeof(IInternalCommandProcessor))]
    public ITypeKey<IInternalCommandProcessor> InternalCommandProcessor { get; set; }

    public void Accept(IVisitor<ModuleProcessingConfiguration> visitor)
    {
        visitor.Visit(this);
    }
}
