using System.Text.RegularExpressions;

namespace Dara.Modules.Identity.Domain.Users.Rules;

public partial class LoginMustHaveValidFormatRule : IBusinessRule
{
    public const int MinLength = 3;
    public const int MaxLength = 32;

    private readonly string _normalizedLogin;

    public LoginMustHaveValidFormatRule(string normalizedLogin)
    {
        _normalizedLogin = normalizedLogin;
    }

    public string Message => $"Login must have {MinLength} to {MaxLength} characters: lower case letters, digits, '.', '_' or '-'";

    public bool IsBroken()
    {
        return _normalizedLogin.Length is < MinLength or > MaxLength || !AllowedCharacters().IsMatch(_normalizedLogin);
    }

    // the end of the text, a dollar would let a line break after it
    [GeneratedRegex(@"^[a-z0-9._-]+\z")]
    private static partial Regex AllowedCharacters();
}
