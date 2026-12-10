namespace Dara.Modules.Plugins.Domain.Plugins.Rules;

// among the plugins of one owner on one server; names differing only in letter case look the same in the panel, a removed
// plugin frees its name
public class PluginNameMustBeUniqueOnServerRule : IBusinessRule
{
    private readonly IReadOnlyList<Plugin> _ownerPlugins;
    private readonly string _name;

    public PluginNameMustBeUniqueOnServerRule(IReadOnlyList<Plugin> ownerPlugins, string name)
    {
        _ownerPlugins = ownerPlugins;
        _name = name;
    }

    public string Message => "The account already has a plugin with this name on the file storage server";

    public bool IsBroken()
    {
        return _ownerPlugins.Any(p => !p.IsRemoved && string.Equals(p.Name, _name.Trim(), StringComparison.OrdinalIgnoreCase));
    }
}
