using System.Reflection;
using Dara.Plugins.RoomComputer.Guards;

namespace Dara.Plugins.UnitTests;

public class RoomComputerTests
{
    private const string Hosts = "slides.example.com, *.school.org,192.168.1.20";

    [Theory]
    [InlineData("https://slides.example.com/talk")]
    [InlineData("http://SLIDES.example.com")]
    [InlineData("https://physics.school.org/1")]
    [InlineData("http://192.168.1.20:8080/")]
    public void PresentationOpensFromTheHostsOfTheInstallation(string address)
    {
        Assert.Null(Record.Exception(() => new HostAllowList(Hosts).Check(new Uri(address))));
    }

    // the address comes from the model
    [Theory]
    [InlineData("https://example.com")]
    [InlineData("https://slides.example.com.evil.org")]
    [InlineData("https://evilschool.org")]
    [InlineData("https://school.org")]
    [InlineData("https://slides.example.com@evil.org")]
    [InlineData("file:///C:/Windows/System32/calc.exe")]
    // a program from a share of an allowed host
    [InlineData("file://slides.example.com/share/run.exe")]
    [InlineData("ms-settings:privacy")]
    public void AnyOtherAddressIsRefused(string address)
    {
        Assert.Throws<InvalidOperationException>(() => new HostAllowList(Hosts).Check(new Uri(address)));
    }

    [Fact]
    public void InstallationWithoutHostsOpensNothing()
    {
        Assert.Throws<InvalidOperationException>(() => new HostAllowList("").Check(new Uri("https://slides.example.com")));
    }

    [Fact]
    public void ShutdownNeedsThePermissionOfTheInstallation()
    {
        var computer = new RoomComputer.Functions.RoomComputer();

        Assert.Throws<InvalidOperationException>(() => computer.ScheduleShutdown(new TimeOnly(18, 0)));
        Assert.Throws<InvalidOperationException>(() => computer.CancelShutdown());

        Assert.Contains("shutdown at 18:00", computer.ScheduleShutdown(new TimeOnly(18, 0), allowShutdown: true, simulate: true));
    }

    // read from the metadata: with another default a call would lock or turn off the computer that runs the tests
    [Fact]
    public void WithoutSettingsOfTheInstallationEveryFunctionOnlyReports()
    {
        var switches = typeof(RoomComputer.Functions.RoomComputer)
            .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Select(m => m.GetParameters().Single(p => p.Name == "simulate"))
            .ToList();

        Assert.NotEmpty(switches);
        Assert.All(switches, p => Assert.Equal(true, p.DefaultValue));
    }
}
