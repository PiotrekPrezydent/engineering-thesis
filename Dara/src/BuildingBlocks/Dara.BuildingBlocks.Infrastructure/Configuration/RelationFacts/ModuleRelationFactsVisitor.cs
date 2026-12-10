using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.BuildingBlocks.Infrastructure.Common.Visitors;
using Dara.BuildingBlocks.Infrastructure.Messaging.Outbox;
using Dara.BuildingBlocks.Infrastructure.Processing.DomainEvents;
using Microsoft.Extensions.DependencyInjection;

namespace Dara.BuildingBlocks.Infrastructure.Configuration.RelationFacts;

// runs after the processing visitor, it decorates the dispatcher registered there
public class ModuleRelationFactsVisitor : IVisitor<ModuleRelationFactsConfiguration>
{
    private readonly IServiceCollection _services;

    public ModuleRelationFactsVisitor(IServiceCollection services)
    {
        _services = services;
    }

    public void Visit(ModuleRelationFactsConfiguration instance)
    {
        // a module without relations keeps the plain dispatcher
        if (instance.Map.Count == 0)
            return;

        _services.AddSingleton(new RelationFactsMap(instance.Map));
        _services.AddTypeWiseDecorator(typeof(RelationFactsDispatcherDecorator));
        _services.AddScoped<IDomainEventNotificationHandler<RelationFactsNotification>, PublishRelationFactsHandler>();
    }
}
