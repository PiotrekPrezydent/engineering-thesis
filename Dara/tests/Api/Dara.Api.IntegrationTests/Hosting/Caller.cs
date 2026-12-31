using System.Net.Http.Headers;
using System.Net.Http.Json;
using Dara.Contracts.Http;
using Dara.Contracts.Identity.Responses;
using Dara.Contracts.Identity.Routes;

namespace Dara.Api.IntegrationTests.Hosting;

// who sends a request: the panel has a cookie, a device a token, a stranger neither. FetchSite and Origin are what the
// browser adds by itself
public sealed record Caller(HttpClient Http)
{
    public string? Cookie { get; init; }
    public string? Token { get; init; }
    public string? ActAs { get; init; }
    public string? FetchSite { get; init; }
    public string? Origin { get; init; }

    // what a proxy in front of the host adds
    public string? ForwardedFor { get; init; }

    // the body goes out only after the server asks for it, so a server that refuses it does not break the connection
    public bool ExpectContinue { get; init; }

    public Caller ActingFor(Guid clientId) => this with { ActAs = clientId.ToString() };

    public Task<Answer> GetAsync(string path) => SendAsync(HttpMethod.Get, path);

    public async Task<T> GetAsync<T>(string path)
    {
        var answer = await GetAsync(path);
        answer.ShouldBe(200);
        return answer.Read<T>();
    }

    public Task<Answer> PostAsync(string path, object? body = null) => SendAsync(HttpMethod.Post, path, body);

    public async Task<T> CreateAsync<T>(string path, object body)
    {
        var answer = await PostAsync(path, body);
        answer.ShouldBe(201);
        return answer.Read<T>();
    }

    public Task<Answer> PutAsync(string path, object body) => SendAsync(HttpMethod.Put, path, body);

    public Task<Answer> PatchAsync(string path, object body) => SendAsync(HttpMethod.Patch, path, body);

    public Task<Answer> DeleteAsync(string path) => SendAsync(HttpMethod.Delete, path);

    // the form of the panel carries an antiforgery token with its own cookie
    public async Task<Answer> SendFormAsync(string path, FormContent form)
    {
        if (Cookie is null)
            return await SendAsync(HttpMethod.Post, path, form.ToContent());

        var answer = await (this with { ActAs = null }).GetAsync(AccountRoutes.Antiforgery);
        var token = answer.Read<AntiforgeryTokenResponse>();
        var content = form.ToContent();
        content.Add(new StringContent(token.RequestToken), token.FormFieldName);
        return await (this with { Cookie = $"{Cookie}; {answer.SetCookie(".AspNetCore.Antiforgery")}" }).SendAsync(HttpMethod.Post, path, content);
    }

    public async Task<Answer> SendAsync(HttpMethod method, string path, object? body = null)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Content = body switch
        {
            null => null,
            HttpContent content => content,
            FormContent form => form.ToContent(),
            // a string is a body written by hand
            string json => new StringContent(json, new MediaTypeHeaderValue("application/json")),
            _ => JsonContent.Create(body, body.GetType())
        };

        foreach (var (name, value) in Headers())
            request.Headers.TryAddWithoutValidation(name, value);
        if (ExpectContinue)
            request.Headers.ExpectContinue = true;

        using var response = await Http.SendAsync(request, TestContext.Current.CancellationToken);
        var text = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        var cookies = response.Headers.TryGetValues("Set-Cookie", out var values) ? values.ToList() : [];
        return new Answer($"{method} {path}", (int)response.StatusCode, text, response.Content.Headers.ContentType?.MediaType, cookies,
            response.Headers.RetryAfter?.Delta, response.Headers.Location?.ToString());
    }

    public IEnumerable<(string Name, string Value)> Headers()
    {
        if (Cookie is not null)
            yield return ("Cookie", Cookie);
        if (Token is not null)
            yield return ("Authorization", $"Bearer {Token}");
        if (ActAs is not null)
            yield return (ApiHeaders.ActAs, ActAs);
        if (FetchSite is not null)
            yield return ("Sec-Fetch-Site", FetchSite);
        if (Origin is not null)
            yield return ("Origin", Origin);
        if (ForwardedFor is not null)
            yield return ("X-Forwarded-For", ForwardedFor);
    }
}
