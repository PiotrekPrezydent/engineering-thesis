using Dara.Modules.Identity.Integration;
using Dara.BuildingBlocks.Infrastructure.AccessControl;
using Dara.BuildingBlocks.Infrastructure.Common.Extensions;
using Dara.Modules.Groups.Domain.Groups.Events;
using Dara.BuildingBlocks.Infrastructure.Configuration;
using Dara.BuildingBlocks.Infrastructure.Configuration.DataAccess;
using Dara.BuildingBlocks.Infrastructure.Configuration.Mediation;
using Dara.BuildingBlocks.Infrastructure.Configuration.Messaging;
using Dara.BuildingBlocks.Infrastructure.Configuration.Processing;
using Dara.BuildingBlocks.Infrastructure.Configuration.References;
using Dara.Modules.Groups.Application;


namespace Dara.Modules.Groups.Infrastructure;

public class GroupsCompositionRoot : ModuleCompositionRootBase
{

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

    protected override void ConfigureMessaging(ModuleMessagingConfiguration.ModuleMessagingConfigurationBuilder builder)
    {
        AddStandardMessaging<GroupsContext>(builder);
    }

    // the creator owns the group and is its first member; whoever acts as the client of a member (the client itself,
    // the panel of its account) acts in the group
    protected override void ConfigureAccessControl(AccessControlOptions options)
    {
        options.AddResourcePolicy<GroupResource, GroupRelation, GroupPermission>(group =>
        {
            group.Relation(GroupRelation.Owner).Of(IdentityAccess.Client)
                .Grants(GroupPermission.Read, GroupPermission.SendMessage, GroupPermission.ManageMembers, GroupPermission.Configure)
                .EstablishedOn<NewGroupCreatedDomainEvent>(e => (e.GroupId.Value, e.CreatorId.Value));

            group.Relation(GroupRelation.Member).Of(IdentityAccess.Client)
                .Grants(GroupPermission.Read, GroupPermission.SendMessage)
                .EstablishedOn<NewGroupCreatedDomainEvent>(e => (e.GroupId.Value, e.CreatorId.Value))
                .EstablishedOn<MemberJoinedGroupDomainEvent>(e => (e.GroupId.Value, e.MemberId.Value))
                .RemovedOn<MemberLeftGroupDomainEvent>(e => (e.GroupId.Value, e.MemberId.Value));
        });
    }
}