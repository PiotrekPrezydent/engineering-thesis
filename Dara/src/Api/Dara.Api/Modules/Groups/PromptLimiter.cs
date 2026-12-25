using System.Threading.RateLimiting;
using Dara.Api.Extensions;

namespace Dara.Api.Modules.Groups;

// counts the prompts of an account, all its clients together; in the memory of this process, a restart starts from zero
public sealed class PromptLimiter : IDisposable
{
    private readonly PartitionedRateLimiter<Guid> _limiter;

    public PromptLimiter(int permitsPerMinute)
    {
        _limiter = PartitionedRateLimiter.Create<Guid, Guid>(userId =>
            RateLimitPartition.GetFixedWindowLimiter(userId, _ => RateLimitExtensions.PerMinute(permitsPerMinute)));
    }

    public RateLimitLease Attempt(Guid userId)
    {
        return _limiter.AttemptAcquire(userId);
    }

    public void Dispose()
    {
        _limiter.Dispose();
    }
}
