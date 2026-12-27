using Dara.BuildingBlocks.Infrastructure.Common.Types;
using Dara.BuildingBlocks.Infrastructure.Common.Visitors;
using Dara.BuildingBlocks.Application.DataAccess;
using Dara.BuildingBlocks.Infrastructure.DataAccess;
using Dara.Analyzers.Attributes;
using Microsoft.EntityFrameworkCore;

namespace Dara.BuildingBlocks.Infrastructure.Configuration.DataAccess;

[GenerateBuilder]
public partial class ModuleDataAccessConfiguration : IVisitable<ModuleDataAccessConfiguration>
{
    [ObsoleteMethodOnRepeatedType(typeof(DbContext))]
    public ITypeKey<DbContext> ModuleContext { get; set; }
    
    [ObsoleteMethodOnRepeatedType(typeof(IReadModel))]
    public ITypeKey<IReadModel> ReadModel { get; set; }
    
    [ObsoleteMethodOnRepeatedType(typeof(IUnitOfWork))]
    public ITypeKey<IUnitOfWork> UnitOfWork { get; set; }
    
    public void Accept(IVisitor<ModuleDataAccessConfiguration> visitor)
    {
        visitor.Visit(this);
    }
}