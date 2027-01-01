using System.Reflection;
using Dara.Api.IntegrationTests.Hosting;
using Dara.Contracts.Authorization.Responses;
using Dara.Contracts.Authorization.Routes;
using Dara.Contracts.Authorization.Values;
using Dara.Contracts.Http;

namespace Dara.Api.IntegrationTests;

// the names of permissions the panel asks for are the names the modules declare: a wrong one hides a button and nothing else
public class AccessNamesTests(World world)
{
    [Theory]
    [InlineData(AccessResources.Group, typeof(GroupPermissions))]
    [InlineData(AccessResources.Plugin, typeof(PluginPermissions))]
    [InlineData(AccessResources.StorageServer, typeof(StorageServerPermissions))]
    public async Task EveryPermissionIsDeclaredByItsResource(string resourceType, Type names)
    {
        var resource = Assert.Single(await ReadSchemaAsync(), r => r.Type == resourceType);

        Assert.Subset(resource.Permissions.Select(p => p.Name).ToHashSet(), ConstantsOf(names).ToHashSet());
    }

    [Fact]
    public async Task EveryTypeIsAResourceOrASubjectOfTheSchema()
    {
        var schema = await ReadSchemaAsync();
        var subjects = schema.SelectMany(r => r.Relations).SelectMany(r => r.AllowedSubjects).Select(s => s.Split('#')[0]);

        Assert.Subset(schema.Select(r => r.Type).Concat(subjects).ToHashSet(), ConstantsOf(typeof(AccessResources)).ToHashSet());
    }

    [Fact]
    public async Task RelationIsGrantableThroughItsOwnPermission()
    {
        var plugin = Assert.Single(await ReadSchemaAsync(), r => r.Type == AccessResources.Plugin);

        Assert.Contains(plugin.Permissions, p => p.Name == GrantPermissions.Of(AccessResources.Plugin, "reader"));
    }

    private async Task<IReadOnlyList<AccessResourceResponse>> ReadSchemaAsync() =>
        (await world.Anna.Panel.GetAsync<ListResponse<AccessResourceResponse>>(AuthorizationRoutes.Schema)).Items;

    private static IEnumerable<string> ConstantsOf(Type type) =>
        type.GetFields(BindingFlags.Public | BindingFlags.Static).Select(field => (string)field.GetRawConstantValue()!);
}
