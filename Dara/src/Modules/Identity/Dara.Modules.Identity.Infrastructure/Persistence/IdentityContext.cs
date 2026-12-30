using Dara.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Modules.Identity.Domain.Clients;
using Dara.Modules.Identity.Domain.PanelSignIns;
using Dara.Modules.Identity.Domain.UserSessions;
using Dara.Modules.Identity.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Identity.Infrastructure.Persistence;

public class IdentityContext : ModuleContextBase
{
    public DbSet<User> Users { get; set; }
    public DbSet<Client> Clients { get; set; }
    public DbSet<UserSession> UserSessions { get; set; }
    public DbSet<PanelSignIn> PanelSignIns { get; set; }

    public IdentityContext(DbContextOptions options) : base(options)
    {

    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(IdentityContext).Assembly);

        base.OnModelCreating(modelBuilder);
    }
}
