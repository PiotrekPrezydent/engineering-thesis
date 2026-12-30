using Dara.BuildingBlocks.Application.AccessControl;
using Dara.Modules.Authorization.Application.Access.Queries.Dtos;
using Dara.Modules.Authorization.Application.Access.Queries.GetAccessSchema;
using Dara.Modules.Authorization.Application.RelationTuples.Queries.Dtos;
using Dara.Modules.Authorization.Application.RelationTuples.Queries.GetSubjectRelations;
using static Dara.Modules.Authorization.IntegrationTests.AccessWorld;

namespace Dara.Modules.Authorization.IntegrationTests;

// what a client can read about the rights: the rules of the system and its own relations
public class AccessInformationTests(AccessWorld world) : IClassFixture<AccessWorld>
{
    [Fact]
    public async Task SchemaDescribesTheRulesOfTheModules()
    {
        var schema = await world.Host.QueryAsync<GetAccessSchemaQuery, List<AccessResourceDto>>(new GetAccessSchemaQuery());

        Assert.Equal(
            ["agent_run", "client", "group", "member", "member_tool_call", "plugin", "plugin_installation", "storage_server", "subscriber", "user"],
            schema.Select(r => r.Type));

        var plugin = schema.Single(r => r.Type == "plugin");
        Assert.Equal(["owner: user", "parent: storage_server", "reader: user"],
            plugin.Relations.Select(r => $"{r.Name}: {string.Join(", ", r.AllowedSubjects)}"));
        Assert.Equal("owner->manage_user + parent->change_storage_server", ExpressionOf("plugin", "remove_plugin"));
        Assert.Equal("author & parent->member", ExpressionOf("agent_run", "decide_agent_run_plan"));
        Assert.Equal("self + controlled_by->manage_user", ExpressionOf("client", "act_as_client"));

        string ExpressionOf(string type, string permission) =>
            schema.Single(r => r.Type == type).Permissions.Single(p => p.Name == permission).Expression;
    }

    // the relations of the client and of its account, not of the other clients of the account
    [Fact]
    public async Task ClientReadsItsOwnRelationsAndThoseOfItsAccount()
    {
        var relations = await world.Host.QueryAsync<GetSubjectRelationsQuery, List<RelationTupleDto>>(
            new GetSubjectRelationsQuery([new("client", world[BensPhone]), new("user", world[Ben])]));

        Assert.Equal(
            [
                "Anna's server reader user Ben",
                "Ben authorized_client client Ben's phone",
                "Ben's phone controlled_by user Ben"
            ],
            relations.Select(r => $"{world.NameOf(r.ObjectId)} {r.Relation} {r.SubjectType} {world.NameOf(r.SubjectId)}").Order());
    }

    // a wrong name in the code of the host must not look like a refusal
    [Fact]
    public async Task QuestionAboutAnUnknownPermissionIsAnError()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => world.MayAsync(AnnasPhone, "delete_plugin", AnnasGroup));
        await Assert.ThrowsAsync<InvalidOperationException>(() => world.ListAsync(AnnasPhone, Group, "delete_plugin"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => world.ListAsync(AnnasPhone, new ResourceType("folder"), "get_group"));
    }
}
