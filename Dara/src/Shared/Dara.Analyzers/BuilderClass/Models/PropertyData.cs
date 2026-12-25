#nullable enable

using System.Linq;
using Dara.Analyzers.Common;
using Dara.Analyzers.Extensions;
using Microsoft.CodeAnalysis.CSharp;

namespace Dara.Analyzers.BuilderClass.Models;

public record PropertyData(
    string Name,
    TypeData Type,
    EquatableArray<PropertyAttributeData> Attributes)
{
    public string NameAsParameter
    {
        get
        {
            var name = Name.FirstCharToLower();
            return SyntaxFacts.GetKeywordKind(name) == SyntaxKind.None ? name : "@" + name;
        }
    }
    
    public virtual bool Equals(PropertyData? other)
    {
        return Name == other?.Name &&
               Type == other?.Type &&
               Attributes.SequenceEqual(other?.Attributes);
    }
    
    public override int GetHashCode()
    {
        int hash = Name.GetHashCode() ^ Type.GetHashCode();
        foreach (var atr in Attributes)
        {
            hash ^= atr.GetHashCode();
        }

        return hash;
    }
}