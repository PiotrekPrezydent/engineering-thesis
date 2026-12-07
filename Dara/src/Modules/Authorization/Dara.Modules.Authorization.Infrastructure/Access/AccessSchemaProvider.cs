using Dara.Modules.Authorization.Application.Access;
using Dara.Modules.Authorization.Domain.Access;

namespace Dara.Modules.Authorization.Infrastructure.Access;

// one per module container: holds the access schema once it is loaded; until then Current throws
public class AccessSchemaProvider : IAccessSchemaProvider
{
    private AccessSchema? _current;

    public AccessSchema Current => _current ?? throw new InvalidOperationException("the access schema is not built yet");

    internal void Load(AccessSchema schema)
    {
        _current = schema;
    }
}