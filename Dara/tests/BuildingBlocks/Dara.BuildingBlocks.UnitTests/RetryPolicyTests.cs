using Dara.BuildingBlocks.Application.Exceptions;
using Dara.BuildingBlocks.Domain.Exceptions;
using Dara.BuildingBlocks.Infrastructure.Messaging.InternalCommands;
using Dara.BuildingBlocks.Infrastructure.Messaging.Queue;
using static Dara.Testing.TestTime;

namespace Dara.BuildingBlocks.UnitTests;

public class RetryPolicyTests
{
    private static readonly RetryPolicy Policy = new(TimeSpan.FromSeconds(1), TimeSpan.FromMinutes(5));

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(3, 4)]
    [InlineData(9, 256)]
    public void DelayDoublesAfterEveryFailure(int failedAttempts, int expectedSeconds)
    {
        Assert.Equal(TimeSpan.FromSeconds(expectedSeconds), Policy.GetDelay(failedAttempts));
    }

    [Theory]
    [InlineData(10)]
    [InlineData(1000)]
    [InlineData(int.MaxValue)]
    public void DelayStopsAtTheMaximum(int failedAttempts)
    {
        Assert.Equal(TimeSpan.FromMinutes(5), Policy.GetDelay(failedAttempts));
    }

    [Fact]
    public void FailureCountsTheAttemptKeepsTheErrorAndMovesTheNextAttempt()
    {
        var command = NewCommand();

        command.RecordFailure(new InvalidOperationException("first"), Now, Policy);
        command.RecordFailure(new InvalidOperationException(new string('x', 5000)), Now, Policy);

        Assert.Equal(2, command.Attempts);
        Assert.Equal(Now + TimeSpan.FromSeconds(2), command.NextAttemptAt);
        Assert.StartsWith("System.InvalidOperationException: xxx", command.LastError);
        Assert.Equal(RetryableMessage.MaxErrorLength, command.LastError!.Length);
        Assert.Null(command.ProcessedDate);
    }

    [Fact]
    public void NewMessageIsReadyAtOnce()
    {
        var command = NewCommand();

        Assert.Equal(Now, command.NextAttemptAt);
        Assert.Equal(0, command.Attempts);
    }

    // what gives the same answer on every attempt is given up at once, a lost race or a server that is down may pass
    public static TheoryData<string, Exception, bool> Failures => new()
    {
        { "broken rule", new BusinessRuleValidationException(new BrokenRule()), true },
        { "missing entity", new EntityNotFoundException("Group", 1), true },
        { "permanent failure", new PermanentFailureException("no use"), true },
        { "lost race", new ConcurrencyConflictException(new Exception()), false },
        { "taken name", new UniqueConstraintViolationException("IX_Name", new Exception()), false },
        { "server down", new HttpRequestException("refused"), false },
        { "two permanent failures", new AggregateException(new PermanentFailureException("one"), new EntityNotFoundException("Group", 1)), true },
        { "one of two may pass", new AggregateException(new PermanentFailureException("one"), new HttpRequestException("refused")), false },
    };

    [Theory]
    [MemberData(nameof(Failures), DisableDiscoveryEnumeration = true)]
    public void OnlyAFailureThatMayPassIsTriedAgain(string failure, Exception error, bool givenUp)
    {
        var command = NewCommand();

        command.RecordFailure(error, Now, Policy);

        Assert.True(givenUp == (command.ParkedAt == Now), failure);
        Assert.Equal(givenUp ? Now : Now.AddSeconds(1), command.NextAttemptAt);
    }

    [Fact]
    public void MessageIsGivenUpAfterTheLastAttempt()
    {
        var policy = new RetryPolicy(TimeSpan.FromSeconds(1), TimeSpan.FromMinutes(5), 2);
        var command = NewCommand();

        command.RecordFailure(new HttpRequestException("first"), Now, policy);
        Assert.Null(command.ParkedAt);

        command.RecordFailure(new HttpRequestException("second"), Now, policy);
        Assert.Equal(Now, command.ParkedAt);
    }

    [Fact]
    public void MessagePutBackHasAllItsAttemptsAgainAndKeepsTheError()
    {
        var policy = new RetryPolicy(TimeSpan.FromSeconds(1), TimeSpan.FromMinutes(5), 2);
        var command = NewCommand();
        command.RecordFailure(new PermanentFailureException("why it was given up"), Now, policy);

        command.Unpark(Now.AddHours(1));

        Assert.Equal((null, Now.AddHours(1), 0), (command.ParkedAt, command.NextAttemptAt, command.Attempts));
        Assert.Contains("why it was given up", command.LastError);
        command.RecordFailure(new HttpRequestException("refused"), Now.AddHours(1), policy);
        Assert.Null(command.ParkedAt);
    }

    [Theory]
    [InlineData(-1, 1, 1)]
    [InlineData(2, 1, 1)]
    [InlineData(1, 1, 0)]
    public void ImpossiblePolicyIsRefused(int baseSeconds, int maxSeconds, int attempts)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new RetryPolicy(TimeSpan.FromSeconds(baseSeconds), TimeSpan.FromSeconds(maxSeconds), attempts));
    }

    private static InternalCommand NewCommand() => new(Guid.NewGuid(), Now, Now, "Type", "{}", null, null, null);

    private class BrokenRule : IBusinessRule
    {
        public string Message => "broken";
        public bool IsBroken() => true;
    }
}
