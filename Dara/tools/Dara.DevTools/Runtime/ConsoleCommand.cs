using System.Diagnostics;
using Dara.DevTools.Environment;
using Dara.DevTools.Interaction;

namespace Dara.DevTools.Runtime;

// a short command in the console of the tool (docker compose, a build, the setup script): the tool waits for it and its
// output goes through the redactor to the console
public sealed class ConsoleCommand
{
    private readonly Func<SecretRedactor> _redactor;
    private readonly Prompt _prompt;

    // the redactor of the moment: setup writes new secrets
    public ConsoleCommand(Func<SecretRedactor> redactor, Prompt prompt)
    {
        _redactor = redactor;
        _prompt = prompt;
    }

    public async Task<bool> RunAsync(string fileName, params string[] arguments)
    {
        var (exitCode, _) = await RunAsync(fileName, arguments, print: true);
        return exitCode == 0;
    }

    // the exit code and the output without printing it; -1 when the program is not there
    public async Task<(int ExitCode, string Output)> CaptureAsync(string fileName, params string[] arguments)
    {
        return await RunAsync(fileName, arguments, print: false);
    }

    // without node reuse: a build node that outlives the build would keep the console of the tool open
    public Task<bool> BuildAsync(string project)
    {
        return RunAsync("dotnet", "build", project, "--nologo", "-v", "q", "-nodeReuse:false");
    }

    private async Task<(int ExitCode, string Output)> RunAsync(string fileName, string[] arguments, bool print)
    {
        var info = new ProcessStartInfo(fileName)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
            CreateNoWindow = true
        };
        foreach (var argument in arguments)
            info.ArgumentList.Add(argument);

        Process process;
        try
        {
            process = Process.Start(info)!;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            if (print)
                _prompt.Say($"{fileName} not found");
            return (-1, "");
        }

        using (process)
        {
            process.StandardInput.Close();
            var output = new System.Text.StringBuilder();
            var gate = new object();
            void Line(string? line)
            {
                if (line is null)
                    return;

                lock (gate)
                {
                    output.AppendLine(line);
                    if (print)
                        _prompt.Say(_redactor().Redact(line));
                }
            }

            process.OutputDataReceived += (_, e) => Line(e.Data);
            process.ErrorDataReceived += (_, e) => Line(e.Data);
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            await process.WaitForExitAsync();
            return (process.ExitCode, output.ToString());
        }
    }
}
