using Dara.BuildingBlocks.Infrastructure.DataAccess.Entities;
using Dara.BuildingBlocks.Infrastructure.Messaging.Inbox;
using Dara.BuildingBlocks.Infrastructure.Messaging.Outbox;
using Dara.BuildingBlocks.Infrastructure.Messaging.InternalCommands;
using Microsoft.EntityFrameworkCore;

namespace Dara.BuildingBlocks.UnitTests.DataAccess;

public class TestDbContext : DbContext
{
    public DbSet<Effect> Effects { get; set; }
    public DbSet<TestAggregate> Aggregates { get; set; }
    public DbSet<InternalCommand> InternalCommands { get; set; }
    public DbSet<OutboxMessage> OutboxMessages { get; set; }
    public DbSet<InboxMessage> InboxMessages { get; set; }

    public TestDbContext(DbContextOptions<TestDbContext> options) : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfiguration(new InternalCommandEntityTypeConfiguration());
        modelBuilder.ApplyConfiguration(new OutboxMessageEntityTypeConfiguration());
        modelBuilder.Entity<OutboxMessage>().Property(m => m.Sequence).HasValueGenerator<InMemorySequenceGenerator>();
        modelBuilder.ApplyConfiguration(new InboxMessageEntityTypeConfiguration());
        modelBuilder.Entity<Effect>().HasKey(e => e.Id);
        modelBuilder.Entity<TestAggregate>().HasKey(a => a.Id);
    }
}
