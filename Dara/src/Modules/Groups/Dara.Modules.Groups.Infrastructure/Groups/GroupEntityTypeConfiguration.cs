using Dara.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.Modules.Groups.Domain.Groups;
using Dara.Modules.Groups.Domain.Members;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dara.Modules.Groups.Infrastructure.Groups;

public class GroupEntityTypeConfiguration : IEntityTypeConfiguration<Group>
{
    
    public void Configure(EntityTypeBuilder<Group> builder)
    {
        builder.ToTable(Group.DbTableName);
        
        builder.HasKey(g => g.Id);

        //builder.Property(x => x.Id).HasConversion(id => id.Value, v => new GroupId(v));
        //builder.Property(x => x.CreatorId).HasConversion(id => id.Value, v => new MemberId(v));
        
        builder.HasMany(x => x.Members)
            .WithOne(m => m.Group)
            .HasForeignKey(m => m.GroupId)
            .OnDelete(DeleteBehavior.Cascade);
        
        builder.Navigation(x => x.Members).UsePropertyAccessMode(PropertyAccessMode.Field);
        
        // the creator is a member of the group: a required key to its membership made a cycle a relational database cannot
        // insert (group -> membership -> group), so CreatorId is a plain column (TASK-ENG-061, DATA-05)
        builder.Ignore(x => x.Creator);
    }
}