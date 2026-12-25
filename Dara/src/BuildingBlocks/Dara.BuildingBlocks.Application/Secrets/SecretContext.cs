namespace Dara.BuildingBlocks.Application.Secrets;

// where a secret belongs: the kind of the secret, the account and the record that keeps it. None of them may change later,
// the text would not be readable any more
public record SecretContext(string Purpose, Guid OwnerId, Guid RecordId);
