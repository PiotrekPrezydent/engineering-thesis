using Dara.Modules.Authorization.Application.Schema;
using Dara.Modules.Authorization.Domain.Schema;

namespace Dara.Modules.Authorization.Infrastructure.Schema;

// one per module container: filled once by AuthorizationSchemaStartup before the host serves anything
public class AuthorizationSchemaProvider : IAuthorizationSchemaProvider
{
    private CompiledSchema? _current;

    public CompiledSchema Current => _current ?? throw new InvalidOperationException("the authorization schema is not loaded yet");

    internal void Load(CompiledSchema schema)
    {
        _current = schema;
    }
}
