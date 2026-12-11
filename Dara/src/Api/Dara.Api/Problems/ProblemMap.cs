using Dara.BuildingBlocks.Domain.Rules;

namespace Dara.Api.Problems;

// which refusal of a module becomes which answer: a broken rule or an exception of a module gets a status and a code,
// a violated unique index of a module its own code; every module adds its part (Modules/*/<Module>Problems.cs). A
// broken rule outside the map stays 400 rule_broken with the name of the rule
public sealed class ProblemMap
{
    private readonly Dictionary<Type, ProblemEntry> _rules = new();
    private readonly Dictionary<Type, ExceptionEntry> _exceptions = new();
    private readonly Dictionary<string, string> _uniqueIndexes = new(StringComparer.OrdinalIgnoreCase);

    public ProblemMap Rule<TRule>(int status, string code) where TRule : IBusinessRule
    {
        _rules.Add(typeof(TRule), new ProblemEntry(status, code));
        return this;
    }

    // extensions: extra fields of the answer read from the exception (e.g. the problems of a rejected plugin file)
    public ProblemMap Exception<TException>(int status, string code, Func<TException, IDictionary<string, object?>>? extensions = null)
        where TException : Exception
    {
        _exceptions.Add(typeof(TException), new ExceptionEntry(new ProblemEntry(status, code),
            extensions is null ? null : exception => extensions((TException)exception)));
        return this;
    }

    // 409 with the code of the module when two requests race for the same key of its unique index
    public ProblemMap UniqueIndex(string indexName, string code)
    {
        _uniqueIndexes.Add(indexName, code);
        return this;
    }

    public ProblemEntry? FindRule(IBusinessRule rule)
    {
        return _rules.GetValueOrDefault(rule.GetType());
    }

    // the exception type itself, then its base types: a module may map one base for several exceptions
    public (ProblemEntry Problem, IDictionary<string, object?>? Extensions)? FindException(Exception exception)
    {
        for (var type = exception.GetType(); type is not null && type != typeof(Exception); type = type.BaseType)
        {
            if (_exceptions.TryGetValue(type, out var entry))
                return (entry.Problem, entry.Extensions?.Invoke(exception));
        }

        return null;
    }

    public string? FindUniqueIndexCode(string? indexName)
    {
        return indexName is not null && _uniqueIndexes.TryGetValue(indexName, out var code) ? code : null;
    }

    public sealed record ProblemEntry(int Status, string Code);

    private sealed record ExceptionEntry(ProblemEntry Problem, Func<Exception, IDictionary<string, object?>>? Extensions);
}
