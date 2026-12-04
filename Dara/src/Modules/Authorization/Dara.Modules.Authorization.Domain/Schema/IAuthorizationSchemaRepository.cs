using Dara.BuildingBlocks.Domain;

namespace Dara.Modules.Authorization.Domain.Schema;

public interface IAuthorizationSchemaRepository : IRepository
{
    // the stored schema with its paths; null before the first run of Dara.MigrationService
    public Task<AuthorizationSchema?> FindAsync(CancellationToken cancellationToken = default);

    public Task AddAsync(AuthorizationSchema schema, CancellationToken cancellationToken = default);
}
