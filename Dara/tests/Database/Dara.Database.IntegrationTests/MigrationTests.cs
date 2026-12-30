using System.Text.RegularExpressions;
using Dara.Database.IntegrationTests.SqlServer;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Dara.Database.IntegrationTests;

// an empty database after all migrations is the one the code of the modules expects
public class MigrationTests(LocalDbInstance server)
{
    public static TheoryData<string> Modules => ["Identity", "Authorization", "Groups", "Plugins"];

    [Theory]
    [MemberData(nameof(Modules))]
    public async Task EveryChangeOfTheModelHasItsMigration(string module)
    {
        await using var database = await server.CreateDatabaseAsync(ModuleSchema.Of(module));
        await using var context = database.NewContext();

        Assert.NotEmpty(await context.Database.GetAppliedMigrationsAsync(TestContext.Current.CancellationToken));
        Assert.Empty(await context.Database.GetPendingMigrationsAsync(TestContext.Current.CancellationToken));
        Assert.False(context.Database.HasPendingModelChanges());
    }

    [Theory]
    [MemberData(nameof(Modules))]
    public async Task ColumnsAreTheOnesOfTheModel(string module)
    {
        await using var database = await server.CreateDatabaseAsync(ModuleSchema.Of(module));

        var columns = await database.ReadAsync("""
            SELECT t.name, c.name, ty.name, c.max_length, c.is_nullable
            FROM sys.columns c JOIN sys.tables t ON t.object_id = c.object_id JOIN sys.types ty ON ty.user_type_id = c.user_type_id
            WHERE t.name <> '__EFMigrationsHistory'
            """);

        Assert.Equal(
            Tables(database).SelectMany(t => t.Columns.Select(c => $"{t.Name}.{c.Name} {c.StoreType} {(c.IsNullable ? "null" : "not null")}")).Order(),
            columns.Select(c => $"{c[0]}.{c[1]} {StoreType(c[2], int.Parse(c[3]))} {(c[4] == "True" ? "null" : "not null")}").Order());
    }

    [Theory]
    [MemberData(nameof(Modules))]
    public async Task UniqueIndexesAreTheOnesOfTheModel(string module)
    {
        await using var database = await server.CreateDatabaseAsync(ModuleSchema.Of(module));

        var indexes = await database.ReadAsync("""
            SELECT t.name, i.name, i.filter_definition,
                STRING_AGG(c.name, ',') WITHIN GROUP (ORDER BY ic.key_ordinal)
            FROM sys.indexes i JOIN sys.tables t ON t.object_id = i.object_id
                JOIN sys.index_columns ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id AND ic.key_ordinal > 0
                JOIN sys.columns c ON c.object_id = i.object_id AND c.column_id = ic.column_id
            WHERE i.is_unique = 1 AND i.is_primary_key = 0
            GROUP BY t.name, i.name, i.filter_definition
            """);

        Assert.Equal(
            Tables(database).SelectMany(t => t.Indexes.Where(i => i.IsUnique)
                .Select(i => $"{t.Name}.{i.Name} ({string.Join(",", i.Columns.Select(c => c.Name))}) {Filter(i.Filter ?? "null")}")).Order(),
            indexes.Select(i => $"{i[0]}.{i[1]} ({i[3]}) {Filter(i[2])}").Order());
    }

    private static IEnumerable<ITable> Tables(SqlDatabase database)
    {
        using var context = database.NewContext();
        return context.GetService<IDesignTimeModel>().Model.GetRelationalModel().Tables.ToList();
    }

    private static string StoreType(string type, int bytes) => type switch
    {
        "nvarchar" => bytes < 0 ? "nvarchar(max)" : $"nvarchar({bytes / 2})",
        "varchar" => bytes < 0 ? "varchar(max)" : $"varchar({bytes})",
        "timestamp" => "rowversion",
        _ => type
    };

    // the server keeps a filter with its own brackets and spaces
    private static string Filter(string sql) => Regex.Replace(sql, @"[()\s]", "");
}
