using System.Globalization;
using System.Text.Json;
using Dara.Plugins.Weather.Guards;
using Dara.Plugins.Weather.Http;
using Dara.Plugins.Weather.Values;

namespace Dara.Plugins.Weather.Api;

// the forecast and geocoding services of Open-Meteo, free and without a key: only the hosts of the two configured
// addresses are allowed, answers are read as JSON documents up to 256 KB, nothing else leaves the device
internal sealed class OpenMeteoClient
{
    private const int MaxKilobytes = 256;

    private readonly Uri _forecast;
    private readonly Uri? _geocoding;
    private readonly HostAllowList _hosts;
    private readonly TimeSpan _timeout;

    public OpenMeteoClient(string forecastUrl, string geocodingUrl, int timeoutSeconds)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(timeoutSeconds, 1);
        _forecast = Address(forecastUrl, nameof(forecastUrl));
        _geocoding = string.IsNullOrWhiteSpace(geocodingUrl) ? null : Address(geocodingUrl, nameof(geocodingUrl));
        _hosts = new HostAllowList(_geocoding is null ? _forecast.Host : $"{_forecast.Host},{_geocoding.Host}");
        _timeout = TimeSpan.FromSeconds(timeoutSeconds);
    }

    // an empty place is the home place of the device; another one needs the geocoding service
    public async Task<Place> LocateAsync(string place, string homeName, double latitude, double longitude, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(place))
            return new Place(homeName, latitude, longitude);

        if (_geocoding is null)
            throw new InvalidOperationException("only the home place of this device is available");

        var query = $"name={Uri.EscapeDataString(place.Trim())}&count=1&language=en&format=json";
        using var document = await GetJsonAsync(_geocoding, query, "places", cancellationToken);
        if (!document.RootElement.TryGetProperty("results", out var results) || results.GetArrayLength() == 0)
            throw new ArgumentException($"no place called {place.Trim()}", nameof(place));

        var first = results[0];
        var name = first.GetProperty("name").GetString() ?? place.Trim();
        var country = first.TryGetProperty("country", out var value) ? value.GetString() : null;
        return new Place(country is null ? name : $"{name}, {country}", first.GetProperty("latitude").GetDouble(), first.GetProperty("longitude").GetDouble());
    }

    public Task<JsonDocument> ForecastAsync(Place place, TemperatureUnit unit, string parts, CancellationToken cancellationToken)
    {
        var query = string.Create(
            CultureInfo.InvariantCulture,
            $"latitude={place.Latitude}&longitude={place.Longitude}&{parts}&temperature_unit={(unit == TemperatureUnit.Fahrenheit ? "fahrenheit" : "celsius")}&wind_speed_unit=kmh&precipitation_unit=mm&timezone=auto");
        return GetJsonAsync(_forecast, query, place.Name, cancellationToken);
    }

    private async Task<JsonDocument> GetJsonAsync(Uri service, string query, string label, CancellationToken cancellationToken)
    {
        var builder = new UriBuilder(service) { Query = string.IsNullOrEmpty(service.Query) ? query : $"{service.Query.TrimStart('?')}&{query}" };
        var answer = await PluginHttp.GetLimitedStringAsync(builder.Uri, _hosts, MaxKilobytes, _timeout, cancellationToken);
        Console.WriteLine($"{label}: {service.GetLeftPart(UriPartial.Path)} in {answer.Elapsed.TotalMilliseconds:0} ms");
        if (answer.Cut)
            throw new InvalidOperationException($"the answer of {service.Host} is larger than {MaxKilobytes} KB");

        try
        {
            return JsonDocument.Parse(answer.Text);
        }
        catch (JsonException)
        {
            throw new InvalidOperationException($"the answer of {service.Host} is not JSON");
        }
    }

    private static Uri Address(string url, string parameter)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var address) || (address.Scheme != Uri.UriSchemeHttps && address.Scheme != Uri.UriSchemeHttp))
            throw new ArgumentException($"{parameter} is not an http or https address", parameter);

        return address;
    }
}

// a place with the name shown in the results
internal sealed record Place(string Name, double Latitude, double Longitude);
