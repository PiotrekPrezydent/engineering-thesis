using System.Globalization;

namespace Dara.Clients.Cli.Input;

// the words of one command after its name. A command reads its named options first (--name, --name value or
// --name=value), then its positional arguments in order, and ends with End(); a missing, wrong or extra word throws
// CommandUsageException
public sealed class CommandArguments
{
    private readonly IReadOnlyList<string> _words;
    private readonly bool[] _used;

    public CommandArguments(IReadOnlyList<string> words)
    {
        _words = words;
        _used = new bool[words.Count];
    }

    public bool Flag(string name)
    {
        var at = FindOption(name);
        if (at < 0)
            return false;

        if (_words[at].Contains('='))
            throw new CommandUsageException($"--{name} takes no value");

        _used[at] = true;
        return true;
    }

    public string? Option(string name)
    {
        var at = FindOption(name);
        if (at < 0)
            return null;

        _used[at] = true;
        var word = _words[at];
        var equals = word.IndexOf('=');
        if (equals > 0)
            return word[(equals + 1)..];

        if (at + 1 >= _words.Count || _used[at + 1])
            throw new CommandUsageException($"--{name} needs a value");

        _used[at + 1] = true;
        return _words[at + 1];
    }

    public Guid? GuidOption(string name)
    {
        var text = Option(name);
        return text is null ? null : ParseGuid($"--{name}", text);
    }

    // a positive whole number, e.g. --limit 20
    public int? Int(string name)
    {
        var text = Option(name);
        if (text is null)
            return null;

        if (!int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var value) || value <= 0)
            throw new CommandUsageException($"--{name} takes a positive whole number, not {text}");

        return value;
    }

    // a local time of this computer, e.g. --expires-at "2026-12-31 18:00", given back in UTC
    public DateTime? TimeOption(string name)
    {
        var text = Option(name);
        if (text is null)
            return null;

        if (!DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal | DateTimeStyles.AdjustToUniversal,
                out var time))
            throw new CommandUsageException($"--{name} takes a time like \"2026-12-31 18:00\", not {text}");

        return time;
    }

    public string RequiredText(string what)
    {
        return NextPositional() ?? throw new CommandUsageException($"missing <{what}>");
    }

    public string? OptionalText()
    {
        return NextPositional();
    }

    public Guid RequiredGuid(string what)
    {
        return ParseGuid($"<{what}>", RequiredText(what));
    }

    public bool OnOff(string what)
    {
        return RequiredText(what).ToLowerInvariant() switch
        {
            "on" => true,
            "off" => false,
            var other => throw new CommandUsageException($"<{what}> is on or off, not {other}")
        };
    }

    // every word left, joined with single spaces, e.g. the text of a message typed without quotes
    public string Rest(string what)
    {
        var words = new List<string>();
        while (NextPositional(includeOptions: true) is { } word)
            words.Add(word);

        return words.Count > 0 ? string.Join(' ', words) : throw new CommandUsageException($"missing <{what}>");
    }

    // nothing may be left after the command read what it takes
    public void End()
    {
        var left = _words.Where((_, i) => !_used[i]).ToList();
        if (left.Count == 0)
            return;

        var option = left.FirstOrDefault(w => w.StartsWith("--", StringComparison.Ordinal));
        throw new CommandUsageException(option != null ? $"unknown option {option}" : $"too many arguments: {string.Join(' ', left)}");
    }

    private int FindOption(string name)
    {
        var plain = "--" + name;
        for (var i = 0; i < _words.Count; i++)
        {
            var word = _words[i];
            if (!_used[i] && (string.Equals(word, plain, StringComparison.OrdinalIgnoreCase)
                              || word.StartsWith(plain + "=", StringComparison.OrdinalIgnoreCase)))
                return i;
        }

        return -1;
    }

    private string? NextPositional(bool includeOptions = false)
    {
        for (var i = 0; i < _words.Count; i++)
        {
            if (_used[i])
                continue;

            if (!includeOptions && _words[i].StartsWith("--", StringComparison.Ordinal))
                throw new CommandUsageException($"unknown option {_words[i]}");

            _used[i] = true;
            return _words[i];
        }

        return null;
    }

    private static Guid ParseGuid(string what, string text)
    {
        return Guid.TryParse(text, out var id) ? id : throw new CommandUsageException($"{what} is not an id: {text}");
    }
}
