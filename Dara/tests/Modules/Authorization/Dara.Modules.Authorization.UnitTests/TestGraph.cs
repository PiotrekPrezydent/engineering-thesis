using Dara.BuildingBlocks.Infrastructure.AccessControl;
using Dara.Modules.Authorization.Domain.RelationGraphs;
using Dara.Modules.Authorization.Infrastructure.RelationGraphs;

namespace Dara.Modules.Authorization.UnitTests;

// a small server like Dara, one graph: clients of accounts (identity), groups whose members are clients (groups),
// folders in folders owned by clients with viewers granted through the api (docs)
internal static class TestGraph
{
    public static readonly ResourceType Client = new("client"), User = new("user"), Group = new("group"), Folder = new("folder");

    public static readonly RelationName Account = new("account"), MainPanel = new("main_panel"), AuthorizedClient = new("authorized_client"),
        Owner = new("owner"), Member = new("member"), Viewer = new("viewer"), Parent = new("parent"),
        Editor = new("editor");

    public static readonly PermissionName ActAsClient = new("act_as_client"), GetUser = new("get_user"), ManageUser = new("manage_user"),
        GetGroup = new("get_group"), SendGroupMessage = new("send_group_message"), ManageGroup = new("manage_group"),
        GetFolder = new("get_folder"), EditFolder = new("edit_folder"), GrantFolderViewer = new("grant_folder_viewer"),
        Extra = new("extra");

    // extra adds to the folders what a test needs: the relation editor, the permission extra
    public static RelationGraph Create(Action<IResourceSchemaBuilder>? extra = null)
    {
        var builder = new RelationGraphBuilder();
        DefineIdentity(builder);
        DefineGroups(builder);
        DefineDocs(builder, extra);
        return builder.Build();
    }

    private static void DefineIdentity(IRelationGraphBuilder builder)
    {
        builder.DefineResource(Client)
            .AddRelation(Account, User)
            .AddPermission(ActAsClient, p => p.AnyOf(p.Self(), p.Traverse(Account, ManageUser)));

        builder.DefineResource(User)
            .AddRelation(MainPanel, Client)
            .AddRelation(AuthorizedClient, Client)
            .AddPermission(GetUser, p => p.AnyOf(p.Relation(MainPanel), p.Relation(AuthorizedClient)))
            .AddPermission(ManageUser, p => p.Relation(MainPanel));
    }

    private static void DefineGroups(IRelationGraphBuilder builder)
    {
        builder.DefineResource(Group)
            .AddRelation(Owner, Client)
            .AddRelation(Member, Client)
            .AddPermission(GetGroup, p => p.AnyOf(p.Relation(Owner), p.Relation(Member)))
            .AddPermission(SendGroupMessage, p => p.AnyOf(p.Relation(Owner), p.Relation(Member)))
            .AddPermission(ManageGroup, p => p.Relation(Owner));
    }

    private static void DefineDocs(IRelationGraphBuilder builder, Action<IResourceSchemaBuilder>? extra)
    {
        var folder = builder.DefineResource(Folder)
            .AddRelation(Owner, Client)
            .AddRelation(Viewer, Client)
            .AddRelation(Parent, Folder)
            .AddPermission(GetFolder, p => p.AnyOf(p.Relation(Owner), p.Relation(Viewer), p.Traverse(Parent, GetFolder)))
            .AddPermission(EditFolder, p => p.AnyOf(p.Relation(Owner), p.Traverse(Parent, EditFolder)))
            .AddPermission(GrantFolderViewer, p => p.Relation(Owner));
        extra?.Invoke(folder);
    }
}
