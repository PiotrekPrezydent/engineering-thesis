namespace Dara.Modules.Identity.Infrastructure.Codes;

// from Modules:Identity:ClientCodes
public record ClientCodeOptions
{
    // 32 bytes in base64. Empty: every start of the server makes its own key, so a code open during a restart stops
    // working and several servers of one database would not know the codes of each other
    public string Key { get; init; } = "";
}
