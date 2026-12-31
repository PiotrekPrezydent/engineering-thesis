using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Dara.DevTools.Interaction;
using Dara.DevTools.Plugins;

namespace Dara.DevTools.UnitTests;

public class PluginTests
{
    public enum Color
    {
        Warm,
        Cold
    }

    public class Lamp
    {
        [Description("Sets a lamp")]
        public string Set([AllowedValues("kitchen", "hall")] string room, [Range(1, 100)] int percent, Color color = Color.Warm, bool on = true)
        {
            return $"{room} {percent} {color} {on}";
        }

        public async Task<int> CountAsync(int start)
        {
            await Task.Yield();
            return start + 1;
        }

        public Task WaitAsync(int seconds, CancellationToken cancellationToken)
        {
            return Task.Delay(TimeSpan.FromSeconds(seconds), cancellationToken);
        }

        public void Fail()
        {
            throw new InvalidOperationException("no lamp");
        }

        public void Twice(int a)
        {
        }

        public void Twice(string a)
        {
        }

        public int Brightness { get; set; }
    }

    [Fact]
    public void CancellationTokenOfAMethodIsNotAskedFor()
    {
        var method = typeof(Lamp).GetMethod(nameof(Lamp.WaitAsync))!;

        var values = new ArgumentReader(new Prompt(new StringReader("5"), TextWriter.Null)).Read(method);

        Assert.Equal([5, CancellationToken.None], values);
    }

    [Fact]
    public void FunctionsAreTheMethodsWithOneOverloadWithoutProperties()
    {
        var names = PluginCatalog.FunctionsOf([typeof(Lamp)]).Select(f => f.Name);

        Assert.Equal(["Lamp.CountAsync", "Lamp.Fail", "Lamp.Set", "Lamp.WaitAsync"], names);
    }

    [Fact]
    public void ArgumentsComeFromTheChoicesTheAttributesAllow()
    {
        // hall (2nd allowed value), 150 is out of range so 40, Cold (2nd enum value), false (2nd of true/false)
        var prompt = new Prompt(new StringReader(string.Join(System.Environment.NewLine, "2", "150", "40", "2", "2")), new StringWriter());

        var arguments = new ArgumentReader(prompt).Read(typeof(Lamp).GetMethod(nameof(Lamp.Set))!);

        Assert.Equal(["hall", 40, Color.Cold, false], arguments!);
    }

    [Fact]
    public async Task ResultOfAnAwaitedFunctionIsJson()
    {
        var function = Function(nameof(Lamp.CountAsync));

        var outcome = await FunctionCall.InvokeAsync(function, [41]);

        Assert.True(outcome.Succeeded);
        Assert.Equal("42", outcome.Text);
    }

    [Fact]
    public async Task ExceptionOfTheFunctionIsItsError()
    {
        var outcome = await FunctionCall.InvokeAsync(Function(nameof(Lamp.Fail)), []);

        Assert.False(outcome.Succeeded);
        Assert.Equal("InvalidOperationException: no lamp", outcome.Text);
    }

    [Fact]
    public void TextIsConvertedToTheTypeOfTheParameter()
    {
        Assert.Equal(12, ArgumentReader.Convert("12", typeof(int)));
        Assert.Equal(Color.Cold, ArgumentReader.Convert("cold", typeof(Color)));
        Assert.Equal(new[] { 1, 2 }, ArgumentReader.Convert("[1,2]", typeof(int[])));
    }

    private static PluginFunction Function(string name)
    {
        return PluginCatalog.FunctionsOf([typeof(Lamp)]).Single(f => f.Method.Name == name);
    }
}
