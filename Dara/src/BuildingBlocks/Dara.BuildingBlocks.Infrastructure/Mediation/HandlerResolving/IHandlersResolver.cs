using Dara.BuildingBlocks.Application.Commands;
using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Application.Queries;
using Dara.BuildingBlocks.Domain.Events;
using Dara.BuildingBlocks.Integration;

namespace Dara.BuildingBlocks.Infrastructure.Mediation.HandlerResolving;

public interface IHandlersResolver
{
    public ICommandHandler<TCommand> GetCommandHandler<TCommand>() 
        where TCommand : ICommand;
    
    public ICommandHandler<TCommand, TResult> GetCommandHandler<TCommand, TResult>() 
        where TCommand : ICommand<TResult>;

    public IQueryHandler<TQuery, TResult> GetQueryHandler<TQuery, TResult>() 
        where TQuery : IQuery<TResult>;

    public IEnumerable<IDomainEventHandler<TDomainEvent>> GetDomainEventHandlers<TDomainEvent>()
        where TDomainEvent : IDomainEvent;
    
    public IEnumerable<IDomainEventNotificationHandler<TDomainEventNotification>> GetDomainEventNotificationHandlers<TDomainEventNotification>() 
        where TDomainEventNotification : IDomainEventNotification;
    
    public IEnumerable<IIntegrationEventHandler<TIntegrationEvent>> GetIntegrationEventHandlers<TIntegrationEvent>() 
        where TIntegrationEvent : IIntegrationEvent;
}