namespace Dara.Modules.Plugins.Application.Files;

// the place of a file on its server: the folder of the collection and the name of the file in it
public record StoredFileLocation(string ContainerPath, string RemoteFileName)
{
    public string Key => $"{ContainerPath}/{RemoteFileName}";
}
