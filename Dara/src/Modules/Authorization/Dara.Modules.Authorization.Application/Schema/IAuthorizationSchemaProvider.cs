using Dara.Modules.Authorization.Domain.Schema;

namespace Dara.Modules.Authorization.Application.Schema;

// the stored schema with its paths, read once at the start of the host (after its hash was compared with the code)
public interface IAuthorizationSchemaProvider
{
    public CompiledSchema Current { get; }
}
