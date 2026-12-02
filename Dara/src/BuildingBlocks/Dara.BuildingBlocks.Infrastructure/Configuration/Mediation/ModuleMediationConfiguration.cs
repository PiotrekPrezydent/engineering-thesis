using Dara.BuildingBlocks.Infrastructure.Common.Types;
using Dara.BuildingBlocks.Infrastructure.Common.Visitors;
using Dara.BuildingBlocks.Infrastructure.Mediation.HandlerResolving;
using Dara.Analyzers.Attributes;

namespace Dara.BuildingBlocks.Infrastructure.Configuration.Mediation;

[GenerateBuilder]
public partial class ModuleMediationConfiguration : IVisitable<ModuleMediationConfiguration>
{
    public IReadOnlyList<Type> MediationOpenTypes { get; set; }
    
    public IReadOnlyList<Type> TypeWiseDecorators { get; set; }
    
    [ObsoleteMethodOnRepeatedType(typeof(IHandlersResolver))]
    public ITypeKey<IHandlersResolver> HandlersResolver { get; set; }

    public void Accept(IVisitor<ModuleMediationConfiguration> visitor)
    {
        visitor.Visit(this);
    }
}