using Dara.Clients.Web.Components.Session;

namespace Dara.Clients.Web.UnitTests.Session;

// where the login page goes back to: the address comes from the link, so it may only be a page of the panel
public class LoginReturnTests
{
    [Theory]
    [InlineData("/my/groups")]
    [InlineData("/my/groups/7c9e6679-7425-40de-944b-e07fc1f90ae7?tab=runs")]
    public void PageOfTheAccountOpensAgain(string address)
    {
        Assert.Equal(address, LoginForm.SafeReturn(address));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("https://evil.example/my/groups")]
    [InlineData("//evil.example/my/groups")]
    [InlineData("/my//evil.example")]
    [InlineData(@"/my/\evil.example")]
    [InlineData("javascript:alert(1)")]
    [InlineData("/login")]
    public void AnyOtherAddressOpensTheStartPage(string? address)
    {
        Assert.Equal("/", LoginForm.SafeReturn(address));
    }
}
