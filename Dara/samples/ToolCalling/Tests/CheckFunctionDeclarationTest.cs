using System.Text.Json;
using ToolCalling.Plugins;
using Microsoft.Extensions.AI;

namespace ToolCalling.Tests;

public class CheckFunctionDeclarationTest : ITest
{
    public Task Run(string api)
    {
        var jsonOptions = new JsonSerializerOptions { WriteIndented = true };
        var funcs = new List<AIFunction>
        {
            AIFunctionFactory.Create(M1),
            //AIFunctionFactory.Create(M2),
            //AIFunctionFactory.Create(M3)
        };

        foreach (var func in funcs)
        {
            Console.WriteLine(JsonSerializer.Serialize(func.AsDeclarationOnly(), jsonOptions));
        }

        return Task.CompletedTask;
    }

    public int B;
    public int C  { get; set; }

    MyEnum[] M1(CheckFunctionDeclarationTest dd = default!)
    {
        return Array.Empty<MyEnum>();
    }

    enum MyEnum
    {
        Value1,
        Value2,
        Value3
    }

    public void M2(string[] args)
    {
        
    }

    public void M3(FunctionData[] args)
    {
        
    }
    
    
}