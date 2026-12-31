using Dara.BuildingBlocks.Infrastructure.Messaging.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.ValueGeneration;

namespace Dara.Testing;

// the database of a module in a test that needs no SQL Server. It has no transactions and checks no unique index, the tests of
// the database do that on a real one
public static class InMemoryDatabase
{
    // a unique name, because the process shares the databases of one name
    public static Action<DbContextOptionsBuilder> Create()
    {
        var name = Guid.NewGuid().ToString("N");
        return options => options.UseInMemoryDatabase(name).ReplaceService<IModelCustomizer, OutboxSequence>();
    }

    // the provider gives values only to keys, the outbox also needs them in the column that keeps its order
    private sealed class OutboxSequence(ModelCustomizerDependencies dependencies) : ModelCustomizer(dependencies)
    {
        public override void Customize(ModelBuilder modelBuilder, DbContext context)
        {
            base.Customize(modelBuilder, context);
            modelBuilder.Entity<OutboxMessage>().Property(m => m.Sequence).HasValueGenerator<NextNumber>();
        }
    }

    private sealed class NextNumber : ValueGenerator<long>
    {
        private static long _last;

        public override bool GeneratesTemporaryValues => false;

        public override long Next(EntityEntry entry) => Interlocked.Increment(ref _last);
    }
}
