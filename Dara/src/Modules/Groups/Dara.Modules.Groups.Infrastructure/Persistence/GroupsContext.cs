using Dara.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Modules.Groups.Domain.AgentOwners;
using Dara.Modules.Groups.Domain.AgentRuns;
using Dara.Modules.Groups.Domain.GroupMessages;
using Dara.Modules.Groups.Domain.Groups;
using Dara.Modules.Groups.Domain.Members;
using Dara.Modules.Groups.Domain.MemberToolCalls;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Groups.Infrastructure.Persistence;

// one database of the module, every aggregate of groups and of their runs
public class GroupsContext : ModuleContextBase
{
    public DbSet<AgentOwner> AgentOwners { get; set; }

    public DbSet<Group> Groups { get; set; }

    public DbSet<Member> Members { get; set; }

    public DbSet<GroupMessage> GroupMessages { get; set; }

    public DbSet<AgentRun> AgentRuns { get; set; }

    public DbSet<MemberToolCall> MemberToolCalls { get; set; }

    public GroupsContext(DbContextOptions options) : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(GroupsContext).Assembly);

        base.OnModelCreating(modelBuilder);
    }
}
