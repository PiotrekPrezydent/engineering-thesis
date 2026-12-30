using Dara.BuildingBlocks.Infrastructure.Messaging.Inbox;
using Dara.Database.IntegrationTests.SqlServer;
using Microsoft.EntityFrameworkCore;

namespace Dara.Database.IntegrationTests;

// a request reads the last saved state while another one writes: it neither waits nor ends in a deadlock with the writer
public class ReadDuringWriteTests(LocalDbInstance server)
{
    private static readonly DateTime Now = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);

    public static TheoryData<string> Modules => ["Identity", "Authorization", "Groups", "Plugins"];

    [Theory]
    [MemberData(nameof(Modules))]
    public async Task ReaderDoesNotWaitForAnOpenTransaction(string module)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var database = await server.CreateDatabaseAsync(ModuleSchema.Of(module));
        await using var writer = database.NewContext();
        await using var reader = database.NewContext();
        // a reader that waits for the writer fails after this time
        reader.Database.SetCommandTimeout(TimeSpan.FromSeconds(5));
        var message = new InboxMessage(Guid.NewGuid(), Now, "Changed", "{}", null);
        writer.Add(message);
        await writer.SaveChangesAsync(cancellationToken);

        await using var transaction = await writer.Database.BeginTransactionAsync(cancellationToken);
        message.MarkProcessed(Now);
        await writer.SaveChangesAsync(cancellationToken);

        Assert.Null(await ProcessedDate());

        await transaction.CommitAsync(cancellationToken);

        Assert.Equal(Now, await ProcessedDate());

        Task<DateTime?> ProcessedDate() =>
            reader.Set<InboxMessage>().Where(m => m.Id == message.Id).Select(m => m.ProcessedDate).SingleAsync(cancellationToken);
    }
}
