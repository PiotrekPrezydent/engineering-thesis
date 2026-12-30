using Dara.BuildingBlocks.Infrastructure.Configuration.Messaging;
using Dara.BuildingBlocks.Infrastructure.Messaging.Queue;
using Dara.BuildingBlocks.Infrastructure.Messaging.Retention;
using Microsoft.Extensions.Configuration;

namespace Dara.BuildingBlocks.UnitTests.Messaging;

public class ModuleMessagingOptionsTests
{
    private static readonly ModuleMessagingOptions Before = new()
    {
        BatchSize = 7,
        IdleTimeout = TimeSpan.FromSeconds(7),
        Retry = new RetryPolicy(TimeSpan.FromSeconds(7), TimeSpan.FromMinutes(7), 7),
        Retention = new RetentionPolicy(TimeSpan.FromDays(7), TimeSpan.FromDays(77), TimeSpan.FromHours(7)),
        InternalCommandsParallelism = 7,
        InternalCommandsLookahead = 77,
        ConcurrencyLimits = new Dictionary<string, int> { ["models"] = 7 }
    };

    [Fact]
    public void EverySettingOfTheSectionReplacesTheValueFromBefore()
    {
        var options = Before.OverriddenBy(Section(
            ("BatchSize", "5"), ("IdleTimeout", "00:00:05"), ("InternalCommandsParallelism", "3"), ("InternalCommandsLookahead", "50"),
            ("Retry:BaseDelay", "00:00:02"), ("Retry:MaxDelay", "00:00:20"), ("Retry:MaxAttempts", "4"),
            ("Retention:Processed", "1.00:00:00"), ("Retention:Inbox", "2.00:00:00"), ("Retention:Interval", "00:30:00"),
            ("ConcurrencyLimits:models", "1")));

        Assert.Equal(5, options.BatchSize);
        Assert.Equal(TimeSpan.FromSeconds(5), options.IdleTimeout);
        Assert.Equal(3, options.InternalCommandsParallelism);
        Assert.Equal(50, options.InternalCommandsLookahead);
        Assert.Equal(new RetryPolicy(TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(20), 4), options.Retry);
        Assert.Equal(new RetentionPolicy(TimeSpan.FromDays(1), TimeSpan.FromDays(2), TimeSpan.FromMinutes(30)), options.Retention);
        Assert.Equal([new("models", 1)], options.ConcurrencyLimits);
    }

    [Fact]
    public void EmptySectionChangesNothing()
    {
        Assert.Equal(Before, Before.OverriddenBy(Section()));
    }

    // half of a policy would be joined with values it was not chosen with
    [Fact]
    public void IncompletePolicyKeepsTheWholePolicyFromBefore()
    {
        var options = Before.OverriddenBy(Section(
            ("Retry:BaseDelay", "00:00:02"), ("Retry:MaxAttempts", "4"), ("Retention:Processed", "1.00:00:00"), ("Retention:Inbox", "2.00:00:00")));

        Assert.Equal(Before, options);
    }

    [Fact]
    public void RetryWithoutItsLimitGetsTheDefaultOne()
    {
        var options = Before.OverriddenBy(Section(("Retry:BaseDelay", "00:00:02"), ("Retry:MaxDelay", "00:00:20")));

        Assert.Equal(RetryPolicy.DefaultMaxAttempts, options.Retry.MaxAttempts);
    }

    private static IConfiguration Section(params (string Key, string Value)[] settings)
    {
        return new ConfigurationBuilder()
            .AddInMemoryCollection(settings.Select(s => KeyValuePair.Create<string, string?>(s.Key, s.Value)))
            .Build();
    }
}
