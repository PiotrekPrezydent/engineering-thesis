using Dara.BuildingBlocks.Infrastructure.Common.Visitors;
using Dara.BuildingBlocks.Infrastructure.Configuration.References;
using Dara.BuildingBlocks.Infrastructure.Processing.Commands;
using Microsoft.Extensions.DependencyInjection;

namespace Dara.BuildingBlocks.Infrastructure.Configuration.Processing;

public class ModuleProcessingVisitor : IVisitor<ModuleProcessingConfiguration>
{
    private readonly ModuleReferencesConfiguration _referencesConfiguration;
    private readonly IServiceCollection _serviceCollection;

    public ModuleProcessingVisitor(ModuleReferencesConfiguration referencesConfiguration, IServiceCollection serviceCollection)
    {
        _referencesConfiguration = referencesConfiguration;
        _serviceCollection = serviceCollection;
    }

    public void Visit(ModuleProcessingConfiguration instance)
    {
        _serviceCollection.AddScoped(typeof(ICommandExecutor),  instance.CommandExecutor.Value);
    }
}
