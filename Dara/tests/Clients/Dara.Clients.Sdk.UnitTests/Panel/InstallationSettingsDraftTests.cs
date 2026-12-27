using Dara.Clients.Web.Components.Plugins;
using Dara.Contracts.Plugins.Requests;
using Dara.Contracts.Plugins.Responses;
using Dara.Contracts.Plugins.Values;
using Dara.Contracts.Types;

namespace Dara.Clients.Sdk.UnitTests.Panel;

// the settings of an installation between the answer of the server, the fields of the panel and the list it saves
public class InstallationSettingsDraftTests
{
    private const string Lock = "RoomComputer.LockScreen";
    private const string Shutdown = "RoomComputer.ScheduleShutdown";

    // two methods with a parameter of the same name, type and default
    private static readonly IReadOnlyList<MethodResponse> Methods = [Method(Lock), Method(Shutdown)];

    [Fact]
    public void ValueSetForOneMethodIsSavedForThatMethodOnly()
    {
        var draft = new InstallationSettingsDraft(Methods, []);

        var simulate = draft.Methods.Single(m => m.Key == Lock).Parameters.Single();
        simulate.Mode = InstallationSettingKinds.FixedParameterValue;
        simulate.Text = "false";

        Assert.Equal([Fixed(Lock, "false")], draft.ToRequests());
    }

    // a value saved for one method only (by another app) must not spread when somebody changes something else
    [Fact]
    public void SaveKeepsWhatEachMethodHad()
    {
        var draft = new InstallationSettingsDraft(Methods,
        [
            new InstallationSettingResponse(InstallationSettingKinds.FixedParameterValue, Lock, "simulate", "false", false)
        ]);

        draft.Methods.Single(m => m.Key == Shutdown).Enabled = false;

        Assert.Equal([new InstallationSettingRequest(InstallationSettingKinds.DisableMethod, Shutdown, null, null), Fixed(Lock, "false")], draft.ToRequests());
    }

    private static InstallationSettingRequest Fixed(string methodKey, string json)
    {
        return new InstallationSettingRequest(InstallationSettingKinds.FixedParameterValue, methodKey, "simulate", json);
    }

    private static MethodResponse Method(string key)
    {
        var simulate = new ParameterResponse("simulate", new TypeDescription(TypeKind.Boolean), false, "true", null, true, true);
        return new MethodResponse(key, "RoomComputer", key, null, [simulate], null);
    }
}
