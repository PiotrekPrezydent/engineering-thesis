using Dara.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.Modules.Orchestration.Domain.AgentRuns.Events;
using Dara.Modules.Orchestration.Domain.Participants.Events;
using Dara.BuildingBlocks.Infrastructure.Configuration;
using Dara.BuildingBlocks.Infrastructure.Configuration.DataAccess;
using Dara.BuildingBlocks.Infrastructure.Configuration.Mediation;
using Dara.BuildingBlocks.Infrastructure.Configuration.Messaging;
using Dara.BuildingBlocks.Infrastructure.Configuration.Processing;
using Dara.BuildingBlocks.Infrastructure.Configuration.References;
using Dara.Modules.Orchestration.Application;
using Dara.Modules.Groups.Integration;
using Dara.Modules.Identity.Integration;
using Dara.Modules.Plugins.Integration;
using Dara.Modules.Orchestration.Application.AgentRuns.GenerateExecutionPlan;
using Dara.Modules.Orchestration.Infrastructure.AgentRuns.Generation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Dara.Modules.Orchestration.Infrastructure;

public class OrchestrationCompositionRoot : ModuleCompositionRootBase
{
    private readonly IReadOnlyList<IChatClientProvider> _chatClientProviders;
    private readonly ExecutionPlanGeneratorOptions? _generatorOptions;

    // the providers this module supports; the limits of plan generation come from Modules:Orchestration:PlanGenerator
    public OrchestrationCompositionRoot()
    {
        _chatClientProviders = SupportedChatClientProviders.All;
    }

    // tests give a scripted provider, so no test calls the api of a model provider
    public OrchestrationCompositionRoot(IReadOnlyList<IChatClientProvider> chatClientProviders, ExecutionPlanGeneratorOptions generatorOptions)
    {
        _chatClientProviders = chatClientProviders;
        _generatorOptions = generatorOptions;
    }

    protected override void ConfigureReferences(ModuleReferencesConfiguration.ModuleReferencesConfigurationBuilder builder)
    {
        builder
            .WithApplicationAssembly(IOrchestrationModule.ContainingAssembly)
            .WithInfrastructureAssembly(OrchestrationModule.ContainingAssembly)
            .WithDeclaredModuleInterface(IOrchestrationModule.AsTypeKey)
            .WithCompositionRoot(this);
    }

    protected override void ConfigureDataAccess(ModuleDataAccessConfiguration.ModuleDataAccessConfigurationBuilder builder)
    {
        AddStandardDataAccess<OrchestrationContext>(builder);
    }

    protected override void ConfigureMediation(ModuleMediationConfiguration.ModuleMediationConfigurationBuilder builder)
    {
        AddStandardMediation(builder);
    }

    protected override void ConfigureProcessing(ModuleProcessingConfiguration.ModuleProcessingConfigurationBuilder builder)
    {
        AddStandardProcessing(builder);
    }

    protected override void ConfigureMessaging(ModuleMessagingConfiguration.ModuleMessagingConfigurationBuilder builder)
    {
        AddStandardMessaging<OrchestrationContext>(builder);
    }

    protected override void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton(_generatorOptions ?? ModuleSection.GetSection("PlanGenerator").Get<ExecutionPlanGeneratorOptions>() ?? new ExecutionPlanGeneratorOptions());
        foreach (var provider in _chatClientProviders)
            services.AddSingleton(provider);

        services.AddScoped<IExecutionPlanGenerator, ExecutionPlanGenerator>();
    }
}