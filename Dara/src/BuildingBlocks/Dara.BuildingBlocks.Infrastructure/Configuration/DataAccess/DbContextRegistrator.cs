using Dara.BuildingBlocks.Infrastructure.Common.Types;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Dara.BuildingBlocks.Infrastructure.Configuration.DataAccess;

public class DbContextRegistrator(IServiceCollection services, Action<DbContextOptionsBuilder> database) : ITypeKeyAction<DbContext>
{
    public void Execute<TType>(ITypeKey<DbContext> typeKey) where TType : DbContext
    {
        services.AddDbContext<TType>(database);
        services.AddScoped<DbContext>(sp => sp.GetRequiredService<TType>());
    }
}
