namespace Dara.Modules.Identity.Domain.Clients.Kinds;

// sent by the app of the client when it registers; gives the label of a default name
public enum ClientType
{
    Pc,
    Phone,
    Tablet,
    Watch,
    Other
}