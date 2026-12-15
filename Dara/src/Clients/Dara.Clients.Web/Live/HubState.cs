namespace Dara.Clients.Web.Live;

// the state of the hub connection of the panel, shown by HubStatusIndicator; PanelHub keeps the time of the last
// connection next to it (LastConnectedAt)
public enum HubState
{
    // the first try after the sign-in
    Connecting,

    // signals come in
    Connected,

    // the connection closed or a try failed, the loop tries again
    Reconnecting,

    // stopped (signed out) or no connection for a while; the loop still tries every 30 s while signed in
    Disconnected
}
