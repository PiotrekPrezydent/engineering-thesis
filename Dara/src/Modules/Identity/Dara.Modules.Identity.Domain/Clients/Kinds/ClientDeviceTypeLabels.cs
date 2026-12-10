namespace Dara.Modules.Identity.Domain.Clients.Kinds;

// labels of device types for the name a client gets when it registers without a name ("PC 1", "Phone 2")
public static class ClientDeviceTypeLabels
{
    public static string Label(ClientDeviceType type) => type switch
    {
        ClientDeviceType.Pc => "PC",
        ClientDeviceType.Phone => "Phone",
        ClientDeviceType.Tablet => "Tablet",
        ClientDeviceType.Watch => "Watch",
        _ => "Client"
    };

    // the number counts the clients of this type in the account, revoked ones too, so a name is never reused
    public static string DefaultName(ClientDeviceType type, int sameTypeCount) => $"{Label(type)} {sameTypeCount + 1}";

    // the type as text from the app, without regard to case; unknown, empty or numeric text is Other
    public static ClientDeviceType Parse(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || char.IsDigit(value.Trim()[0]))
            return ClientDeviceType.Other;

        return Enum.TryParse<ClientDeviceType>(value.Trim(), ignoreCase: true, out var type) && Enum.IsDefined(type)
            ? type
            : ClientDeviceType.Other;
    }
}
