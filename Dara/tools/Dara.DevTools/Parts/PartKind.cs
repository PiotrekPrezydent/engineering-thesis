namespace Dara.DevTools.Parts;

// how a part runs and when it is ready
public enum PartKind
{
    // keeps running and answers on an address: ready by its probe (/health, an open port)
    Service,
    // runs once: ready when it ends with the exit code 0 (the migrations, the agent run tests)
    Job,
    // docker compose: ready when compose returns after the healthcheck, the container lives on in docker
    Container,
    // a window of its own the user works in (a console client)
    Interactive,
    // no process of its own, served by another part (the panel, served by the api)
    Served
}
