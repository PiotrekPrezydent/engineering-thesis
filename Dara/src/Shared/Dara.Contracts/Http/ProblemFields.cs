namespace Dara.Contracts.Http;

// extension fields of the problem details of a refused request; a client recognizes a problem by its code, the "type"
// is only a fixed address made of it (/problems/{code})
public static class ProblemFields
{
    public const string Code = "code";
    // the name of the broken rule, next to the code rule_broken
    public const string Rule = "rule";
    // what is wrong with a rejected plugin file, next to the code plugin_rejected
    public const string Problems = "problems";
    public const string TraceId = "traceId";
}
