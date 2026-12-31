using System.Text.Json;
using Microsoft.Extensions.AI;

namespace ToolCalling.Tests;

public class CheckFunctionDeclarationTest : ITest
{
    public Task Run(string api)
    {
        var jsonOptions = new JsonSerializerOptions { WriteIndented = true };
        var funcs = new List<AIFunction>
        {
            AIFunctionFactory.Create(M1)
        };

        foreach (var func in funcs)
        {
            Console.WriteLine(JsonSerializer.Serialize(func.AsDeclarationOnly(), jsonOptions));
        }

        return Task.CompletedTask;
    }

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
}
