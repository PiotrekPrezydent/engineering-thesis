using Dara.BuildingBlocks.Application.Commands;
using Dara.Modules.Identity.Application.Results;

namespace Dara.Modules.Identity.Application.Clients.Commands.RegisterClient;

// the app of a new client registers itself with the code of the panel, never with the password; Kind is PluginHost
// or Basic, ClientDeviceType is text without regard to case (unknown text is Other), an empty name gets the label of the type
// with a number
public record RegisterClientCommand(string Code, string Kind, string? ClientDeviceType, string? Name) : ICommand<ClientTokensResult>;
