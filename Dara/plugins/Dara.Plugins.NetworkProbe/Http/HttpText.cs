using System.Net;

namespace Dara.Plugins.NetworkProbe.Http;

// the answer of an allowed host: the address after redirects, the status, the media type, the text and whether it was cut
internal sealed record HttpText(Uri Address, HttpStatusCode Status, string? MediaType, string Text, bool Cut, TimeSpan Elapsed);
