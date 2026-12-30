using Dara.BuildingBlocks.Infrastructure.Messaging.Queue;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Dara.BuildingBlocks.UnitTests.DataAccess;

// a database that takes everything but the error of a failed message, when the test says so
public class FailingRecordsInterceptor(Probe probe) : SaveChangesInterceptor
{
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        var failures = eventData.Context!.ChangeTracker.Entries<RetryableMessage>()
            .Any(e => e.State == EntityState.Modified && e.Property(m => m.Attempts).IsModified);
        if (failures && probe.FailureRecordsLost)
            throw new DbUpdateException("the failure was not recorded");

        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }
}
