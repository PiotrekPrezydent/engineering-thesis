using Dara.BuildingBlocks.Application.AccessControl;
using Dara.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.BuildingBlocks.Infrastructure.Configuration;
using Dara.BuildingBlocks.Infrastructure.Configuration.DataAccess;
using Dara.BuildingBlocks.Infrastructure.Configuration.Mediation;
using Dara.BuildingBlocks.Infrastructure.Configuration.Messaging;
using Dara.BuildingBlocks.Infrastructure.Configuration.Processing;
using Dara.BuildingBlocks.Infrastructure.Configuration.References;
using Dara.BuildingBlocks.Infrastructure.Outbound;
using Dara.BuildingBlocks.Infrastructure.Secrets;
using Dara.Modules.Groups.Application;
using Dara.Modules.Groups.Application.AccessControl;
using Dara.Modules.Groups.Application.Members.Tools;
using Dara.Modules.Groups.Application.AgentRuns.Commands.GenerateExecutionPlan;
using Dara.Modules.Groups.Application.AgentRuns.Planning;
using Dara.Modules.Groups.Application.Ports;
using Dara.Modules.Groups.Infrastructure.AgentRuns.Planning;
using Dara.Modules.Groups.Infrastructure.AgentRuns.Planning.Providers;
using Dara.Modules.Groups.Infrastructure.AgentRuns.Workers;
using Dara.Modules.Groups.Infrastructure.MemberToolCalls.Workers;
using Dara.Modules.Groups.Infrastructure.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using static Dara.Modules.Groups.Application.AccessControl.GroupsAuth.Permissions;
using static Dara.Modules.Groups.Application.AccessControl.GroupsAuth.Relations;

namespace Dara.Modules.Groups.Infrastructure;

public class GroupsCompositionRoot : ModuleCompositionRootBase
{
    // calls of models wait for the network, so they never take every parallel internal command
    private const int ModelCallsConcurrencyLimit = 2;

    private readonly IClientConnections _clientConnections;
    private readonly IReadOnlyList<IChatClientProvider>? _chatClientProviders;
    private readonly ExecutionPlanGeneratorOptions? _generatorOptions;

    // the host gives the connections of its hub, the module only reads them; the limits come from Modules:Groups
    public GroupsCompositionRoot(IClientConnections clientConnections)
    {
        _clientConnections = clientConnections;
    }

    // tests give a scripted provider, so no test calls the api of a model provider; null: the supported ones
    internal GroupsCompositionRoot(IClientConnections clientConnections, IReadOnlyList<IChatClientProvider>? chatClientProviders,
        ExecutionPlanGeneratorOptions generatorOptions)
    {
        _clientConnections = clientConnections;
        _chatClientProviders = chatClientProviders;
        _generatorOptions = generatorOptions;
    }

    public override string ModuleName => "Groups";

    protected override void ConfigureReferences(ModuleReferencesConfiguration.ModuleReferencesConfigurationBuilder builder)
    {
        builder
            .WithApplicationAssembly(IGroupsModule.ContainingAssembly)
            .WithInfrastructureAssembly(GroupsModule.ContainingAssembly)
            .WithDeclaredModuleInterface(IGroupsModule.AsTypeKey)
            .WithCompositionRoot(this);
    }

    protected override void ConfigureDataAccess(ModuleDataAccessConfiguration.ModuleDataAccessConfigurationBuilder builder)
    {
        AddStandardDataAccess<GroupsContext>(builder);
    }

    protected override void ConfigureMediation(ModuleMediationConfiguration.ModuleMediationConfigurationBuilder builder)
    {
        AddStandardMediation(builder);
    }

    protected override void ConfigureProcessing(ModuleProcessingConfiguration.ModuleProcessingConfigurationBuilder builder)
    {
        AddStandardProcessing(builder);
    }

    // Modules:Groups:Messaging:ConcurrencyLimits replaces the default limit
    protected override void ConfigureMessaging(ModuleMessagingConfiguration.ModuleMessagingConfigurationBuilder builder)
    {
        AddStandardMessaging<GroupsContext>(builder);
        builder.WithConcurrencyLimits(new Dictionary<string, int> { [GenerateExecutionPlanCommand.ModelCallsConcurrencyGroup] = ModelCallsConcurrencyLimit });
    }

    // a member is only a subject; keys and configurations of the agent have no resource, routes use the user of identity
    protected override void ConfigureRelations(IRelationGraphBuilder graphBuilder)
    {
        graphBuilder.DefineResource(GroupsAuth.Member);

        graphBuilder.DefineResource(GroupsAuth.Group)
            .AddRelation(Owner, GroupsAuth.Member)
            .AddRelation(Member, GroupsAuth.Member)
            .AddPermission(GetGroup, p => p.AnyOf(p.Relation(Owner), p.Relation(Member)))
            .AddPermission(GetGroupMessages, p => p.AnyOf(p.Relation(Owner), p.Relation(Member)))
            .AddPermission(GetGroupAgentSettings, p => p.AnyOf(p.Relation(Owner), p.Relation(Member)))
            .AddPermission(SendGroupMessage, p => p.AnyOf(p.Relation(Owner), p.Relation(Member)))
            .AddPermission(LeaveGroup, p => p.Relation(Member))
            .AddPermission(RemoveGroupMember, p => p.Relation(Owner))
            .AddPermission(RegenerateGroupJoinCode, p => p.Relation(Owner))
            .AddPermission(RenameGroup, p => p.Relation(Owner))
            .AddPermission(ConfigureGroupAgent, p => p.Relation(Owner))
            .AddPermission(DeleteGroup, p => p.Relation(Owner));

        // the owner of the group sees and stops every run of it; only the author decides, and only while still a member
        graphBuilder.DefineResource(GroupsAuth.AgentRun)
            .AddRelation(Parent, GroupsAuth.Group)
            .AddRelation(Author, GroupsAuth.Member)
            .AddRelation(Participant, GroupsAuth.Member)
            .AddPermission(GetAgentRun, p => p.AnyOf(p.Relation(Author), p.Relation(Participant), p.Traverse(Parent, ConfigureGroupAgent)))
            .AddPermission(DecideAgentRunPlan, p => p.AllOf(p.Relation(Author), p.Traverse(Parent, Member)))
            .AddPermission(CancelAgentRun, p => p.AnyOf(p.Relation(Author), p.Traverse(Parent, ConfigureGroupAgent)));

        // the result and the rejection are guarded by a rule of the domain, not by a permission
        graphBuilder.DefineResource(GroupsAuth.MemberToolCall)
            .AddRelation(Executor, GroupsAuth.Member)
            .AddRelation(Parent, GroupsAuth.AgentRun)
            .AddPermission(GetMemberToolCall, p => p.AnyOf(p.Relation(Executor), p.Traverse(Parent, GetAgentRun)));
    }

    protected override void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton(_generatorOptions ?? ModuleSection.GetSection("PlanGenerator").Get<ExecutionPlanGeneratorOptions>() ?? new ExecutionPlanGeneratorOptions());
        services.AddOutbound(ModuleSection);
        services.AddSecretProtection(Configuration);
        services.AddSingleton<IEnumerable<IChatClientProvider>>(sp =>
            _chatClientProviders ?? SupportedChatClientProviders.Create(sp.GetRequiredService<OutboundHttpHandlerFactory>()));
        services.AddSingleton<IModelProviders, ModelProviders>();
        services.AddScoped<IExecutionPlanGenerator, ExecutionPlanGenerator>();
        services.AddSingleton<RunningPlanGenerations>();

        services.AddSingleton(_clientConnections);
        services.AddScoped<MemberToolsReader>();

        services.AddSingleton(ModuleSection.GetSection("ToolCalls").Get<ToolCallTimeoutOptions>() ?? new ToolCallTimeoutOptions());
        services.AddSingleton<ToolCallTimeoutWorker>();
        services.AddSingleton<IHostedService>(sp => sp.GetRequiredService<ToolCallTimeoutWorker>());

        services.AddSingleton(ModuleSection.GetSection("PlanGenerator").Get<PlanGenerationTimeoutOptions>() ?? new PlanGenerationTimeoutOptions());
        services.AddSingleton<PlanGenerationTimeoutWorker>();
        services.AddSingleton<IHostedService>(sp => sp.GetRequiredService<PlanGenerationTimeoutWorker>());
    }
}
