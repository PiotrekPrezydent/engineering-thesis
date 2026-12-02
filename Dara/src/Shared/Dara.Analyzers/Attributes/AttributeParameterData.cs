using System;

namespace Dara.Analyzers.Attributes;

public record AttributeParameterData(Type ParameterType, string ParameterName, bool IsOptional = false)
{
    public object DefaultValue { get; set; }
}