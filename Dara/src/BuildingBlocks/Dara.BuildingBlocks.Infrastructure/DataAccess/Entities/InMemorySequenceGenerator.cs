using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.ValueGeneration;

namespace Dara.BuildingBlocks.Infrastructure.DataAccess.Entities;

// stands in for an identity column: the in-memory provider gives values only to keys
public class InMemorySequenceGenerator : ValueGenerator<long>
{
    static long _last;

    public override bool GeneratesTemporaryValues => false;

    public override long Next(EntityEntry entry) => Interlocked.Increment(ref _last);
}
