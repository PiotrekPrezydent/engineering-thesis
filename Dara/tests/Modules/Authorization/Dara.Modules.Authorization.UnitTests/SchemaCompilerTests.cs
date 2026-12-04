using Dara.Modules.Authorization.Domain.Schema;

namespace Dara.Modules.Authorization.UnitTests;

public class SchemaCompilerTests
{
    private static string ErrorOf(SchemaModel model)
    {
        return Assert.Throws<InvalidOperationException>(() => SchemaCompiler.Compile(model)).Message;
    }

    [Fact]
    public void ARoleIsReachedThroughRelationsToTypesOfOtherModulesAndTheGrantOfThePanel()
    {
        var schema = TestSchema.Compiled();

        Assert.Equal(
        [
            "Groups.Group#owner Identity.Client > Identity.Client#account Identity.User > #mainPanel@caller",
            "Groups.Group#owner Identity.Client > self"
        ], schema.PathsOf("Groups.Owner").Select(p => p.Text).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void ARoleIsAlsoReachedThroughEveryRoleAboveIt()
    {
        var schema = TestSchema.Compiled();

        Assert.Equal(4, schema.PathsOf("Groups.Reader").Count);
        Assert.Equal(["Groups.Member", "Groups.Owner", "Groups.Reader"], schema.RolesAbove("Groups.Reader").Order(StringComparer.Ordinal));
        Assert.Equal(["Groups.Member", "Groups.Owner"], schema.RolesWith("groups.group.send_message").Order(StringComparer.Ordinal));
        Assert.Equal(["groups.group.manage_access", "groups.group.read", "groups.group.send_message"],
            schema.PermissionsOf("Groups.Owner").Order(StringComparer.Ordinal));
    }

    [Fact]
    public void ARelationOfATypeToItselfBecomesAClosureStepBeforeTheOtherWays()
    {
        var schema = TestSchema.Compiled();
        var texts = schema.PathsOf("Docs.FolderReader").Select(p => p.Text).ToList();

        Assert.Contains("#viewer@caller", texts);
        Assert.Contains("Docs.Folder#parent* > #viewer@caller", texts);
        Assert.Contains("Docs.Folder#parent* > Docs.Folder#owner Identity.Client > self", texts);
        Assert.DoesNotContain(texts, t => t.Split("#parent*").Length > 2);
        Assert.All(schema.PathsOf("Docs.FolderReader"), p => Assert.True(p.Steps.Count <= AccessPath.MaxSteps));
    }

    [Fact]
    public void OnlyTheCallerTypeIsTheCallerAndAManagedRelationKnowsTheRolesItGives()
    {
        var schema = TestSchema.Compiled();

        Assert.Equal("Identity.Client", schema.CallerType.Code);
        Assert.True(schema.IsCaller("Identity.Client"));
        Assert.False(schema.IsCaller("Identity.User"));
        Assert.True(schema.FindRelation("Docs.Folder", "viewer")!.Manageable);
        Assert.False(schema.FindRelation("Docs.Folder", "owner")!.Manageable);
        Assert.Equal(["Docs.FolderOwner"], schema.FindRelation("Docs.Folder", "owner")!.ObjectRoleCodes);
    }

    [Fact]
    public void TheHashDependsOnTheDeclarationsNotOnTheirOrder()
    {
        var model = TestSchema.Model();
        var shuffled = SchemaModel.Create(model.EntityTypes.Reverse(), model.Permissions.Reverse(), model.Roles.Reverse(), model.Relations.Reverse());
        var changed = TestSchema.Model(r => [.. r, new SchemaRelation("reader", "Groups.Group", "Identity.Client", ["Groups.Reader"], [])]);
        var managed = TestSchema.Model(r => r.Select(x => x with { Manageable = !x.Manageable }).ToList());

        Assert.Equal(model.ComputeHash(), shuffled.ComputeHash());
        Assert.NotEqual(model.ComputeHash(), changed.ComputeHash());
        Assert.NotEqual(model.ComputeHash(), managed.ComputeHash());
        Assert.Equal(model.ComputeHash(), SchemaModel.FromJson(model.ToJson()).ComputeHash());
    }

    [Fact]
    public void ACycleThroughTwoTypesStopsTheCompilation()
    {
        var model = TestSchema.Model(r =>
        [
            .. r,
            new SchemaRelation("home", "Identity.Client", "Docs.Folder", [], [new SchemaRolePass("Docs.FolderReader", "Identity.ClientOwner")])
        ]);

        Assert.Contains("the relations form a cycle through ", ErrorOf(model));
    }

    [Fact]
    public void WhatOnlyTheWholeSchemaShowsStopsTheCompilation()
    {
        var model = TestSchema.Model(r =>
        [
            .. r,
            new SchemaRelation("ghost", "Groups.Group", "Other.Ghost", [], [new SchemaRolePass("Other.GhostActor", "Groups.Reader")]),
            new SchemaRelation("wrongRole", "Groups.Group", "Identity.User", [], [new SchemaRolePass("Groups.Reader", "Groups.Reader")]),
            new SchemaRelation("wrongObjectRole", "Groups.Group", "Identity.Client", [], [new SchemaRolePass("Identity.ClientActor", "Docs.FolderReader")])
        ]);
        model = SchemaModel.Create(
            [.. model.EntityTypes, new SchemaEntityType("Other.Caller", "Other", IsCaller: true)],
            model.Permissions,
            [.. model.Roles, TestSchema.Role("Groups.Reader", "Groups.Group", ["groups.group.read"]) with { Module = "Other" }],
            model.Relations);

        var error = ErrorOf(model);

        Assert.Contains("exactly one entity type is the caller, found 2: Identity.Client, Other.Caller", error);
        Assert.Contains("role Groups.Reader is declared more than once (by Groups and Other)", error);
        Assert.Contains("relation Groups.Group#ghost has subject type Other.Ghost no module declares", error);
        Assert.Contains("relation Groups.Group#wrongRole passes Groups.Reader, no declared role of its subject type Identity.User", error);
        Assert.Contains("relation Groups.Group#wrongObjectRole gives Docs.FolderReader, no declared role of Groups.Group", error);
    }

    [Fact]
    public void ARelationGrantsRolesOnlyToTheCaller()
    {
        var model = TestSchema.Model(r =>
        [
            .. r,
            new SchemaRelation("friend", "Identity.User", "Identity.User", ["Identity.AccountOwner"], [])
        ]);

        Assert.Contains("relation Identity.User#friend grants roles to Identity.User, which is not the caller type Identity.Client",
            ErrorOf(model));
    }
}
