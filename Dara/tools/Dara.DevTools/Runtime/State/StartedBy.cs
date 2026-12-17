namespace Dara.DevTools.Runtime.State;

// who started a part: the menu stops what it started when it ends, a command leaves it running
public enum StartedBy
{
    Command,
    Menu
}
