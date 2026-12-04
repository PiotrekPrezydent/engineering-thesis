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

    // the canvas of the owner (ADR-0035): a group creates runs, a run creates its plan, a function call is a step of a
    // plan and runs a tool of a participant, a tool comes from an installation of Plugins and its client executes it
    protected override void ConfigureAccessControl(AccessControlOptions options)
    {
        options.AddResourcePolicy<AgentRunResource, AgentRunRelation, AgentRunPermission>(run =>
        {
            run.Relation(AgentRunRelation.Author).From(OrchestrationAccessControl.IdentityClient).Through(OrchestrationAccessControl.ClientActor)
                .Grants(AgentRunPermission.DecidePlan)
                .Includes(AgentRunRelation.Viewer)
                .EstablishedOn<AgentRunStartedDomainEvent>(e => (e.AgentRunId.Value, e.AuthorId.Value));
            run.Relation(AgentRunRelation.Viewer).Grants(AgentRunPermission.Read);
            run.Relation(AgentRunRelation.Creator).From(OrchestrationAccessControl.GroupsGroup)
                .Through(OrchestrationAccessControl.GroupReader, AgentRunRelation.Viewer)
                .EstablishedOn<AgentRunStartedDomainEvent>(e => (e.AgentRunId.Value, e.GroupId.Value));
        });

        options.AddResourcePolicy<ExecutionPlanResource, ExecutionPlanRelation, ExecutionPlanPermission>(plan =>
        {
            plan.Relation(ExecutionPlanRelation.Approver).Grants(ExecutionPlanPermission.Approve).Includes(ExecutionPlanRelation.Viewer);
            plan.Relation(ExecutionPlanRelation.Viewer).Grants(ExecutionPlanPermission.Read);
            plan.Relation(ExecutionPlanRelation.Creator)
                .Through(AgentRunRelation.Author, ExecutionPlanRelation.Approver)
                .Through(AgentRunRelation.Viewer, ExecutionPlanRelation.Viewer)
                .EstablishedOn<ExecutionPlanCreatedDomainEvent>(e => (e.PlanId.Value, e.AgentRunId.Value));
        });

        options.AddResourcePolicy<FunctionCallResource, FunctionCallRelation, FunctionCallPermission>(call =>
        {
            call.Relation(FunctionCallRelation.Executor).Grants(FunctionCallPermission.ReportResult).Includes(FunctionCallRelation.Viewer);
            call.Relation(FunctionCallRelation.Viewer).Grants(FunctionCallPermission.Read);
            call.Relation(FunctionCallRelation.Parent)
                .Through(ExecutionPlanRelation.Viewer, FunctionCallRelation.Viewer)
                .EstablishedOnEach<ExecutionPlanCreatedDomainEvent>(e => e.Steps.Select(s => (s.StepId.Value, e.PlanId.Value)));
            call.Relation(FunctionCallRelation.Tool)
                .Through(ParticipantToolRelation.Executor, FunctionCallRelation.Executor)
                .EstablishedOnEach<ExecutionPlanCreatedDomainEvent>(e => e.Steps.Select(s => (s.StepId.Value, s.ToolId.Value)));
        });

        options.AddResourcePolicy<ParticipantToolResource, ParticipantToolRelation, ParticipantToolPermission>(tool =>
        {
            tool.Relation(ParticipantToolRelation.Owner).From(OrchestrationAccessControl.IdentityClient).Through(OrchestrationAccessControl.ClientActor)
                .Manageable()
                .Grants(ParticipantToolPermission.ManageAccess)
                .Includes(ParticipantToolRelation.Authorized)
                .Manages(ParticipantToolRelation.Owner, ParticipantToolRelation.Authorized, ParticipantToolRelation.Viewer);
            tool.Relation(ParticipantToolRelation.Authorized).From(OrchestrationAccessControl.IdentityClient).Through(OrchestrationAccessControl.ClientActor)
                .Manageable()
                .Grants(ParticipantToolPermission.Use)
                .Includes(ParticipantToolRelation.Viewer);
            tool.Relation(ParticipantToolRelation.Viewer).From(OrchestrationAccessControl.IdentityClient).Through(OrchestrationAccessControl.ClientActor)
                .Manageable()
                .Grants(ParticipantToolPermission.Read);

            // only the client itself runs its tools, not the panel of its account
            tool.Relation(ParticipantToolRelation.Executor).From(OrchestrationAccessControl.IdentityClient).Direct()
                .Grants(ParticipantToolPermission.Execute)
                .Includes(ParticipantToolRelation.Viewer)
                .EstablishedOnEach<ParticipantToolsChangedDomainEvent>(e => e.Added.Select(t => (t.Value, e.ParticipantId.Value)));

            tool.Relation(ParticipantToolRelation.Parent).From(OrchestrationAccessControl.PluginsInstallation)
                .Through(OrchestrationAccessControl.InstallationOwner, ParticipantToolRelation.Owner)
                .Through(OrchestrationAccessControl.InstallationAuthorized, ParticipantToolRelation.Authorized)
                .Through(OrchestrationAccessControl.InstallationViewer, ParticipantToolRelation.Viewer)
                .EstablishedOnEach<ParticipantToolsChangedDomainEvent>(e => e.Added.Select(t => (t.Value, e.InstallationId.Value)));

            tool.RemovedOnEach<ParticipantToolsChangedDomainEvent>(e => e.Removed.Select(t => t.Value));
        });
    }
}