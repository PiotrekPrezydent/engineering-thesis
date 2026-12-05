using Dara.BuildingBlocks.Application.Authorization;
using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Domain.Events;
using Dara.BuildingBlocks.Infrastructure.AccessControl;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.BuildingBlocks.Integration;
using Dara.BuildingBlocks.Integration.Authorization;

namespace Dara.BuildingBlocks.UnitTests;

// the resource policies of a test module "test": folders owned by users of another module and viewed by its clients,
// items in folders; what the builder makes of them for the engine and which events the domain events publish
public class ResourcePolicyBuilderTests
{
    private const string OtherUser = "other.user";
    private const string OtherClient = "other.client";
    private static readonly AccessPermission UserManage = new(OtherUser, "manage");

    private static AccessControlOptions Policies() => new AccessControlOptions()
        .AddResourcePolicy<FolderResource, FolderRelation, FolderPermission>(folder =>
        {
            folder.Relation(FolderRelation.Owner).Of(OtherUser)
                .Passes(UserManage).As(FolderPermission.ManageAccess, FolderPermission.Read)
                .EstablishedOn<FolderCreated>(e => (e.Folder, e.Creator));
            folder.Relation(FolderRelation.Reader).Of(OtherClient).Grantable().Grants(FolderPermission.Read);
            folder.RemovedOn<FolderDeleted>(e => e.Folder);
        })
        .AddResourcePolicy<ItemResource, ItemRelation, ItemPermission>(item =>
        {
            item.Relation(ItemRelation.Parent).Of<FolderResource>()
                .Passes(FolderPermission.ManageAccess).As(ItemPermission.Edit)
                .Passes(FolderPermission.Read).As(ItemPermission.Read)
                .ChangedOn<ItemMoved>(e => (e.Item, e.From, e.To));
        });

    [Fact]
    public void ThePoliciesBuildTheSchemaOfTheModuleAsRelationsWithSubjectTypesAndPermissionsAsSumsOfTerms()
    {
        var schema = Policies().Build("test").Schema;

        Assert.Equal("test", schema.Module);
        Assert.Equal(["test.folder", "test.item"], schema.Resources.Select(r => r.Type));

        var folder = schema.Resources.Single(r => r.Type == "test.folder");
        Assert.Equal(["owner: other.user", "reader: other.client (grantable)"],
            folder.Relations.Select(r => $"{r.Name}: {r.SubjectType}{(r.Grantable ? " (grantable)" : "")}"));
        Assert.Equal(["test.folder:manage_access = owner->other.user:manage", "test.folder:read = owner->other.user:manage + reader"],
            folder.Permissions.Select(p => $"{p.Code} = {p.Expression}").Order(StringComparer.Ordinal));
        Assert.False(folder.IsCaller);

        // the parent passes the permissions of the folder to the item
        var item = schema.Resources.Single(r => r.Type == "test.item");
        Assert.Equal(["test.item:edit = parent->test.folder:manage_access", "test.item:read = parent->test.folder:read"],
            item.Permissions.Select(p => $"{p.Code} = {p.Expression}").Order(StringComparer.Ordinal));
    }
    [Fact]
    public async Task TheMarkedDomainEventsPublishTheRelationsOfThePolicies()
    {
        var events = Policies().Build("test").Events;
        var bus = new CollectingEventBus();
        var (folder, creator, item, other) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());

        await events.PublishAsync(new FolderCreated(folder, creator), bus);
        await events.PublishAsync(new ItemMoved(item, folder, other), bus);
        await events.PublishAsync(new ItemMoved(item, null, folder), bus);
        await events.PublishAsync(new FolderDeleted(folder), bus);
        await events.PublishAsync(new Unmarked(), bus);

        Assert.Equal(
        [
            $"+ test.folder:{folder}#owner@other.user:{creator}",
            $"- test.item:{item}#parent@test.folder:{folder}",
            $"+ test.item:{item}#parent@test.folder:{other}",
            $"+ test.item:{item}#parent@test.folder:{folder}",
            $"x test.folder:{folder}"
        ], bus.Published);
        Assert.Equal(["FolderCreated", "FolderDeleted", "ItemMoved"], events.DomainEventTypes.Select(t => t.Name).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void AMarkedDomainEventWithoutANotificationOfItsOwnTravelsInTheGenericOneThroughTheOutbox()
    {
        var domainEvent = new FolderCreated(Guid.NewGuid(), Guid.NewGuid());
        var type = typeof(DomainEventNotificationBase<>).MakeGenericType(typeof(FolderCreated));
        var notification = Activator.CreateInstance(type, domainEvent.EventId, domainEvent)!;

        var json = System.Text.Json.JsonSerializer.Serialize(notification, type);
        var restored = (IDomainEventNotification<IDomainEvent>)System.Text.Json.JsonSerializer.Deserialize(json, type)!;

        Assert.Equal(domainEvent.EventId, restored.NotificationId);
        Assert.Equal((domainEvent.Folder, domainEvent.Creator), (((FolderCreated)restored.DomainEvent).Folder, ((FolderCreated)restored.DomainEvent).Creator));
    }

    [Fact]
    public void ARelationWithoutASubjectThatGivesNothingOrPassesAForeignPermissionStopsTheBuild()
    {
        var withoutSubject = new AccessControlOptions().AddResourcePolicy<ItemResource, ItemRelation, ItemPermission>(item =>
            item.Relation(ItemRelation.Parent).Grants(ItemPermission.Read));
        var givesNothing = new AccessControlOptions().AddResourcePolicy<ItemResource, ItemRelation, ItemPermission>(item =>
            item.Relation(ItemRelation.Parent).Of<FolderResource>().EstablishedOn<ItemMoved>(e => (e.Item, e.Item)));
        var foreign = new AccessControlOptions().AddResourcePolicy<ItemResource, ItemRelation, ItemPermission>(item =>
            item.Relation(ItemRelation.Parent).Of<FolderResource>().Passes(UserManage).As(ItemPermission.Edit));

        Assert.Contains("relation test.item#parent has no subject type", Assert.Throws<InvalidOperationException>(() => withoutSubject.Build("test")).Message);
        Assert.Contains("relation test.item#parent gives no permission", Assert.Throws<InvalidOperationException>(() => givesNothing.Build("test")).Message);
        Assert.Contains("passes other.user:manage, no permission of its subject type test.folder",
            Assert.Throws<InvalidOperationException>(() => foreign.Build("test")).Message);
    }

    [Fact]
    public void OnlyTheCallerTypeGrantsToItselfAndItsActAsPermission()
    {
        var self = new AccessControlOptions().AddResourcePolicy<FolderResource, FolderRelation, FolderPermission>(folder =>
            folder.SelfGrants(FolderPermission.Read));
        var caller = new AccessControlOptions().AddResourcePolicy<FolderResource, FolderRelation, FolderPermission>(folder =>
        {
            folder.IsCaller(FolderPermission.ManageAccess);
            folder.SelfGrants(FolderPermission.ManageAccess);
        }).Build("test").Schema.Resources.Single();

        Assert.Contains("grants permissions to itself", Assert.Throws<InvalidOperationException>(() => self.Build("test")).Message);
        Assert.Equal(("test.folder:manage_access", "self"), (caller.ActAsPermission, caller.Permissions.Single().Expression));
    }

    [Fact]
    public void TheNamesFollowTheConventionOfTheModule()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Policies().Build("other"));

        Assert.Contains("type test.folder is not other.<resource>", error.Message);
    }
    private sealed class FolderResource : IAccessResource
    {
        public static string ResourceType => "test.folder";
    }

    private sealed record FolderRelation(string Value) : IResourceRelation<FolderResource>
    {
        public static readonly FolderRelation Owner = new("owner");
        public static readonly FolderRelation Reader = new("reader");
    }

    private sealed record FolderPermission(string Action) : IResourcePermission<FolderResource>
    {
        public static readonly FolderPermission Read = new("read");
        public static readonly FolderPermission ManageAccess = new(AccessCodes.ManageAccess);

        public string Value => AccessCodes.Permission(FolderResource.ResourceType, Action);
    }

    private sealed class ItemResource : IAccessResource
    {
        public static string ResourceType => "test.item";
    }

    private sealed record ItemRelation(string Value) : IResourceRelation<ItemResource>
    {
        public static readonly ItemRelation Parent = new("parent");
    }

    private sealed record ItemPermission(string Action) : IResourcePermission<ItemResource>
    {
        public static readonly ItemPermission Read = new("read");
        public static readonly ItemPermission Edit = new("edit");

        public string Value => AccessCodes.Permission(ItemResource.ResourceType, Action);
    }

    private sealed record FolderCreated(Guid Folder, Guid Creator) : DomainEventBase;

    private sealed record FolderDeleted(Guid Folder) : DomainEventBase;

    private sealed record ItemMoved(Guid Item, Guid? From, Guid? To) : DomainEventBase;

    private sealed record Unmarked : DomainEventBase;

    private sealed class CollectingEventBus : IEventBus
    {
        public List<string> Published { get; } = [];

        public void Subscribe<TEvent>(IIntegrationEventHandler<TEvent> handler) where TEvent : IIntegrationEvent
        {
        }

        public Task PublishAsync<TEvent>(TEvent @event) where TEvent : IIntegrationEvent
        {
            Published.Add(@event switch
            {
                RelationEstablishedIntegrationEvent e => $"+ {e.ObjectType}:{e.ObjectId}#{e.Relation}@{e.SubjectType}:{e.SubjectId}",
                RelationRemovedIntegrationEvent e => $"- {e.ObjectType}:{e.ObjectId}#{e.Relation}@{e.SubjectType}:{e.SubjectId}",
                EntityRemovedIntegrationEvent e => $"x {e.EntityType}:{e.EntityId}",
                _ => @event.GetType().Name
            });
            return Task.CompletedTask;
        }
    }
}
