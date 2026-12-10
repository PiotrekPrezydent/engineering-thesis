using Dara.Modules.Identity.Application.Clients.Dtos;
using Dara.Modules.Identity.Domain.Users;

namespace Dara.Modules.Identity.Application.Users.Queries.GetUser;

// an account as others see it, so without the e-mail
public record UserDto(Guid UserId, string Login, Guid MainClientId, List<ClientDto> Clients);
