namespace Dara.Server.Apps.API.Common.Hosting;

// an adapter the host gives to a module before the host is built (a module builds its container in Initialize); it
// gets the services of the host once they exist, right after the build
public interface IHostBound
{
    void Bind(IServiceProvider services);
}
