namespace Dara.Plugins.NetworkProbe.Http;

// the answer of an allowed host: the address after redirects, its media type, the text and whether it was cut
internal sealed record HttpText(Uri Address, string? MediaType, string Text, bool Cut, TimeSpan Elapsed);
