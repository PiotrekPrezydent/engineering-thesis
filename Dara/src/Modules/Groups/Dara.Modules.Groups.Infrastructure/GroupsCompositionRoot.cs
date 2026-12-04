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
    // the panel of its account) acts in the group (ADR-0035)
    protected override void ConfigureAccessControl(AccessControlOptions options)
    {
        options.AddResourcePolicy<GroupResource, GroupRelation, GroupPermission>(group =>
        {
            group.Relation(GroupRelation.Owner).From(GroupsAccessControl.IdentityClient).Through(GroupsAccessControl.ClientActor)
                .Grants(GroupPermission.ManageMembers, GroupPermission.Configure, GroupPermission.ManageAccess)
                .Includes(GroupRelation.Member)
                .Manages(GroupRelation.Owner, GroupRelation.Member, GroupRelation.Reader)
                .EstablishedOn<NewGroupCreatedDomainEvent>(e => (e.GroupId.Value, e.CreatorId.Value));

            group.Relation(GroupRelation.Member).From(GroupsAccessControl.IdentityClient).Through(GroupsAccessControl.ClientActor)
                .Grants(GroupPermission.SendMessage)
                .Includes(GroupRelation.Reader)
                .EstablishedOn<NewGroupCreatedDomainEvent>(e => (e.GroupId.Value, e.CreatorId.Value))
                .EstablishedOn<MemberJoinedGroupDomainEvent>(e => (e.GroupId.Value, e.MemberId.Value))
                .RemovedOn<MemberLeftGroupDomainEvent>(e => (e.GroupId.Value, e.MemberId.Value));

            group.Relation(GroupRelation.Reader).Grants(GroupPermission.Read);
        });
    }
}