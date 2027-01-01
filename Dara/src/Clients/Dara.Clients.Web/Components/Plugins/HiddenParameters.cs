using Dara.Contracts.Plugins.Responses;

namespace Dara.Clients.Web.Components.Plugins;

// what hiding parameters does to a method: the model never gives a hidden one, so without a default in the code only an
// installation can, and a method with no value for it is left out of the tools of the agent
public static class HiddenParameters
{
    public static string? Notice(MethodResponse method, Func<ParameterResponse, bool> isHidden, Func<ParameterResponse, bool> isConfigurable)
    {
        var withoutValue = method.Parameters.Where(p => isHidden(p) && p.DefaultJson is null).ToList();
        var neverSet = withoutValue.Where(p => !isConfigurable(p)).ToList();
        if (neverSet.Count > 0)
            return $"The agent cannot use this method: nothing gives a value to {Names(neverSet)}. Make it configurable or show it to the model.";

        return withoutValue.Count > 0
            ? $"The agent uses this method only in installations that set {Names(withoutValue)}."
            : null;
    }

    private static string Names(IEnumerable<ParameterResponse> parameters) => string.Join(", ", parameters.Select(p => p.Name));
}
