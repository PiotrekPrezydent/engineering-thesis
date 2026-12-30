namespace Dara.BuildingBlocks.Infrastructure.Outbound;

// for a client whose library reads the answers itself: no answer brings more than the allowed bytes into the memory
public sealed class ResponseLimitHandler : DelegatingHandler
{
    private readonly long _maxBytes;

    public ResponseLimitHandler(HttpMessageHandler inner, long maxBytes)
        : base(inner)
    {
        _maxBytes = maxBytes;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var response = await base.SendAsync(request, cancellationToken);
        try
        {
            // disposing the new content ends the old one through its stream
            var content = new StreamContent(new LimitedStream(await response.Content.ReadAsStreamAsync(cancellationToken), _maxBytes));
            foreach (var (name, values) in response.Content.Headers)
                content.Headers.TryAddWithoutValidation(name, values);

            response.Content = content;
            return response;
        }
        catch
        {
            response.Dispose();
            throw;
        }
    }
}
