namespace Dara.BuildingBlocks.Application.Secrets;

// encrypts what the server must read again (an api key, credentials) before it goes to the database. The text belongs to its
// context: read with another one, for example after a move to the row of another account, it is refused
public interface ISecretProtector
{
    string Protect(string plain, SecretContext context);

    // a CryptographicException for a text it cannot read: damaged, of another context or of a key the server does not have
    string Unprotect(string cipherText, SecretContext context);

    // true for a text of an earlier key, whoever changes its record encrypts it again
    bool IsOutdated(string cipherText);
}
