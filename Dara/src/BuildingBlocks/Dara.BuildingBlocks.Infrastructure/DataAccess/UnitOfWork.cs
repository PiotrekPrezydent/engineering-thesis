using System.Text.RegularExpressions;
using Dara.BuildingBlocks.Application.DataAccess;
using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Application.Exceptions;
using Dara.BuildingBlocks.Domain.Entities;
using Dara.BuildingBlocks.Domain.Events;
using Dara.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.BuildingBlocks.Infrastructure.DataAccess.DomainEventsMapping;
using Dara.BuildingBlocks.Infrastructure.DataAccess.Entities;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventMessages;
using Dara.BuildingBlocks.Infrastructure.Messaging.Outbox;
using Dara.BuildingBlocks.Infrastructure.Messaging.Outbox.Mapping;
using Dara.BuildingBlocks.Infrastructure.Messaging.Queue;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Dara.BuildingBlocks.Infrastructure.DataAccess;

public class UnitOfWork : IUnitOfWork
{
    private readonly DbContext _context;
    private readonly IDomainEventNotificationMapper _domainEventNotificationMapper;
    private readonly IOutboxMessagesTypeMapper _outboxMessagesTypeMapper;
    private readonly IEventMessageRepository<OutboxMessage> _outboxRepository;
    private readonly MessageSerializer _serializer;
    private readonly QueueSignal<OutboxMessage> _outboxSignal;
    private readonly TimeProvider _timeProvider;
    
    public UnitOfWork(DbContext context, IOutboxMessagesTypeMapper outboxMessagesTypeMapper, IEventMessageRepository<OutboxMessage> outboxRepository,
        MessageSerializer serializer, QueueSignal<OutboxMessage> outboxSignal, IDomainEventNotificationMapper domainEventNotificationMapper, TimeProvider timeProvider)
    {
        _outboxMessagesTypeMapper = outboxMessagesTypeMapper;
        _outboxRepository = outboxRepository;
        _serializer = serializer;
        _outboxSignal = outboxSignal;
        _domainEventNotificationMapper = domainEventNotificationMapper;
        _context = context;
        _timeProvider = timeProvider;
    }

    // error numbers of sql server
    private const int DuplicateKeyInIndex = 2601;
    private const int DuplicateKeyInConstraint = 2627;

    public async Task CommitAsync()
    {
        var entities = _context.ChangeTracker.Entries<Entity>().Select(e => e.Entity).Where(e => e.DomainEvents.Count > 0).ToList();
        var domainEvents = entities.SelectMany(e => e.DomainEvents).ToList();
        entities.ForEach(e => e.ClearDomainEvents());

        // the events are a tick apart, so those of one aggregate leave the outbox in the order they were raised
        var savedAt = _timeProvider.GetUtcNow().UtcDateTime;
        for (var i = 0; i < domainEvents.Count; i++)
            await AddToOutboxAsync(domainEvents[i], savedAt.AddTicks(i));

        var hasNewMessages = _context.ChangeTracker.Entries<OutboxMessage>().Any(e => e.State == EntityState.Added);

        AggregateRevision.RaiseForChangedChildren(_context);

        await SaveChangesAsync();

        // most saves have no event, and a signal without one would only make the worker read an empty queue
        if (hasNewMessages)
            _outboxSignal.Notify();
    }

    // an event without a notification stays in the module
    private async Task AddToOutboxAsync(IDomainEvent domainEvent, DateTime occurredOn)
    {
        var notificationType = _domainEventNotificationMapper.GetNotificationTypeForDomainEvent(domainEvent.GetType());
        if (notificationType is null)
            return;

        if (domainEvent is DomainEventBase raised)
            domainEvent = raised with { OccurredOn = occurredOn };

        var notification = (IDomainEventNotification<IDomainEvent>)Activator.CreateInstance(notificationType, domainEvent.EventId, domainEvent)!;
        var type = _outboxMessagesTypeMapper.GetTypeNameForMessageWithType(notificationType);
        var data = _serializer.Write(notification);
        await _outboxRepository.AddAsync(new OutboxMessage(notification.NotificationId, occurredOn, type, data, MessageTrace.Current), CancellationToken.None);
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


