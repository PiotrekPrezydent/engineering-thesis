using Dara.BuildingBlocks.Application.DataAccess;
using Dara.BuildingBlocks.Infrastructure.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Dara.Testing;

public static class LateSaves
{
    // two requests at once, the slower one saves last: the handler reads its data, then the other request runs with everything it
    // queues, and only then the change of the handler is saved
    public static async Task<TResult> SaveAfterAsync<THandler, TResult>(this IModuleCompositionRoot root, Func<THandler, Task<TResult>> handle, Func<Task> meanwhile)
    {
        await using var scope = root.CreateAsyncScope();
        // the handler itself, without the save the module adds to every command
        var result = await handle(ActivatorUtilities.CreateInstance<THandler>(scope.ServiceProvider));

        await meanwhile();

        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().CommitAsync();
        return result;
    }
}
