using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Application.Queries;
using Dara.BuildingBlocks.Domain.Events;
using Dara.BuildingBlocks.Integration;
using Microsoft.Extensions.DependencyInjection;

namespace Dara.BuildingBlocks.Infrastructure.Mediation.HandlerResolving;

public class HandlersResolver : IHandlersResolver
{
    readonly IServiceProvider _serviceProvider;

    public HandlersResolver(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
    }

    public ICommandHandler<TCommand> GetCommandHandler<TCommand>() 
        where TCommand : ICommand
    {
        return _serviceProvider.GetRequiredService<ICommandHandler<TCommand>>();
    }

    public ICommandHandler<TCommand, TResult> GetCommandHandler<TCommand, TResult>() 
        where TCommand : ICommand<TResult>
    {
        return _serviceProvider.GetRequiredService<ICommandHandler<TCommand, TResult>>();
    }

    public IQueryHandler<TQuery, TResult> GetQueryHandler<TQuery, TResult>() where TQuery : IQuery<TResult>
    {
        return _serviceProvider.GetRequiredService<IQueryHandler<TQuery, TResult>>();
    }

    public IEnumerable<IDomainEventHandler<TDomainEvent>> GetDomainEventHandlers<TDomainEvent>() 
        where TDomainEvent : IDomainEvent
    {
        return _serviceProvider.GetServices<IDomainEventHandler<TDomainEvent>>();
    }

    public IEnumerable<IDomainEventNotificationHandler<TDomainNotification>> GetDomainEventNotificationHandlers<TDomainNotification>() where TDomainNotification : IDomainEventNotification
    {
        return _serviceProvider.GetServices<IDomainEventNotificationHandler<TDomainNotification>>();
    }

    public IEnumerable<IIntegrationEventHandler<TIntegrationEvent>> GetIntegrationEventHandlers<TIntegrationEvent>() where TIntegrationEvent : IIntegrationEvent
    {
        return _serviceProvider.GetServices<IIntegrationEventHandler<TIntegrationEvent>>();
    }
}