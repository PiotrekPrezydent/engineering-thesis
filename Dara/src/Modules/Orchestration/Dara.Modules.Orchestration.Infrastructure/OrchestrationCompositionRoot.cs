using Dara.BuildingBlocks.Infrastructure.AccessControl;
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
using Dara.Modules.Orchestration.Application.AgentRuns.ExecutePlan;
using Dara.Modules.Orchestration.Application.AgentRuns.GenerateExecutionPlan;
using Dara.Modules.Orchestration.Application.Presence;
using Dara.Modules.Orchestration.Infrastructure.Presence;
using Dara.Modules.Orchestration.Infrastructure.AgentRuns.Generation;
using Microsoft.Extensions.DependencyInjection;

namespace Dara.Modules.Orchestration.Infrastructure;

public class OrchestrationCompositionRoot : ModuleCompositionRootBase
{
    private readonly IReadOnlyList<IChatClientProvider> _chatClientProviders;
    private readonly ExecutionPlanGeneratorOptions _generatorOptions;

    // the host gives the presence of its hub; without it every participant counts as online
    public IParticipantPresence ParticipantPresence { get; init; } = new EveryParticipantOnline();

    // the host sends steps over its hub; without it no client gets a step and every step times out
    public IPlanStepDispatcher PlanStepDispatcher { get; init; } = new NoConnectionPlanStepDispatcher();

    public OrchestrationCompositionRoot() : this([new GoogleChatClientProvider()], new ExecutionPlanGeneratorOptions())
    {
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
        services.AddSingleton(_generatorOptions);
        foreach (var provider in _chatClientProviders)
            services.AddSingleton(provider);

        services.AddScoped<IExecutionPlanGenerator, ExecutionPlanGenerator>();
        services.AddSingleton(ParticipantPresence);
        services.AddSingleton(PlanStepDispatcher);
    }

    // a group holds runs, a run its plan, a plan its function calls (parent): whoever reads the group reads them all; the
    // author of a run decides its plan; a call runs a tool of a participant, whose client executes it and reports the
    // result; a tool comes from an installation of Plugins, whose client reads and uses it
    protected override void ConfigureAccessControl(AccessControlOptions options)
    {
        options.AddResourcePolicy<AgentRunResource, AgentRunRelation, AgentRunPermission>(run =>
        {
            run.Relation(AgentRunRelation.Author).Of(IdentityAccess.Client)
                .Grants(AgentRunPermission.Read, AgentRunPermission.DecidePlan)
                .EstablishedOn<AgentRunStartedDomainEvent>(e => (e.AgentRunId.Value, e.AuthorId.Value));
            run.Relation(AgentRunRelation.Parent).Of(GroupsAccess.Group)
                .Passes(GroupsAccess.GroupRead).As(AgentRunPermission.Read)
                .EstablishedOn<AgentRunStartedDomainEvent>(e => (e.AgentRunId.Value, e.GroupId.Value));
        });

        options.AddResourcePolicy<ExecutionPlanResource, ExecutionPlanRelation, ExecutionPlanPermission>(plan =>
        {
            plan.Relation(ExecutionPlanRelation.Parent).Of<AgentRunResource>()
                .Passes(AgentRunPermission.Read).As(ExecutionPlanPermission.Read)
                .Passes(AgentRunPermission.DecidePlan).As(ExecutionPlanPermission.Approve)
                .EstablishedOn<ExecutionPlanCreatedDomainEvent>(e => (e.PlanId.Value, e.AgentRunId.Value));
        });

        options.AddResourcePolicy<FunctionCallResource, FunctionCallRelation, FunctionCallPermission>(call =>
        {
            call.Relation(FunctionCallRelation.Parent).Of<ExecutionPlanResource>()
                .Passes(ExecutionPlanPermission.Read).As(FunctionCallPermission.Read)
                .EstablishedOnEach<ExecutionPlanCreatedDomainEvent>(e => e.Steps.Select(s => (s.StepId.Value, e.PlanId.Value)));
            call.Relation(FunctionCallRelation.Tool).Of<ParticipantToolResource>()
                .Passes(ParticipantToolPermission.Execute).As(FunctionCallPermission.Read, FunctionCallPermission.ReportResult)
                .EstablishedOnEach<ExecutionPlanCreatedDomainEvent>(e => e.Steps.Select(s => (s.StepId.Value, s.ToolId.Value)));
        });

        options.AddResourcePolicy<ParticipantToolResource, ParticipantToolRelation, ParticipantToolPermission>(tool =>
        {
            tool.Relation(ParticipantToolRelation.Executor).Of(IdentityAccess.Client)
                .Grants(ParticipantToolPermission.Read, ParticipantToolPermission.Execute)
                .EstablishedOnEach<ParticipantToolsChangedDomainEvent>(e => e.Added.Select(t => (t.Value, e.ParticipantId.Value)));
            tool.Relation(ParticipantToolRelation.Parent).Of(PluginsAccess.PluginInstallation)
                .Passes(PluginsAccess.InstallationRead).As(ParticipantToolPermission.Read)
                .Passes(PluginsAccess.InstallationConfigure).As(ParticipantToolPermission.Use)
                .EstablishedOnEach<ParticipantToolsChangedDomainEvent>(e => e.Added.Select(t => (t.Value, e.InstallationId.Value)));

            tool.RemovedOnEach<ParticipantToolsChangedDomainEvent>(e => e.Removed.Select(t => t.Value));
        });
    }
}