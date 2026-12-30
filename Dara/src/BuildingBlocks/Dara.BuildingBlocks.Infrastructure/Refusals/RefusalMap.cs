using Dara.BuildingBlocks.Domain.Rules;

namespace Dara.BuildingBlocks.Infrastructure.Refusals;

// what a broken rule, an exception or a violated unique index of a module means to a caller; every module adds its part
// (<Module>Refusals), so the host turns refusals into answers without the rules and indexes of a module
public sealed class RefusalMap
{
    private readonly Dictionary<Type, Refusal> _rules = new();
    private readonly Dictionary<Type, ExceptionEntry> _exceptions = new();
    private readonly Dictionary<string, string> _uniqueIndexes = new(StringComparer.OrdinalIgnoreCase);

    public RefusalMap Rule<TRule>(RefusalKind kind, string code) where TRule : IBusinessRule
    {
        _rules.Add(typeof(TRule), new Refusal(kind, code));
        return this;
    }

    // fields: more fields of the answer read from the exception (e.g. the problems of a rejected plugin file)
    public RefusalMap Exception<TException>(RefusalKind kind, string code, Func<TException, IDictionary<string, object?>>? fields = null)
        where TException : Exception
    {
        _exceptions.Add(typeof(TException), new ExceptionEntry(new Refusal(kind, code),
            fields is null ? null : exception => fields((TException)exception)));
        return this;
    }

    // the second of two requests that race for one key stops on the index; a conflict with the code of the module
    public RefusalMap UniqueIndex(string indexName, string code)
    {
        _uniqueIndexes.Add(indexName, code);
        return this;
    }

    public Refusal? FindRule(IBusinessRule rule)
    {
        return _rules.GetValueOrDefault(rule.GetType());
    }

    // the exception type itself, then its base types: a module may map one base for several exceptions
    public (Refusal Refusal, IDictionary<string, object?>? Fields)? FindException(Exception exception)
    {
        for (var type = exception.GetType(); type is not null && type != typeof(Exception); type = type.BaseType)
        {
            if (_exceptions.TryGetValue(type, out var entry))
                return (entry.Refusal, entry.Fields?.Invoke(exception));
        }

        return null;
    }

    public string? FindUniqueIndexCode(string? indexName)
    {
        return indexName is not null && _uniqueIndexes.TryGetValue(indexName, out var code) ? code : null;
    }

    private sealed record ExceptionEntry(Refusal Refusal, Func<Exception, IDictionary<string, object?>>? Fields);
}
