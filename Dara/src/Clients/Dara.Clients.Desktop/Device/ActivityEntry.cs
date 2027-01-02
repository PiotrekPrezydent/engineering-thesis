namespace Dara.Clients.Desktop.Device;

// one line of the activity of the device; the tone is the colour of its label in the panel (success, warning, danger or
// neutral), the detail a result or a reason, the id the tool call a later event updates
public sealed record ActivityEntry(DateTimeOffset At, string Text, string Label, string Tone, string? Detail = null, Guid? ToolCallId = null);
