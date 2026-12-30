using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.BuildingBlocks.Integration;
using Dara.BuildingBlocks.UnitTests.Messages;

namespace Dara.BuildingBlocks.UnitTests.Messaging;

public class EventBusTests
{
    private static readonly TestIntegrationEvent Event = new(Guid.NewGuid(), DateTime.UtcNow, "event");

    private readonly InMemoryEventBus _bus = new();

    [Fact]
    public async Task FailingSubscriberDoesNotCutOffTheNextOnes()
    {
        var received = new Recorder();
        _bus.Subscribe(new Failing("first"));
        _bus.Subscribe(received);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => _bus.PublishAsync(Event));

        Assert.Equal("first failed", error.Message);
        Assert.Equal(["event"], received.Names);
    }

    [Fact]
    public async Task PublisherLearnsOfEveryFailedSubscriber()
    {
        _bus.Subscribe(new Failing("first"));
        _bus.Subscribe(new Failing("second"));

        var error = await Assert.ThrowsAsync<AggregateException>(() => _bus.PublishAsync(Event));

        Assert.Equal(["first failed", "second failed"], error.InnerExceptions.Select(e => e.Message));
    }

    [Fact]
    public async Task EventNobodyWaitsForIsNoError()
    {
        await _bus.PublishAsync(Event);
    }

    private class Failing(string name) : IIntegrationEventHandler<TestIntegrationEvent>
    {
        public Task HandleAsync(TestIntegrationEvent integrationEvent) => throw new InvalidOperationException($"{name} failed");
    }

    private class Recorder : IIntegrationEventHandler<TestIntegrationEvent>
    {
        public List<string> Names { get; } = [];

        public Task HandleAsync(TestIntegrationEvent integrationEvent)
        {
            Names.Add(integrationEvent.Name);
            return Task.CompletedTask;
        }
    }
}
