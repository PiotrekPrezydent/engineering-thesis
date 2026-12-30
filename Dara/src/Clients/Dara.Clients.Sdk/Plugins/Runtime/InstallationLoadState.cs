namespace Dara.Clients.Sdk.Plugins.Runtime;

public enum InstallationLoadState
{
    // the confirmed release is loaded and its methods run
    Loaded,
    // no release is confirmed yet, or the target waits for its confirmation
    Installing,
    // the target or the confirmed release could not be downloaded, checked or loaded
    Failed
}
