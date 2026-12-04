using Dara.BuildingBlocks.Application.Authorization;
using Dara.BuildingBlocks.Application.Events;
using Dara.BuildingBlocks.Domain.Events;
using Dara.BuildingBlocks.Infrastructure.AccessControl;
using Dara.BuildingBlocks.Infrastructure.Messaging.EventBus;
using Dara.BuildingBlocks.Integration;
using Dara.BuildingBlocks.Integration.Authorization;

namespace Dara.BuildingBlocks.UnitTests;

// the resource policies of a test module "test" (ADR-0035, points 17-20): folders owned by users of another module,
// items in folders; what the builder makes of them for the engine and which events the domain events publish
public class ResourcePolicyBuilderTests
{
    private const string OtherUser = "other.user";
    private const string UserActor = "actor";

    private static AccessControlOptions Policies() => new AccessControlOptions()
        .AddResourcePolicy<FolderResource, FolderRelation, FolderPermission>(folder =>
        {
            folder.Relation(FolderRelation.Owner).From(OtherUser).Through(UserActor)
                .Grants(FolderPermission.ManageAccess).Includes(FolderRelation.Reader).Manages(FolderRelation.Owner, FolderRelation.Reader)
                .EstablishedOn<FolderCreated>(e => (e.Folder, e.Creator));
            folder.Relation(FolderRelation.Reader).From(OtherUser).Through(UserActor).Manageable().Grants(FolderPermission.Read);
            folder.RemovedOn<FolderDeleted>(e => e.Folder);
        })
        .AddResourcePolicy<ItemResource, ItemRelation, ItemPermission>(item =>
        {
            item.Relation(ItemRelation.Parent)
                .Through(FolderRelation.Owner, ItemRelation.Editor)
                .Through(FolderRelation.Reader, ItemRelation.Viewer)
                .ChangedOn<ItemMoved>(e => (e.Item, e.From, e.To));
            item.Relation(ItemRelation.Editor).Grants(ItemPermission.Edit).Includes(ItemRelation.Viewer);
            item.Relation(ItemRelation.Viewer).Grants(ItemPermission.Read);
        });

    [Fact]
    public void ThePoliciesBuildAValidDefinitionWhereARelationThatGivesPermissionsIsARole()
    {
        var definition = Policies().Build("test").Definition;
        ModuleAuthorizationDefinitionValidator.Validate("Test", definition);

        Assert.Equal(["test.folder", "test.item"], definition.EntityTypes.Select(t => t.Code));
        Assert.Equal(["test.folder:manage_access", "test.folder:read", "test.item:edit", "test.item:read"],
            definition.Permissions.Select(p => p.Code).Order(StringComparer.Ordinal));
        Assert.Equal(["test.folder#owner", "test.folder#reader", "test.item#editor", "test.item#viewer"],
            definition.Roles.Select(r => r.Code).Order(StringComparer.Ordinal));

        var owner = definition.Roles.Single(r => r.Code == "test.folder#owner");
        Assert.Equal(["test.folder:manage_access", "test.folder:read"], owner.AllPermissions().Select(p => p.Code).Order(StringComparer.Ordinal));
        Assert.Equal(["test.folder#owner", "test.folder#reader"], owner.ManageableRoleCodes);

        var reader = definition.Relations.Single(r => r.Name == "reader");
        Assert.True(reader.IsManageable);
        Assert.Equal(("other.user#actor", "test.folder#reader"), (reader.Passes.Single().OnSubjectCode, reader.Passes.Single().OnObject.Code));

        // the parent is a link: it passes the roles of the folder and is no role itself
        var parent = definition.Relations.Single(r => r.Name == "parent");
        Assert.Equal("test.folder", parent.SubjectTypeCode);
        Assert.Equal(["test.folder#owner>test.item#editor", "test.folder#reader>test.item#viewer"],
            parent.Passes.Select(p => $"{p.OnSubjectCode}>{p.OnObject.Code}"));
        Assert.DoesNotContain(definition.Roles, r => r.Code == "test.item#parent");
        Assert.DoesNotContain(definition.Relations, r => r.Name == "editor");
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
    public void ARelationThePolicyDoesNotDeclareOrAMarkWithoutASubjectStopsTheBuild()
    {
        var undeclared = new AccessControlOptions().AddResourcePolicy<ItemResource, ItemRelation, ItemPermission>(item =>
            item.Relation(ItemRelation.Editor).Grants(ItemPermission.Edit).Includes(ItemRelation.Viewer));
        var withoutSubject = new AccessControlOptions().AddResourcePolicy<ItemResource, ItemRelation, ItemPermission>(item =>
            item.Relation(ItemRelation.Viewer).Grants(ItemPermission.Read).EstablishedOn<ItemMoved>(e => (e.Item, e.Item)));

        Assert.Contains("refers to relation viewer it does not declare", Assert.Throws<InvalidOperationException>(() => undeclared.Build("test")).Message);
        Assert.Contains("relation test.item#viewer has no subject", Assert.Throws<InvalidOperationException>(() => withoutSubject.Build("test")).Message);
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
        public static readonly ItemRelation Editor = new("editor");
        public static readonly ItemRelation Viewer = new("viewer");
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
