using Dara.Modules.Identity.Application.Clients.Queries.Dtos;
using Dara.Modules.Identity.Domain.Users;

namespace Dara.Modules.Identity.Application.Users.Queries.Dtos;

// an account as others see it, so without the e-mail
public record UserDto(Guid UserId, string Login, Guid MainClientId, List<ClientDto> Clients);
