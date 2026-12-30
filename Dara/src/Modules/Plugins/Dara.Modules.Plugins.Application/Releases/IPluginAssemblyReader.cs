namespace Dara.Modules.Plugins.Application.Releases;

// reads an uploaded .dll without running it; the hash is computed from the same bytes
public interface IPluginAssemblyReader
{
    AssemblyReadResult Read(byte[] assembly);
}
