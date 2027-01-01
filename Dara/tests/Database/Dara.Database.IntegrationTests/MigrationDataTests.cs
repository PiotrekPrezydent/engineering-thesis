using Dara.Database.IntegrationTests.SqlServer;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Dara.Database.IntegrationTests;

// a migration of a database in use keeps what its users saved
public class MigrationDataTests(LocalDbInstance server)
{
    private const string EmptyId = "00000000-0000-0000-0000-000000000000";

    [Fact]
    public async Task TooLongNamesAreCutAndTheInstructionOfTheAgentStays()
    {
        await using var database = await CreateAtAsync(ModuleSchema.Groups, "20261222202743_AddMessageQueueIndexes");
        var instruction = new string('ś', 9000);
        await database.ExecuteAsync("""
            DECLARE @owner uniqueidentifier = NEWID();
            INSERT AgentOwners (Id, Revision) VALUES (@owner, 0);
            INSERT Groups (Id, Name, OwnerId, MemberIds, JoinCode_Value, CreatedAt) VALUES (NEWID(), @long, NEWID(), '[]', 'code', SYSUTCDATETIME());
            INSERT AgentApiKeys (Id, Name, ProviderName, EncryptedKey, AgentOwnerId) VALUES (NEWID(), @long, @long, @long, @owner);
            INSERT AgentConfigurations (Id, Name, ProviderName, ModelName, SystemPrompt, AgentOwnerId)
            VALUES (NEWID(), @long, @long, @long, @instruction, @owner), (NEWID(), N'żółw', N'dev', N'dev', N'krótka', @owner);
            """, ("@long", new string('ż', 300)), ("@instruction", instruction));

        await MigrateAsync(database);

        Assert.Equal([[Cut(100)]], await database.ReadAsync("SELECT Name FROM Groups"));
        Assert.Equal([[Cut(100), Cut(50), Cut(300)]], await database.ReadAsync("SELECT Name, ProviderName, EncryptedKey FROM AgentApiKeys"));
        Assert.Equal([["żółw", "dev", "dev", "krótka"], [Cut(100), Cut(50), Cut(200), instruction]],
            await database.ReadAsync("SELECT Name, ProviderName, ModelName, SystemPrompt FROM AgentConfigurations ORDER BY LEN(Name)"));

        static string Cut(int length) => new('ż', length);
    }

    // a repeated number would run two steps of a plan as one
    [Fact]
    public async Task PlanKeepsItsStepsAndTakesNoSecondStepOfANumber()
    {
        await using var database = await CreateAtAsync(ModuleSchema.Groups, "20261222202743_AddMessageQueueIndexes");
        var (plan, otherPlan) = (Guid.NewGuid(), Guid.NewGuid());
        await database.ExecuteAsync("INSERT ExecutionPlans (Id) VALUES (@plan), (@other)", ("@plan", plan), ("@other", otherPlan));
        await AddStepAsync(plan, 1);
        await AddStepAsync(plan, 2);
        await AddStepAsync(otherPlan, 1);

        await MigrateAsync(database);

        Assert.Equal([["3"]], await database.ReadAsync("SELECT COUNT(*) FROM PlanSteps"));
        var refused = await Assert.ThrowsAsync<SqlException>(() => AddStepAsync(plan, 2));
        Assert.Equal(2601, refused.Number);

        Task AddStepAsync(Guid planId, int number) => database.ExecuteAsync(
            "INSERT PlanSteps (ToolCallId, Number, Call, Status, ExecutionPlanId) VALUES (NEWID(), @number, '{}', 'Pending', @plan)",
            ("@number", number), ("@plan", planId));
    }

    // the device keeps using the documentation it has accepted
    [Fact]
    public async Task InstallationGetsTheNewestDocumentationOfItsReleases()
    {
        await using var database = await CreateAtAsync(ModuleSchema.Plugins, "20261222202746_AddMessageQueueIndexes");
        var (oldRelease, newRelease) = (Guid.NewGuid(), Guid.NewGuid());
        var plugin = await AddPluginAsync(database);
        await AddDocumentationAsync(oldRelease, 1);
        var newestOfOld = await AddDocumentationAsync(oldRelease, 2);
        var newestOfNew = await AddDocumentationAsync(newRelease, 4);
        await AddDocumentationAsync(newRelease, 3);
        await database.ExecuteAsync("""
            INSERT PluginInstallations (Id, PluginId, SubscriberId, TargetReleaseId, InstalledReleaseId, Settings)
            VALUES (NEWID(), @plugin, NEWID(), @new, @old, '[]'), (NEWID(), @plugin, NEWID(), @old, NULL, '[]')
            """, ("@plugin", plugin), ("@old", oldRelease), ("@new", newRelease));

        await MigrateAsync(database);

        Assert.Equal([[newestOfNew.ToString(), newestOfOld.ToString()], [newestOfOld.ToString(), "null"]],
            await database.ReadAsync("SELECT TargetDocumentationId, InstalledDocumentationId FROM PluginInstallations ORDER BY InstalledReleaseId DESC"));

        async Task<Guid> AddDocumentationAsync(Guid releaseId, int day)
        {
            var id = Guid.NewGuid();
            await database.ExecuteAsync("INSERT PluginDocumentations (Id, ReleaseId, CreatedAt, Methods, PluginId) VALUES (@id, @release, @at, '[]', @plugin)",
                ("@id", id), ("@release", releaseId), ("@at", new DateTime(2026, 12, day, 0, 0, 0, DateTimeKind.Utc)), ("@plugin", plugin));
            return id;
        }
    }

    // nobody has to sign in again after an update of the server
    [Fact]
    public async Task BrowsersAndClientsStaySignedIn()
    {
        await using var database = await CreateAtAsync(ModuleSchema.Identity, "20261230000943_RefuseSignInDuringPasswordChange");
        var (account, panel, phone, active, signedOut) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        await database.ExecuteAsync("""
            DECLARE @panelSession uniqueidentifier = NEWID(), @phoneSession uniqueidentifier = NEWID();
            INSERT UserSessions (Id, ClientId, UserId, Mode, CreatedAt, LastRefreshedAt)
            VALUES (@panelSession, @panel, @account, 'Panel', '2026-12-01', '2026-12-01'), (@phoneSession, @phone, @account, 'Tokens', '2026-12-02', '2026-12-02');
            INSERT UserSessionRefreshTokens (Id, TokenHash, IssuedAt, ExpiresAt, SessionId) VALUES (NEWID(), 'hash', '2026-12-02', '2027-01-02', @phoneSession);
            INSERT UserSessionPanelSignIns (Id, CreatedAt, LastUsedAt, EndedAt, SessionId)
            VALUES (@active, '2026-12-03', '2026-12-04', NULL, @panelSession), (@signedOut, '2026-12-05', '2026-12-06', '2026-12-07', @panelSession);
            """, ("@account", account), ("@panel", panel), ("@phone", phone), ("@active", active), ("@signedOut", signedOut));

        await MigrateAsync(database);

        Assert.Equal([[active.ToString(), account.ToString(), panel.ToString(), "3 4", "null"], [signedOut.ToString(), account.ToString(), panel.ToString(), "5 6", "7"]],
            await database.ReadAsync("SELECT Id, UserId, MainClientId, CONCAT(DAY(CreatedAt), ' ', DAY(LastUsedAt)), DAY(EndedAt) FROM PanelSignIns ORDER BY CreatedAt"));
        Assert.Equal([[phone.ToString(), "hash"]],
            await database.ReadAsync("SELECT session.ClientId, token.TokenHash FROM UserSessions AS session LEFT JOIN UserSessionRefreshTokens AS token ON token.SessionId = session.Id"));
    }

    // the last ones: spaces at the end, which sql server does not count as a part of the length
    [Theory]
    [InlineData(500, 0)]
    [InlineData(501, 0)]
    [InlineData(9000, 0)]
    [InlineData(400, 200)]
    [InlineData(500, 1)]
    public async Task ReasonOfAFailedInstallationIsCut(int characters, int spaces)
    {
        await using var database = await CreateAtAsync(ModuleSchema.Plugins, "20261224234431_PinInstallationDocumentation");
        var reason = new string('ą', characters) + new string(' ', spaces);
        await database.ExecuteAsync("""
            INSERT PluginInstallations (Id, PluginId, SubscriberId, TargetReleaseId, TargetDocumentationId, FailureReason, Settings)
            VALUES (NEWID(), NEWID(), NEWID(), NEWID(), NEWID(), @reason, '[]')
            """, ("@reason", reason));

        await MigrateAsync(database);

        Assert.Equal([[reason[..500]]], await database.ReadAsync("SELECT FailureReason FROM PluginInstallations"));
    }

    [Fact]
    public async Task ServerWithoutCredentialsHasNoneAndTheOthersKeepTheirs()
    {
        await using var database = await CreateAtAsync(ModuleSchema.Plugins, "20261224234904_LimitInstallationFailureReason");
        await AddServerAsync(database, "Open", "{}");
        await AddServerAsync(database, "Protected", """{"user":"dara"}""");

        await MigrateAsync(database);

        Assert.Equal([["Open", "null"], ["Protected", """{"user":"dara"}"""]],
            await database.ReadAsync("SELECT Name, EncryptedAuthConfig FROM FileStorageServers ORDER BY Name"));
    }

    [Fact]
    public async Task SavedRelationStaysInForce()
    {
        await using var database = await CreateAtAsync(ModuleSchema.Authorization, "20261222202740_AddMessageQueueIndexes");
        await database.ExecuteAsync("""
            INSERT RelationTuples (Id, ObjectType, ObjectId, Relation, SubjectType, SubjectId)
            VALUES (NEWID(), 'group', '1', 'member', 'user', '2')
            """);

        await MigrateAsync(database);

        Assert.Equal([["True"]], await database.ReadAsync("SELECT IsActive FROM RelationTuples"));
    }

    [Fact]
    public async Task SavedSubscriberStillHostsPlugins()
    {
        await using var database = await CreateAtAsync(ModuleSchema.Plugins, "20261230000947_RememberRevokedSubscribers");
        await database.ExecuteAsync("INSERT PluginSubscribers (Id, UserId, IsRevoked) VALUES (NEWID(), NEWID(), 0)");

        await MigrateAsync(database);

        Assert.Equal([["True"]], await database.ReadAsync("SELECT HostsPlugins FROM PluginSubscribers"));
    }

    // an empty id used to say that the client has no account here yet
    [Fact]
    public async Task MemberWithoutAnAccountHasNoneAndTheOthersKeepTheirs()
    {
        await using var database = await CreateAtAsync(ModuleSchema.Groups, "20261230083355_KeepTraceOfStoredMessages");
        var anna = Guid.NewGuid();
        await database.ExecuteAsync("""
            INSERT Members (Id, UserId, Kind, Name, NameSequence, IsRevoked)
            VALUES (NEWID(), @anna, 'Person', 'Anna', 0, 0), (NEWID(), @none, 'Person', 'Pending', 0, 0)
            """, ("@anna", anna), ("@none", Guid.Empty));

        await MigrateAsync(database);

        Assert.Equal([[anna.ToString(), "Anna"], ["null", "Pending"]], await database.ReadAsync("SELECT UserId, Name FROM Members ORDER BY Name"));
    }

    private static async Task<Guid> AddServerAsync(SqlDatabase database, string name, string authConfig)
    {
        var id = Guid.NewGuid();
        await database.ExecuteAsync("""
            INSERT FileStorageServers (Id, OwnerId, Name, ServerTypeName, Url, AuthConfig, IsDefault, IsRemoved)
            VALUES (@id, NEWID(), @name, 'memory', 'http://memory.test', @authConfig, 0, 0)
            """, ("@id", id), ("@name", name), ("@authConfig", authConfig));
        return id;
    }

    private static async Task<Guid> AddPluginAsync(SqlDatabase database)
    {
        var id = Guid.NewGuid();
        await database.ExecuteAsync($"""
            INSERT Plugins (Id, ServerId, OwnerId, Name, IsRemoved, CurrentReleaseId, CurrentDocumentationId)
            VALUES (@id, @server, NEWID(), 'Files', 0, '{EmptyId}', '{EmptyId}')
            """, ("@id", id), ("@server", await AddServerAsync(database, "Home", "{}")));
        return id;
    }

    // the database as it was after the given migration
    private async Task<SqlDatabase> CreateAtAsync(ModuleSchema module, string migration)
    {
        var database = await server.CreateEmptyDatabaseAsync(module);
        await using var context = database.NewContext();
        await context.GetService<IMigrator>().MigrateAsync(migration, TestContext.Current.CancellationToken);
        return database;
    }

    private static async Task MigrateAsync(SqlDatabase database)
    {
        // the migration service runs while nobody uses the database, and the connections of the preparation wait in the pool
        SqlConnection.ClearPool(new SqlConnection(database.ConnectionString));
        await using var context = database.NewContext();
        await context.Database.MigrateAsync(TestContext.Current.CancellationToken);
    }
}
