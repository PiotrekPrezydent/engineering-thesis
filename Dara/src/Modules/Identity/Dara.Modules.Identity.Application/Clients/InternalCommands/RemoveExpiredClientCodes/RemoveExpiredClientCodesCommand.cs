using Dara.BuildingBlocks.Application.Commands;

namespace Dara.Modules.Identity.Application.Clients.InternalCommands.RemoveExpiredClientCodes;

// the registration codes of accounts and the login codes of clients nobody used in time; sent by the background worker
internal record RemoveExpiredClientCodesCommand : ICommand;
