using Dara.Modules.Authorization.Domain.Access;

namespace Dara.Modules.Authorization.Application.Access;

// the access schema of all modules of the host
public interface IAccessSchemaProvider
{
    public AccessSchema Current { get; }
}