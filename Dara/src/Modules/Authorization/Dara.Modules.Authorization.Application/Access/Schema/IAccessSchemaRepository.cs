using Dara.BuildingBlocks.Infrastructure.AccessControl;

namespace Dara.Modules.Authorization.Application.Access.Schema;

// the schema of all modules in the database: the migration service writes it, the host only reads it
public interface IAccessSchemaRepository
{
    // null before the first save
    public Task<string?> FindFingerprintAsync(CancellationToken cancellationToken = default);

    public Task<AccessSchema> GetAsync(CancellationToken cancellationToken = default);

    // replaces the whole schema in one save, which joins a transaction the caller opened
    public Task SaveAsync(AccessSchema schema, string fingerprint, CancellationToken cancellationToken = default);
}
