using Dara.Clients.Desktop.Device;
using Microsoft.AspNetCore.Components;

namespace Dara.Clients.Desktop.Views;

// a view of the device, drawn again after every change of it
public abstract class DeviceComponent : ComponentBase, IDisposable
{
    [Inject]
    protected DeviceSession Device { get; set; } = null!;

    protected override void OnInitialized() => Device.Changed += Redraw;

    public void Dispose()
    {
        Device.Changed -= Redraw;
        GC.SuppressFinalize(this);
    }

    private void Redraw() => _ = InvokeAsync(StateHasChanged);
}
