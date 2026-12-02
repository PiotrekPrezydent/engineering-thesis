using Dara.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Modules.Groups.Domain.GroupMessages;
using Dara.Modules.Groups.Domain.Groups;
using Dara.Modules.Groups.Domain.Members;
using Dara.Modules.Groups.Infrastructure.Groups;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Groups.Infrastructure;

public class GroupsContext : ModuleContextBase
{
    public DbSet<Group> Groups { get; set; }
    public DbSet<GroupMessage>  GroupMessages { get; set; }
    
    public DbSet<Member> Members { get; set; }
    
    public GroupsContext(DbContextOptions options) : base(options)
    {
    }
    
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(GroupsContext).Assembly);
        
        base.OnModelCreating(modelBuilder);
    }
}