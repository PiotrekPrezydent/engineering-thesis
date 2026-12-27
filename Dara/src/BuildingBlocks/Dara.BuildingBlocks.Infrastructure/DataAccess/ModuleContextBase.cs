using Dara.BuildingBlocks.Application.DataAccess;
using Dara.BuildingBlocks.Domain.Entities;
using Dara.BuildingBlocks.Infrastructure.DataAccess.Entities;
using Dara.BuildingBlocks.Infrastructure.Messaging.Inbox;
using Dara.BuildingBlocks.Infrastructure.Messaging.Outbox;
using Dara.BuildingBlocks.Infrastructure.Messaging.InternalCommands;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Internal;

namespace Dara.BuildingBlocks.Infrastructure.DataAccess;

public class ModuleContextBase : DbContext, IReadModel
{
    public DbSet<InboxMessage> InboxMessages { get; set; }
    public DbSet<OutboxMessage> OutboxMessages { get; set; }
    public DbSet<InternalCommand> InternalCommands { get; set; }

    public ModuleContextBase(DbContextOptions options) : base(options)
    {
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);

        var name = GetType().Assembly.GetName().Name!;
        var dotIndex = name.LastIndexOf('.');
        var domainAssembly = AppDomain.CurrentDomain.Load(name.Substring(0, dotIndex+1)+"Domain");

        var typedIdTypes = domainAssembly.GetTypes()
            .Where(t => t.IsSubclassOf(typeof(BaseEntityId)) && !t.IsAbstract);
        foreach (var type in typedIdTypes)
        {
            var converterType = typeof(StronglyTypedIdConverter<>).MakeGenericType(type);
            configurationBuilder.Properties(type).HaveConversion(converterType);
        }

        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfiguration(new InboxMessageEntityTypeConfiguration());
        modelBuilder.ApplyConfiguration(new OutboxMessageEntityTypeConfiguration());
        modelBuilder.ApplyConfiguration(new InternalCommandEntityTypeConfiguration());

        if (Database.IsInMemory())
            modelBuilder.Entity<OutboxMessage>().Property(m => m.Sequence).HasValueGenerator<InMemorySequenceGenerator>();

        base.OnModelCreating(modelBuilder);
    }

    public IQueryable<TEntity> Query<TEntity>() where TEntity : class
    {
        return Set<TEntity>().AsNoTracking();
    }
}
