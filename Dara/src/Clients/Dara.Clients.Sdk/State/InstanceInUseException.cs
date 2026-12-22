namespace Dara.Clients.Sdk.State;

// another client already works in this data folder; two would spend the same refresh token and end each other's session
public sealed class InstanceInUseException : Exception
{
    public InstanceInUseException(string dataFolder, Exception? innerException = null)
        : base($"instance in use: another client already works in {dataFolder}; stop it or give this one its own instance", innerException)
    {
        DataFolder = dataFolder;
    }

    public string DataFolder { get; }
}
