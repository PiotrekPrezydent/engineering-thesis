using Dara.MigrationService.Accounts;
using Dara.MigrationService.Seeding;

namespace Dara.MigrationService;

// what one run does, read from the command line; every other argument is a setting for the host
public sealed record RunArguments
{
    public bool Reset { get; private init; }
    public bool Force { get; private init; }
    public bool RetryParked { get; private init; }
    public string? SeedName { get; private init; }
    public NewAccount? NewAccount { get; private init; }
    public string[] HostArguments { get; private init; } = [];

    // null with the problem to print when an option has no value or the options do not go together
    public static RunArguments? Parse(string[] args, out string? problem)
    {
        var left = args.ToList();
        var reset = TakeFlag(left, "--reset");
        var force = TakeFlag(left, "--force");
        var retryParked = TakeFlag(left, "--retry-parked");
        var seed = TakeOption(left, "--seed");
        var addUser = TakeOption(left, "--add-user");
        var email = TakeOption(left, "--email");

        problem = (seed, addUser, email) switch
        {
            ({ Value: null }, _, _) => $"--seed needs a name: {string.Join(", ", Seeders.All.Select(s => s.Name))}",
            (_, { Value: null }, _) => "--add-user needs a login",
            (_, not null, null or { Value: null }) => "--add-user needs --email <address>",
            (_, null, not null) => "--email goes only with --add-user <login>",
            _ when retryParked && (reset || seed is not null || addUser is not null) => "--retry-parked runs alone",
            _ when addUser is not null && (reset || seed is not null) => "--add-user runs alone, on databases that are ready",
            _ => UnknownOf(left)
        };
        if (problem is not null)
            return null;

        return new RunArguments
        {
            Reset = reset,
            Force = force,
            RetryParked = retryParked,
            SeedName = seed?.Value,
            NewAccount = addUser is null ? null : new NewAccount(addUser.Value!, email!.Value!),
            HostArguments = [.. left]
        };
    }

    // a setting for the host has a colon in its name (Storage:ApiKeys:0) or is the environment; everything else is a typing
    // mistake, and a run that ignores it does something else than asked. Names only, a value may be a secret
    private static string? UnknownOf(IReadOnlyList<string> left)
    {
        for (var at = 0; at < left.Count; at++)
        {
            var name = left[at].Split('=')[0];
            if (!name.StartsWith("--", StringComparison.Ordinal))
                return "A value stands without its option";
            if (name != "--environment" && !name.Contains(':'))
                return $"No option {name} (a value goes after a space)";
            if (left[at].Contains('='))
                continue;
            if (++at == left.Count)
                return $"{name} needs a value";
        }

        return null;
    }

    private static bool TakeFlag(List<string> args, string flag) => args.RemoveAll(a => a == flag) > 0;

    // null when the option is not there; the value is null when the option ends the line or another option follows it
    private static Option? TakeOption(List<string> args, string name)
    {
        var at = args.IndexOf(name);
        if (at < 0)
            return null;

        var value = args.ElementAtOrDefault(at + 1);
        if (value is null || value.StartsWith("--", StringComparison.Ordinal))
            return new Option(null);

        args.RemoveRange(at, 2);
        return new Option(value);
    }

    private sealed record Option(string? Value);
}
