namespace Dara.Api.IntegrationTests.Hosting;

// the fields of a form and its file; every request needs its own content
public sealed record FormContent(IReadOnlyDictionary<string, string> Fields, string? FileField = null, byte[]? File = null)
{
    public MultipartFormDataContent ToContent()
    {
        var content = new MultipartFormDataContent();
        foreach (var (name, value) in Fields)
            content.Add(new StringContent(value), name);
        if (File is not null)
            content.Add(new ByteArrayContent(File), FileField!, "plugin.dll");

        return content;
    }
}
