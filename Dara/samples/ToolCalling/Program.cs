using ToolCalling.Tests;

namespace ToolCalling;

class Program
{
    private const string Usage =
        """
        usage: dotnet run -- <test> [key number]

        tests:
          declarations   prints the schema of a C# method as a tool, needs no key
          fake-tool      asks the model for a call of a tool that has only a description
          user-tool      lets the model plan calls of the tools of two clients

        key number: 1, 2 or 3 for API_KEY_1, API_KEY_2 or API_KEY_3, 1 when left out
        """;

    static async Task<int> Main(string[] args)
    {
        DotEnv.Load(Path.Combine(Directory.GetCurrentDirectory(), ".env"));

        ITest? test = args.FirstOrDefault() switch
        {
            "declarations" => new CheckFunctionDeclarationTest(),
            "fake-tool" => new CallFakeToolTest(),
            "user-tool" => new CallCorrentUserToolTest(),
            _ => null
        };
        var keyNumber = args.ElementAtOrDefault(1) ?? "1";
        if (test is null || keyNumber is not ("1" or "2" or "3"))
        {
            Console.WriteLine(Usage);
            return 1;
        }

        var api = Environment.GetEnvironmentVariable($"API_KEY_{keyNumber}") ?? "";
        if (api.Length == 0 && test is not CheckFunctionDeclarationTest)
        {
            Console.WriteLine($"API_KEY_{keyNumber} is not set, see .env.example");
            return 1;
        }

        await test.Run(api);
        return 0;
    }
}
