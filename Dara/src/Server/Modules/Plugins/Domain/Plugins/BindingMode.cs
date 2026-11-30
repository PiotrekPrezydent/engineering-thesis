namespace Dara.Server.Modules.Plugins.Domain.Plugins;

public enum BindingMode
{
    // hidden from the model, the client always puts the variable value
    Fixed,

    // visible and optional, the client puts the variable value when the model leaves it out
    Preset
}
