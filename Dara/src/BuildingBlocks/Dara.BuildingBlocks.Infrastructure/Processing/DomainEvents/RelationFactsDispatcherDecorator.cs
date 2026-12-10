using System.Text.Json;
using Dara.BuildingBlocks.Domain.Events;
using Dara.BuildingBlocks.Infrastructure.AccessControl;
using Dara.BuildingBlocks.Infrastructure.Configuration.RelationFacts;
using Dara.BuildingBlocks.Infrastructure.Messaging.Outbox;
using Dara.BuildingBlocks.Infrastructure.Messaging.Outbox.Mapping;
using Dara.BuildingBlocks.Infrastructure.Messaging.Outbox.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Dara.BuildingBlocks.Infrastructure.Processing.DomainEvents;

// adds the relation facts of a domain event to the outbox in the save of the command, so a relation and the change it
// comes from are stored together; all facts of one commit go into one message, because rows inserted by one save get
// their Sequence in no certain order
public class RelationFactsDispatcherDecorator : IDomainEventsDispatcher
{
    readonly IDomainEventsDispatcher _inner;
    readonly RelationFactsMap _map;
    readonly IOutboxRepository _outboxRepository;
    readonly IOutboxMessagesTypeMapper _typeMapper;
    readonly DbContext _context;

    readonly List<RelationFact> _facts = [];
    OutboxMessage? _message;

    public RelationFactsDispatcherDecorator(IDomainEventsDispatcher inner, RelationFactsMap map, IOutboxRepository outboxRepository, IOutboxMessagesTypeMapper typeMapper, DbContext context)
    {
        _inner = inner;
        _map = map;
        _outboxRepository = outboxRepository;
        _typeMapper = typeMapper;
        _context = context;
    }

    public async Task DispatchAsync<TDomainEvent>(TDomainEvent domainEvent) where TDomainEvent : IDomainEvent
    {
        await _inner.DispatchAsync(domainEvent);

        if (!_map.TryGetFacts(domainEvent, out var facts))
            return;

        // the message of an earlier commit in this scope is already stored
        if (_message == null || _context.Entry(_message).State != EntityState.Added)
        {
            _facts.Clear();
            _message = new OutboxMessage(Guid.NewGuid(), domainEvent.OccurredOn, _typeMapper.GetTypeNameForMessageWithType(typeof(RelationFactsNotification)), "");
            await _outboxRepository.AddAsync(_message, CancellationToken.None);
        }

        _facts.AddRange(facts);
        _message.SetContent(JsonSerializer.Serialize(new RelationFactsNotification(_message.Id, _facts)));
    }
}
