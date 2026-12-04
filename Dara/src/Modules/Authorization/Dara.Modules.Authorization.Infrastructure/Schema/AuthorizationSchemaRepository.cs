using Dara.Modules.Authorization.Domain.Schema;
using Microsoft.EntityFrameworkCore;

namespace Dara.Modules.Authorization.Infrastructure.Schema;

public class AuthorizationSchemaRepository : IAuthorizationSchemaRepository
{
    private readonly AuthorizationContext _context;

    public AuthorizationSchemaRepository(AuthorizationContext context)
    {
        _context = context;
    }

    public async Task<AuthorizationSchema?> FindAsync(CancellationToken cancellationToken = default)
    {
        return await _context.Schemas.Include(s => s.Paths).FirstOrDefaultAsync(s => s.Id == AuthorizationSchema.SingleId, cancellationToken);
    }

    public async Task AddAsync(AuthorizationSchema schema, CancellationToken cancellationToken = default)
    {
        await _context.Schemas.AddAsync(schema, cancellationToken);
    }
}
