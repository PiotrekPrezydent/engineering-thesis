namespace Dara.Modules.Groups.Domain.Members.Tools;

// the PluginInstallationId from plugins
public record InstallationId(Guid Value) : BaseEntityId(Value);
