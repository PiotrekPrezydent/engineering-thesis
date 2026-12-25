using System;
using System.Text;
using Dara.Analyzers.Attributes;
using Dara.Analyzers.BuilderClass;
using Dara.Analyzers.BuilderCollections;
using Dara.Analyzers.Common;
using Dara.Analyzers.Diagnostics;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace Dara.Analyzers.Generators;

[Generator]
public class BuilderSourceGenerator : IIncrementalGenerator
{
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        FileDeclaration[] attributesFiles =
        [
            AttributeClassFileFactory.CreateAttributeFileDeclaration(AttributeClassSpecification.GenerateBuilderAttributeSpecification),
            AttributeClassFileFactory.CreateAttributeFileDeclaration(AttributeClassSpecification.ObsoleteMethodOnRepeatedTypeAttributeClassSpecification)
        ];

        foreach (var file in attributesFiles)
        {
            context.RegisterPostInitializationOutput(ctx =>
                ctx.AddSource(file.FileNameWithSuffix, SourceText.From(file.Text, Encoding.UTF8)));
        }

        FileDeclaration[] builderCollections =
        [
            BuilderCollection.GetFileDeclaration(),
            TypeIgnoringBuilderCollection.GetFileDeclaration()
        ];
        
        foreach (var file in builderCollections)
            context.RegisterPostInitializationOutput(ctx =>
                ctx.AddSource(file.FileNameWithSuffix, SourceText.From(file.Text, Encoding.UTF8)));
        
        
        var results = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                AttributeNames.AttributesNamespace + "." + AttributeNames.GenerateBuilderAttributeName,
                predicate: BuilderClassParser.IsClassTarget,
                transform: BuilderClassParser.Parse
            )
            .Where(static data => data is not null);
        
        // apart, because an edit above the class moves its diagnostics and leaves the builder as it was
        context.RegisterSourceOutput(results.SelectMany(static (result, _) => result.Diagnostics), static (spc, diagnostic) =>
            spc.ReportDiagnostic(diagnostic.ToDiagnostic()));

        var specifications = results.Select(static (result, _) => result.Specification).Where(static specification => specification is not null);
        context.RegisterSourceOutput(specifications, static (spc, source) =>
        {
            try
            {
                var file = BuilderClassFileFactory.GenerateBuilderClassFileDeclaration(source);
                spc.AddSource(file.FileNameWithSuffix, SourceText.From(file.Text, Encoding.UTF8));
            }
            catch (Exception ex)
            {
                spc.ReportDiagnostic(Diagnostic.Create(BuilderDiagnostics.GenerationFailed, Location.None,
                    $"{source.Namespace}.{source.ClassName}", ex.Message));
            }
        });
    }
}
