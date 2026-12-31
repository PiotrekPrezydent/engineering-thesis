using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;

namespace Dara.Modules.Plugins.IntegrationTests;

// a plugin .dll no compiler would write: class Plugin with the method Do(value), whose parts the test sets by hand
internal sealed class HandmadeAssembly
{
    public static readonly EntityHandle Plugin = MetadataTokens.TypeDefinitionHandle(2);
    public static readonly EntityHandle Second = MetadataTokens.TypeDefinitionHandle(3);

    // element types of a signature (ecma-335, II.23.1.16)
    public const byte Int = 0x08, Class = 0x12, TypeParameter = 0x13, GenericInstance = 0x15, Array = 0x1d, Modifier = 0x20, BoxedObject = 0x51;

    private readonly MetadataBuilder _metadata = new();
    private readonly AssemblyReferenceHandle _runtime;

    public HandmadeAssembly()
    {
        _metadata.AddModule(0, _metadata.GetOrAddString("Handmade.dll"), _metadata.GetOrAddGuid(Guid.NewGuid()), default, default);
        _metadata.AddAssembly(_metadata.GetOrAddString("Handmade"), new Version(1, 0), default, default, 0, AssemblyHashAlgorithm.Sha1);
        _runtime = _metadata.AddAssemblyReference(_metadata.GetOrAddString("System.Runtime"), new Version(10, 0), default, default, default, default);
        Object = Reference(_runtime, "System", "Object");
        PluginBase = Object;
        Parameter.WriteByte(Int);
    }

    public EntityHandle Object { get; }
    public EntityHandle PluginBase { get; set; }
    // null leaves the second class out
    public EntityHandle? SecondBase { get; set; }
    public bool SecondIsGeneric { get; set; }
    // the class around the second one
    public EntityHandle? SecondIsIn { get; set; }
    public BlobBuilder Parameter { get; private set; } = new();
    // the value of [DefaultValue] of the parameter
    public BlobBuilder? DefaultValue { get; set; }

    public EntityHandle Reference(EntityHandle scope, string @namespace, string name)
    {
        return _metadata.AddTypeReference(scope, _metadata.GetOrAddString(@namespace), _metadata.GetOrAddString(name));
    }

    public EntityHandle Specification(params byte[] signature) => _metadata.AddTypeSpecification(_metadata.GetOrAddBlob(signature));

    public void SetParameter(params byte[] type)
    {
        Parameter = new BlobBuilder();
        Parameter.WriteBytes(type);
    }

    // a type inside a signature
    public static byte Token(EntityHandle type) => checked((byte)CodedIndex.TypeDefOrRefOrSpec(type));

    public byte[] Build()
    {
        var firstField = MetadataTokens.FieldDefinitionHandle(1);
        var firstMethod = MetadataTokens.MethodDefinitionHandle(1);
        var afterMethods = MetadataTokens.MethodDefinitionHandle(3);
        _metadata.AddTypeDefinition(default, default, _metadata.GetOrAddString("<Module>"), default, firstField, firstMethod);
        _metadata.AddTypeDefinition(TypeAttributes.Public, default, _metadata.GetOrAddString("Plugin"), PluginBase, firstField, firstMethod);
        if (SecondBase is { } secondBase)
        {
            var visibility = SecondIsIn is null ? TypeAttributes.Public : TypeAttributes.NestedPublic;
            var second = _metadata.AddTypeDefinition(visibility, default, _metadata.GetOrAddString("Second"), secondBase, firstField, afterMethods);
            if (SecondIsGeneric)
                _metadata.AddGenericParameter(second, 0, _metadata.GetOrAddString("T"), 0);
            if (SecondIsIn is { } outer)
                _metadata.AddNestedType(second, (TypeDefinitionHandle)outer);
        }

        var code = new BlobBuilder();
        var nothing = new InstructionEncoder(new BlobBuilder());
        nothing.OpCode(ILOpCode.Ret);
        var body = new MethodBodyStreamEncoder(code).AddMethodBody(nothing);
        var parameter = MetadataTokens.ParameterHandle(1);
        _metadata.AddMethodDefinition(MethodAttributes.Public | MethodAttributes.SpecialName | MethodAttributes.RTSpecialName, 0,
            _metadata.GetOrAddString(".ctor"), Method(0, []), body, parameter);
        _metadata.AddMethodDefinition(MethodAttributes.Public, 0, _metadata.GetOrAddString("Do"), Method(1, Parameter.ToArray()), body, parameter);
        _metadata.AddParameter(0, _metadata.GetOrAddString("value"), 1);

        if (DefaultValue is not null)
        {
            var attribute = Reference(_runtime, "System.ComponentModel", "DefaultValueAttribute");
            var constructor = _metadata.AddMemberReference(attribute, _metadata.GetOrAddString(".ctor"), Method(1, [0x1c]));
            _metadata.AddCustomAttribute(parameter, constructor, _metadata.GetOrAddBlob(DefaultValue));
        }

        var image = new BlobBuilder();
        new ManagedPEBuilder(PEHeaderBuilder.CreateLibraryHeader(), new MetadataRootBuilder(_metadata, suppressValidation: true), code).Serialize(image);
        return image.ToArray();
    }

    // an instance method that returns nothing
    private BlobHandle Method(byte count, byte[] parameters)
    {
        var signature = new BlobBuilder();
        signature.WriteBytes(new byte[] { 0x20, count, 0x01 });
        signature.WriteBytes(parameters);
        return _metadata.GetOrAddBlob(signature);
    }
}
