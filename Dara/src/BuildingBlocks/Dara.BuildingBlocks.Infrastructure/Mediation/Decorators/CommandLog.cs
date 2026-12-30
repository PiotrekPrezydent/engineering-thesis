using System.Diagnostics;
using Dara.BuildingBlocks.Domain.Exceptions;
using Microsoft.Extensions.Logging;

namespace Dara.BuildingBlocks.Infrastructure.Mediation.Decorators;

// one line about every command: its name, its time and why it was refused or failed; never its values, which may be secret
internal static class CommandLog
{
    public static async Task<TResult> RunAsync<TCommand, TResult>(ILogger logger, Func<Task<TResult>> handle)
    {
        var name = typeof(TCommand).Name;
        // a hub call has no activity of its own, the messages of the command need one
        using var activity = Activity.Current is null ? new Activity(name).Start() : null;
        var startedAt = Stopwatch.GetTimestamp();

        try
        {
            var result = await handle();
            logger.LogInformation("{Command} done in {Milliseconds} ms", name, Elapsed(startedAt));
            return result;
        }
        catch (Exception ex) when (ex is BusinessRuleValidationException or EntityNotFoundException)
        {
            logger.LogInformation("{Command} refused in {Milliseconds} ms: {Reason}", name, Elapsed(startedAt), ex.Message);
            throw;
        }
        catch (Exception ex)
        {
            // the caller logs the whole exception
            logger.LogWarning("{Command} failed in {Milliseconds} ms: {Error}", name, Elapsed(startedAt), ex.GetType().Name);
            throw;
        }
    }

    private static long Elapsed(long startedAt) => (long)Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds;
}
