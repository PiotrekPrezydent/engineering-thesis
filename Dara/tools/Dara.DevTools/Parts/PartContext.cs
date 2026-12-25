using Dara.DevTools.Environment;
using Dara.DevTools.Interaction;
using Dara.DevTools.Runtime;

namespace Dara.DevTools.Parts;

// what a part gets when it is prepared, probed and stopped: the paths, the .env files, the redactor and the short
// commands, the input and output, the options of the start and the supervisor; the one carrier of the dependencies of
// a part. Ports come from LaunchSettingsReader
public sealed class PartContext
{
    public PartContext(DevPaths paths, EnvFileSet env, SecretRedactor redactor, Prompt prompt, ProcessSupervisor supervisor)
    {
        Paths = paths;
        Env = env;
        Redactor = redactor;
        Prompt = prompt;
        Supervisor = supervisor;
        Shell = new ConsoleCommand(() => Redactor, prompt);
    }

    public DevPaths Paths { get; }
    public EnvFileSet Env { get; private set; }
    public SecretRedactor Redactor { get; private set; }
    public Prompt Prompt { get; }
    public ProcessSupervisor Supervisor { get; }
    public ConsoleCommand Shell { get; }

    // the options of the start in progress
    public LaunchOptions Options { get; set; } = LaunchOptions.Default;

    // the .env files again, after setup wrote them
    public void ReloadEnv()
    {
        Env = EnvFileSet.Read(Paths);
        Redactor = SecretRedactor.From(Env);
    }

    // every line of the tool about a part goes through the redactor
    public void Say(string text)
    {
        Prompt.Say(Redact(text));
    }

    // with the secrets of the .env files as they are now
    public string Redact(string text)
    {
        return Redactor.Redact(text);
    }
}
