namespace Dara.Modules.Identity.Domain.Clients.Kinds;

// the device the client runs on, sent by the app of the client when it registers; gives the label of a default name
public enum ClientDeviceType
{
    Pc,
    Phone,
    Tablet,
    Watch,
    Other
}
