using Dara.Clients.Web.Components.Plugins;
using Dara.Contracts.Plugins.Responses;
using Dara.Contracts.Types;

namespace Dara.Clients.Web.UnitTests.Plugins;

// the page of a plugin says it when a hidden parameter takes a method away from the agent
public class HiddenParametersTests
{
    [Fact]
    public void HiddenWithoutAnyValueTakesTheMethodAway()
    {
        Assert.Equal(
            "The agent cannot use this method: nothing gives a value to file. Make it configurable or show it to the model.",
            Notice(Parameter("seconds"), Parameter("file", hidden: true)));
    }

    [Fact]
    public void HiddenAndConfigurableWaitsForAnInstallation()
    {
        Assert.Equal(
            "The agent uses this method only in installations that set file.",
            Notice(Parameter("seconds"), Parameter("file", hidden: true, configurable: true)));
    }

    [Fact]
    public void HiddenWithADefaultAndShownParametersNeedNoNotice()
    {
        Assert.Null(Notice(Parameter("seconds"), Parameter("file", hidden: true, defaultJson: "\"log.txt\""), Parameter("on", configurable: true)));
    }

    private static string? Notice(params ParameterResponse[] parameters) =>
        HiddenParameters.Notice(new MethodResponse("Lamp.Slow", "PilotLamp.Lamp", "Slow", null, parameters, null), p => p.IsHidden, p => p.IsConfigurable);

    private static ParameterResponse Parameter(string name, bool hidden = false, bool configurable = false, string? defaultJson = null) =>
        new(name, new TypeDescription(TypeKind.String, Nullable: true), defaultJson is null, defaultJson, null, configurable, hidden);
}
