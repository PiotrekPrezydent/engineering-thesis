#nullable enable

using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Dara.Analyzers.Attributes;
using Dara.Analyzers.BuilderClass.Models;
using Dara.Analyzers.Common;
using Dara.Analyzers.Diagnostics;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Dara.Analyzers.BuilderClass;

public static class BuilderClassParser
{
    // names for generated code in any namespace, the same text for the same type
    private static readonly SymbolDisplayFormat TypeNameFormat =
        SymbolDisplayFormat.FullyQualifiedFormat.WithGlobalNamespaceStyle(SymbolDisplayGlobalNamespaceStyle.Omitted);

    public static bool IsClassTarget(SyntaxNode node, CancellationToken ct) => node is ClassDeclarationSyntax or RecordDeclarationSyntax;

    public static BuilderClassResult? Parse(GeneratorAttributeSyntaxContext ctx, CancellationToken ct)
    {
        if (ctx.TargetSymbol is not INamedTypeSymbol classSymbol)
            return null;

        string className = classSymbol.Name;
        if (GetReasonOfUnsupportedClass(classSymbol, ctx.TargetNode) is { } reason)
            return new BuilderClassResult(null, new[] { DiagnosticInfo.At(classSymbol, BuilderDiagnostics.UnsupportedClass, className, reason) });

        string namespaceName = classSymbol.ContainingNamespace.ToDisplayString(TypeNameFormat);
        var properties = new List<PropertyData>();
        var diagnostics = new List<DiagnosticInfo>();

        foreach (var member in classSymbol.GetMembers())
        {
            ct.ThrowIfCancellationRequested();

            // nothing for a builder to set in the other properties
            if (member is not IPropertySymbol { IsStatic: false, IsIndexer: false, SetMethod: not null } propertySymbol)
                continue;

            if (propertySymbol.SetMethod.IsInitOnly)
            {
                diagnostics.Add(DiagnosticInfo.At(propertySymbol, BuilderDiagnostics.UnsupportedProperty, className, propertySymbol.Name,
                    "an init property can be set only when the object is created"));
                continue;
            }

            properties.Add(ParsePropertySymbol(propertySymbol, diagnostics));
        }

        return new BuilderClassResult(new BuilderClassSpecification(namespaceName, className, properties.ToArray()), diagnostics.ToArray());
    }

    // the builder is a nested class of the other part of the class, which gets a private constructor without parameters
    static string? GetReasonOfUnsupportedClass(INamedTypeSymbol symbol, SyntaxNode node)
    {
        if (symbol.IsRecord)
            return "it is a record";
        if (symbol.ContainingType is not null)
            return "it is nested in another type";
        if (symbol.ContainingNamespace.IsGlobalNamespace)
            return "it has no namespace";
        if (symbol.IsGenericType)
            return "it is generic";
        if (symbol.IsStatic || symbol.IsAbstract)
            return "it is static or abstract";
        if (node is ClassDeclarationSyntax declaration && !declaration.Modifiers.Any(SyntaxKind.PartialKeyword))
            return "it is not partial";
        if (symbol.InstanceConstructors.Any(c => !c.IsImplicitlyDeclared && c.Parameters.IsEmpty))
            return "it has its own constructor without parameters";
        if (symbol.GetMembers().FirstOrDefault(m => m is IPropertySymbol { IsRequired: true } or IFieldSymbol { IsRequired: true }) is { } required)
            return $"{required.Name} is required, but the builder creates the object before it knows the values";

        return null;
    }

    static PropertyData ParsePropertySymbol(IPropertySymbol propertySymbol, List<DiagnosticInfo> diagnostics)
    {
        var propName = propertySymbol.Name;
        var propTypeData = ParseTypeData(propertySymbol.Type);

        var propAttributes = propertySymbol.GetAttributes();
        var collectedAttributes = new List<PropertyAttributeData>();

        foreach (var attr in propAttributes)
        {
            if (attr.AttributeClass is null)
                continue;

            if (attr.AttributeClass.Name == AttributeNames.ObsoleteMethodOnRepeatedTypeAttributeName)
            {
                if(attr.ConstructorArguments.Length != 1)
                    continue;

                if(attr.ConstructorArguments[0].Value is not ITypeSymbol argTypeSymbol)
                    continue;

                var argTypeData = ParseTypeData(argTypeSymbol);
                if (GetReasonOfInvalidRepeatedType(propTypeData, argTypeSymbol, argTypeData) is { } reason)
                {
                    diagnostics.Add(DiagnosticInfo.At(propertySymbol, BuilderDiagnostics.InvalidRepeatedType, propName, argTypeData.FullName, reason));
                    continue;
                }

                collectedAttributes.Add(new ObsoleteMethodOnRepeatedTypeAttributeData(argTypeData));
            }
        }

        return new PropertyData(propName,propTypeData,collectedAttributes.ToArray());
    }

    static string? GetReasonOfInvalidRepeatedType(TypeData propertyType, ITypeSymbol repeatedType, TypeData repeatedTypeData)
    {
        var placement = propertyType.GetPlacementInfoForType(repeatedTypeData);
        if (placement is null)
            return $"it is not a part of {propertyType.FullName}";

        // the method of a collection has no constraint of this type
        if (propertyType is GenericTypeData { IsCollection: true })
            return null;

        if (repeatedType.IsSealed || repeatedType.IsValueType || repeatedType is not INamedTypeSymbol
            || repeatedType.SpecialType == SpecialType.System_Object)
            return "it cannot be a constraint of a type parameter";

        // the generated method assigns for example ITypeKey<TContext> to ITypeKey<DbContext>
        for (var current = placement; current.ParentInfo is { Data: GenericTypeData parent }; current = current.ParentInfo)
        {
            var parameter = parent.TypeParameters[current.GenericParameterIndex];
            if (!parameter.IsCovariant)
                return $"the type parameter of {parent.FullNameWithoutArguments} is not covariant";
            if (current == placement && repeatedType.TypeKind == TypeKind.Interface && !parameter.Constraints.HasFlag(GenericConstraints.Class))
                return $"an interface needs the class constraint on the type parameter of {parent.FullNameWithoutArguments}";
        }

        return null;
    }

    static TypeData ParseTypeData(ITypeSymbol typeSymbol)
    {
        var satisfiedGenericConstraints = GetSatisfiedGenericConstraintsForSymbol(typeSymbol);

        // an array, a pointer or dynamic
        if (typeSymbol is not INamedTypeSymbol namedTypeSymbol)
            return new SimpleTypeData(typeSymbol.ToDisplayString(TypeNameFormat), "", satisfiedGenericConstraints);

        string typeName = typeSymbol.Name;
        string typeNamespace = GetContainerName(typeSymbol);

        // a type nested in a generic one is generic too, but its own name has no arguments
        if(namedTypeSymbol.TypeArguments.IsEmpty)
            return new SimpleTypeData(typeName, typeNamespace, satisfiedGenericConstraints);

        var args = namedTypeSymbol.TypeArguments;
        var pars = namedTypeSymbol.TypeParameters;

        var argsData = new List<TypeData>();
        var parsData = new List<GenericTypeParameterData>();

        for (int i = 0; i < args.Length; i++)
        {
            argsData.Add(ParseTypeData(args[i]));
            parsData.Add(ParseTypeParameterData(pars[i]));
        }

        return new GenericTypeData(typeName, typeNamespace, satisfiedGenericConstraints,argsData.ToArray(),parsData.ToArray());
    }

    static string GetContainerName(ITypeSymbol symbol)
    {
        if (symbol.ContainingType is { } containingType)
            return containingType.ToDisplayString(TypeNameFormat);

        return symbol.ContainingNamespace is null or { IsGlobalNamespace: true } ? "" : symbol.ContainingNamespace.ToDisplayString(TypeNameFormat);
    }

    static GenericConstraints GetSatisfiedGenericConstraintsForSymbol(ITypeSymbol symbol)
    {
        var constraints = GenericConstraints.None;
        
        if (symbol is INamedTypeSymbol namedTypeSymbol)
        {
            if(namedTypeSymbol.Constructors.Any(e=>e.DeclaredAccessibility == Accessibility.Public && e.Parameters.IsEmpty))
                constraints |= GenericConstraints.New;
        }
        
        if (symbol.IsReferenceType && symbol.TypeKind != TypeKind.Interface)
            constraints |= GenericConstraints.Class;
        
        if (symbol.NullableAnnotation == NullableAnnotation.NotAnnotated)
            constraints |= GenericConstraints.NotNull;
        
        if (symbol.IsUnmanagedType)
            constraints |= GenericConstraints.Unmanaged;
        
        if(symbol.IsValueType && symbol.TypeKind == TypeKind.Struct)
            constraints |= GenericConstraints.Struct;
        
        return constraints;
    }

    static GenericTypeParameterData ParseTypeParameterData(ITypeParameterSymbol symbol)
    {
        var constraints = GenericConstraints.None;
        
        if (symbol.HasConstructorConstraint)
            constraints |= GenericConstraints.New;
        
        if(symbol.HasNotNullConstraint)
            constraints |= GenericConstraints.NotNull;
        
        if (symbol.HasReferenceTypeConstraint)
            constraints |= GenericConstraints.Class;
        
        if(symbol.HasUnmanagedTypeConstraint)
            constraints |= GenericConstraints.Unmanaged;
        
        if(symbol.HasValueTypeConstraint)
            constraints |= GenericConstraints.Struct;
        
        var constraintTypes = new List<string>();
        foreach (var type in symbol.ConstraintTypes)
        {
            constraintTypes.Add(type.ToDisplayString());
        }
        
        return new GenericTypeParameterData(constraints, constraintTypes.ToArray(), symbol.Variance == VarianceKind.Out);
    }
}
