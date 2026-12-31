using System.Collections.Immutable;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Runtime.InteropServices;

namespace Dara.Modules.Plugins.Infrastructure.Releases;

// what MetadataLoadContext does not check: it follows types that lead to themselves without end and reads nested ones by
// recursion, and an overflow of the stack cannot be caught, it ends the server. No compiler writes such a file. Only the
// tables are read here, with chains of a limited length
internal static class AssemblyShape
{
    private const int MaxRows = 50_000;
    // each level of nesting takes at least one byte of a signature; the stack ends somewhere above 3000 levels
    private const int MaxSignatureBytes = 1000;
    // the same for the values of attributes, where a level takes at least two bytes
    private const int MaxAttributeBytes = 10_000;
    private const int MaxChain = 100;

    // null when the file can be read safely
    public static string? FindProblem(byte[] assembly)
    {
        using var file = new PEReader(ImmutableCollectionsMarshal.AsImmutableArray(assembly));
        var metadata = file.GetMetadataReader();

        // one long text can belong to every row, so the number of rows limits the time
        if (Enum.GetValues<TableIndex>().Any(table => metadata.GetTableRowCount(table) > MaxRows))
        {
            return $"the file has more than {MaxRows} types, methods or other parts of one kind";
        }

        var signatures = TypeSpecifications(metadata).Select(s => s.Signature).Concat(MemberSignatures(metadata));
        if (signatures.Any(signature => metadata.GetBlobReader(signature).Length > MaxSignatureBytes))
        {
            return $"a signature is longer than {MaxSignatureBytes} bytes";
        }

        if (metadata.CustomAttributes.Any(a => metadata.GetBlobReader(metadata.GetCustomAttribute(a).Value).Length > MaxAttributeBytes))
        {
            return $"an attribute is longer than {MaxAttributeBytes} bytes";
        }

        return SignaturesAreSimple(metadata) && ChainsEnd(metadata) ? null : $"types lead to themselves or are nested deeper than {MaxChain} times";
    }

    private static IEnumerable<BlobHandle> MemberSignatures(MetadataReader metadata)
    {
        return metadata.MethodDefinitions.Select(m => metadata.GetMethodDefinition(m).Signature)
            .Concat(metadata.FieldDefinitions.Select(f => metadata.GetFieldDefinition(f).Signature))
            .Concat(metadata.PropertyDefinitions.Select(p => metadata.GetPropertyDefinition(p).Signature))
            .Concat(metadata.MemberReferences.Select(m => metadata.GetMemberReference(m).Signature));
    }

    private static IEnumerable<TypeSpecification> TypeSpecifications(MetadataReader metadata)
    {
        return Enumerable.Range(1, metadata.GetTableRowCount(TableIndex.TypeSpec))
            .Select(row => metadata.GetTypeSpecification(MetadataTokens.TypeSpecificationHandle(row)));
    }

    // a signature may name another one, also itself, only in a modifier
    private static bool SignaturesAreSimple(MetadataReader metadata)
    {
        var types = new NamedType();
        var decoder = new SignatureDecoder<EntityHandle, object?>(types, metadata, null);

        foreach (var signature in MemberSignatures(metadata))
        {
            var reader = metadata.GetBlobReader(signature);
            var kind = reader.ReadSignatureHeader().Kind;
            reader.Reset();

            // a property is written like a method; any other kind is an error of the decoder
            if (kind == SignatureKind.Field)
            {
                decoder.DecodeFieldSignature(ref reader);
            }
            else
            {
                decoder.DecodeMethodSignature(ref reader);
            }
        }

        foreach (var specification in TypeSpecifications(metadata))
        {
            specification.DecodeSignature(types, null);
        }

        return !types.HasNestedSpecification;
    }

    private static bool ChainsEnd(MetadataReader metadata)
    {
        var typeCount = metadata.TypeDefinitions.Count;

        return AllEnd(typeCount, row => BaseOf(metadata, metadata.GetTypeDefinition(MetadataTokens.TypeDefinitionHandle(row)).BaseType))
            && AllEnd(typeCount, row => MetadataTokens.GetRowNumber(metadata.GetTypeDefinition(MetadataTokens.TypeDefinitionHandle(row)).GetDeclaringType()))
            && AllEnd(metadata.TypeReferences.Count, row => ScopeOf(metadata.GetTypeReference(MetadataTokens.TypeReferenceHandle(row)).ResolutionScope));
    }

    // the row of the next type of this file, 0 when there is none
    private static int BaseOf(MetadataReader metadata, EntityHandle baseType)
    {
        if (baseType.Kind == HandleKind.TypeSpecification)
        {
            baseType = metadata.GetTypeSpecification((TypeSpecificationHandle)baseType).DecodeSignature(new NamedType(), null);
            // an array or a parameter of the type itself
            if (baseType.IsNil)
            {
                throw new BadImageFormatException("the base of a type is not a class");
            }
        }

        return baseType.Kind == HandleKind.TypeDefinition ? MetadataTokens.GetRowNumber(baseType) : 0;
    }

    private static int ScopeOf(EntityHandle scope)
    {
        return scope.Kind switch
        {
            HandleKind.TypeReference => MetadataTokens.GetRowNumber(scope),
            HandleKind.AssemblyReference => 0,
            // a type of this file under a second name, which hides where it leads
            _ => throw new BadImageFormatException("a referenced type is not from another assembly")
        };
    }

    private static bool AllEnd(int count, Func<int, int> next)
    {
        // how many types follow each one, itself included; 0 for one not visited yet and for the end
        var lengths = new int[count + 1];
        var path = new Stack<int>();

        for (var start = 1; start <= count; start++)
        {
            var row = start;
            for (; lengths[row] == 0 && row != 0; row = next(row))
            {
                if (path.Count == MaxChain)
                {
                    return false;
                }

                path.Push(row);
            }

            var length = lengths[row];
            while (path.TryPop(out var passed))
            {
                lengths[passed] = ++length;
            }

            if (length > MaxChain)
            {
                return false;
            }
        }

        return true;
    }

    // gives the class a signature names, List<> for List<int>, and nothing for any other type
    private sealed class NamedType : ISignatureTypeProvider<EntityHandle, object?>
    {
        public bool HasNestedSpecification { get; private set; }

        public EntityHandle GetTypeFromDefinition(MetadataReader reader, TypeDefinitionHandle handle, byte rawTypeKind) => handle;
        public EntityHandle GetTypeFromReference(MetadataReader reader, TypeReferenceHandle handle, byte rawTypeKind) => handle;
        public EntityHandle GetGenericInstantiation(EntityHandle genericType, ImmutableArray<EntityHandle> typeArguments) => genericType;

        public EntityHandle GetTypeFromSpecification(MetadataReader reader, object? genericContext, TypeSpecificationHandle handle, byte rawTypeKind)
        {
            HasNestedSpecification = true;
            return default;
        }

        public EntityHandle GetArrayType(EntityHandle elementType, ArrayShape shape) => default;
        public EntityHandle GetByReferenceType(EntityHandle elementType) => default;
        public EntityHandle GetFunctionPointerType(MethodSignature<EntityHandle> signature) => default;
        public EntityHandle GetGenericMethodParameter(object? genericContext, int index) => default;
        public EntityHandle GetGenericTypeParameter(object? genericContext, int index) => default;
        public EntityHandle GetModifiedType(EntityHandle modifier, EntityHandle unmodifiedType, bool isRequired) => default;
        public EntityHandle GetPinnedType(EntityHandle elementType) => default;
        public EntityHandle GetPointerType(EntityHandle elementType) => default;
        public EntityHandle GetPrimitiveType(PrimitiveTypeCode typeCode) => default;
        public EntityHandle GetSZArrayType(EntityHandle elementType) => default;
    }
}
