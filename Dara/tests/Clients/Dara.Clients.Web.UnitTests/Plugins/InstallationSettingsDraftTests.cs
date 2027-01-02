using Dara.Clients.Web.Components.Plugins;
using Dara.Contracts.Plugins.Requests;
using Dara.Contracts.Plugins.Responses;
using Dara.Contracts.Plugins.Values;
using Dara.Contracts.Types;

namespace Dara.Clients.Web.UnitTests.Plugins;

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
            new InstallationSettingResponse(InstallationSettingKinds.FixedParameterValue, Lock, "simulate", "false", false, true)
        ]);

        draft.Methods.Single(m => m.Key == Shutdown).Enabled = false;

        Assert.Equal([new InstallationSettingRequest(InstallationSettingKinds.DisableMethod, Shutdown, null, null), Fixed(Lock, "false")], draft.ToRequests());
    }

    [Fact]
    public void DisabledMethodOfTheServerStaysDisabled()
    {
        var draft = new InstallationSettingsDraft(Methods, [new InstallationSettingResponse(InstallationSettingKinds.DisableMethod, Lock, null, null, false, true)]);

        Assert.False(draft.Methods.Single(m => m.Key == Lock).Enabled);
        Assert.Equal([new InstallationSettingRequest(InstallationSettingKinds.DisableMethod, Lock, null, null)], draft.ToRequests());
    }

    // the field shows null and an empty text the same way
    [Theory]
    [InlineData("null")]
    [InlineData("\"\"")]
    public void ValueNobodyTouchedIsSavedAsItWas(string json)
    {
        var text = new ParameterResponse("text", new TypeDescription(TypeKind.String, Nullable: true), false, null, null, true, false);
        var draft = new InstallationSettingsDraft([new MethodResponse(Lock, "RoomComputer", Lock, null, [text], null)],
            [new InstallationSettingResponse(InstallationSettingKinds.FixedParameterValue, Lock, "text", json, false, true)]);

        Assert.Equal(json, Assert.Single(draft.ToRequests()!).ValueJson);
    }

    [Fact]
    public void WrongTextStopsTheSaveUntilItIsCorrected()
    {
        var draft = new InstallationSettingsDraft(Methods, []);
        var simulate = draft.Methods.Single(m => m.Key == Lock).Parameters.Single();
        simulate.Mode = InstallationSettingKinds.FixedParameterValue;

        simulate.Text = "maybe";
        Assert.Null(draft.ToRequests());
        Assert.NotNull(simulate.Error);

        simulate.Text = "true";
        Assert.Equal([Fixed(Lock, "true")], draft.ToRequests());
        Assert.Null(simulate.Error);
    }

    // the server takes values of configurable parameters only, hidden or not
    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, true)]
    [InlineData(false, true, false)]
    [InlineData(false, false, false)]
    public void OnlyConfigurableParameterHasField(bool isConfigurable, bool isHidden, bool hasField)
    {
        var draft = new InstallationSettingsDraft([Method(Lock, isConfigurable, isHidden)], []);

        Assert.Equal(hasField, draft.Methods.Single().Parameters.Count == 1);
    }

    // without the value the method would work again with no limit
    [Fact]
    public void SaveOfSomethingElseKeepsWhatStoppedFittingUntilTheUserRemovesIt()
    {
        var minutes = new InstallationSettingResponse(InstallationSettingKinds.FixedParameterValue, Shutdown, "minutes", "5", true, false);
        var draft = new InstallationSettingsDraft(Methods, [minutes]);

        draft.Methods.Single(m => m.Key == Lock).Enabled = false;

        var off = new InstallationSettingRequest(InstallationSettingKinds.DisableMethod, Lock, null, null);
        Assert.Equal([off, new InstallationSettingRequest(minutes.Kind, Shutdown, "minutes", "5")], draft.ToRequests());

        draft.RemoveOutdated(minutes);
        Assert.Equal([off], draft.ToRequests());
    }

    [Fact]
    public void NewValueReplacesTheOneThatStoppedFitting()
    {
        var draft = new InstallationSettingsDraft(Methods,
            [new InstallationSettingResponse(InstallationSettingKinds.FixedParameterValue, Lock, "simulate", "5", true, false)]);
        var simulate = draft.Methods.Single(m => m.Key == Lock).Parameters.Single();
        Assert.Equal("", simulate.Mode);

        (simulate.Mode, simulate.Text) = (InstallationSettingKinds.FixedParameterValue, "true");

        Assert.Equal([Fixed(Lock, "true")], draft.ToRequests());
    }

    // the device still runs the old release, so its method can be switched off and on
    [Fact]
    public void MethodOnlyTheRunningReleaseHasCanBeChangedUntilTheUpdate()
    {
        var draft = new InstallationSettingsDraft([Method(Lock)],
            [new InstallationSettingResponse(InstallationSettingKinds.DisableMethod, Shutdown, null, null, true, true)], Methods);

        Assert.Empty(draft.Outdated);
        Assert.Equal([(Lock, false, true), (Shutdown, true, false)], draft.Methods.Select(m => (m.Key, m.IsOnlyInstalled, m.Enabled)));

        draft.Methods[1].Enabled = true;
        Assert.Empty(draft.ToRequests()!);
    }

    private static InstallationSettingRequest Fixed(string methodKey, string json)
    {
        return new InstallationSettingRequest(InstallationSettingKinds.FixedParameterValue, methodKey, "simulate", json);
    }

    private static MethodResponse Method(string key, bool isConfigurable = true, bool isHidden = true)
    {
        var simulate = new ParameterResponse("simulate", new TypeDescription(TypeKind.Boolean), false, "true", null, isConfigurable, isHidden);
        return new MethodResponse(key, "RoomComputer", key, null, [simulate], null);
    }
}
