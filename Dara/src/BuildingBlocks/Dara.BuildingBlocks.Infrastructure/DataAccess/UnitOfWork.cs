using System.Text.Json;
using System.Text.RegularExpressions;
using Dara.BuildingBlocks.Application.DataAccess;
using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Application.Exceptions;
using Dara.BuildingBlocks.Domain.Entities;
using Dara.BuildingBlocks.Domain.Events;
using Dara.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.BuildingBlocks.Infrastructure.DataAccess.DomainEventsMapping;
using Dara.BuildingBlocks.Infrastructure.DataAccess.Entities;
using Dara.BuildingBlocks.Infrastructure.Messaging.Outbox;
using Dara.BuildingBlocks.Infrastructure.Messaging.Outbox.Mapping;
using Dara.BuildingBlocks.Infrastructure.Messaging.Outbox.Persistence;
using Dara.BuildingBlocks.Infrastructure.Messaging.Queue;
using Dara.BuildingBlocks.Infrastructure.Processing.DomainEvents;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Dara.BuildingBlocks.Infrastructure.DataAccess;

public class UnitOfWork : IUnitOfWork
{
    private readonly DbContext _context;
    private readonly IDomainEventsDispatcher _domainEventsDispatcher;
    private readonly IDomainEventNotificationMapper _domainEventNotificationMapper;
    private readonly IOutboxMessagesTypeMapper _outboxMessagesTypeMapper;
    private readonly IOutboxRepository _outboxRepository;
    private readonly QueueSignal<OutboxMessage> _outboxSignal;
    private readonly TimeProvider _timeProvider;
    
    public UnitOfWork(DbContext context, IDomainEventsDispatcher domainEventsDispatcher, IOutboxMessagesTypeMapper outboxMessagesTypeMapper, IOutboxRepository outboxRepository, QueueSignal<OutboxMessage> outboxSignal, IDomainEventNotificationMapper domainEventNotificationMapper, TimeProvider timeProvider)
    {
        _domainEventsDispatcher = domainEventsDispatcher;
        _outboxMessagesTypeMapper = outboxMessagesTypeMapper;
        _outboxRepository = outboxRepository;
        _outboxSignal = outboxSignal;
        _domainEventNotificationMapper = domainEventNotificationMapper;
        _context = context;
        _timeProvider = timeProvider;
    }

    // handlers of domain events run in the same save and may raise more events (a new collection subscribes its
    // creator): they are taken in rounds, so their notifications reach the outbox too
    private const int MaxDomainEventRounds = 8;

    // error numbers of sql server
    private const int DuplicateKeyInIndex = 2601;
    private const int DuplicateKeyInConstraint = 2627;

    public async Task CommitAsync()
    {
        // an event takes the time of the system when it is raised; moved to the clock of the module, the events of one save
        // keep their order
        var clockShift = _timeProvider.GetUtcNow().UtcDateTime - DateTime.UtcNow;

        var notifications = new List<IDomainEventNotification<IDomainEvent>>();
        for (var round = 0; ; round++)
        {
            var entities = _context.ChangeTracker.Entries<Entity>().Where(e => e.Entity.DomainEvents.Any()).ToList();
            if (entities.Count == 0)
                break;

            if (round == MaxDomainEventRounds)
                throw new InvalidOperationException($"domain event handlers kept raising events after {MaxDomainEventRounds} rounds");

            var domainEvents = entities.SelectMany(e => e.Entity.DomainEvents).Select(e => MoveToModuleClock(e, clockShift)).ToList();
            foreach(var entity in entities)
                entity.Entity.ClearDomainEvents();

            foreach (var domainEvent in domainEvents)
            {
                var notificationType = _domainEventNotificationMapper.GetNotificationTypeForDomainEvent(domainEvent.GetType());
                if(notificationType == null)
                    continue;

                var notification = Activator.CreateInstance(notificationType, domainEvent.EventId, domainEvent) as IDomainEventNotification<IDomainEvent>;
                if(notification == null)
                    continue;

                notifications.Add(notification);
            }

            foreach (var domainEvent in domainEvents)
                await _domainEventsDispatcher.DispatchAsync((dynamic)domainEvent); //dynamic ensure that IDomainEvent is correct type for service provider
        }

        foreach (var notification in notifications)
        {
            var type = _outboxMessagesTypeMapper.GetTypeNameForMessageWithType(notification.GetType());
            var data = JsonSerializer.Serialize(notification,notification.GetType());
            
            var message = new OutboxMessage(notification.NotificationId, notification.DomainEvent.OccurredOn,type,data);
            
            await _outboxRepository.AddAsync(message, CancellationToken.None);
        }
        
        // handlers of domain events may add messages too
        var hasNewMessages = _context.ChangeTracker.Entries<OutboxMessage>().Any(e => e.State == EntityState.Added);

        AggregateRevision.RaiseForChangedChildren(_context);

        await SaveChangesAsync();
        //fix for too many outbox calls
        if (hasNewMessages)
            _outboxSignal.Notify();
    }

    private static IDomainEvent MoveToModuleClock(IDomainEvent domainEvent, TimeSpan clockShift)
    {
        return domainEvent is DomainEventBase raised ? raised with { OccurredOn = raised.OccurredOn + clockShift } : domainEvent;
    }

    // callers outside this project do not know ef core, so a lost race gets an exception of its own
    private async Task SaveChangesAsync()
    {
        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw new ConcurrencyConflictException(ex);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: DuplicateKeyInIndex or DuplicateKeyInConstraint } sqlError)
        {
            throw new UniqueConstraintViolationException(GetIndexName(sqlError), ex);
        }
    }

    // the message quotes the table and then the index, or the constraint and then the table
    private static string? GetIndexName(SqlException error)
    {
        var quoted = Regex.Matches(error.Message, "'([^']+)'");
        var position = error.Number == DuplicateKeyInIndex ? 1 : 0;
        return quoted.Count > position ? quoted[position].Groups[1].Value : null;
    }
}


