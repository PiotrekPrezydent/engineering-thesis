using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text.Json;
using Dara.Plugins.Weather.Api;
using Dara.Plugins.Weather.Values;

namespace Dara.Plugins.Weather.Functions;

// sample plugin: weather from the free Open-Meteo service. The home place and the unit are preferences of the
// installation; the addresses of the two services, which are the only hosts the plugin may reach, and the time limit of a
// request are hidden limits of the device. An empty geocoding address allows only the home place
public class Weather
{
    private const int MostRainyHours = 5;

    public async Task<string> GetCurrentWeather(
        [StringLength(80)] string place = "",
        string placeName = "Warsaw",
        [Range(-90, 90)] double latitude = 52.23,
        [Range(-180, 180)] double longitude = 21.01,
        TemperatureUnit unit = TemperatureUnit.Celsius,
        string forecastUrl = "https://api.open-meteo.com/v1/forecast",
        string geocodingUrl = "https://geocoding-api.open-meteo.com/v1/search",
        int timeoutSeconds = 10,
        CancellationToken cancellationToken = default)
    {
        var client = new OpenMeteoClient(forecastUrl, geocodingUrl, timeoutSeconds);
        var at = await client.LocateAsync(place, placeName, latitude, longitude, cancellationToken);
        using var document = await client.ForecastAsync(
            at,
            unit,
            "current=temperature_2m,apparent_temperature,precipitation,weather_code,wind_speed_10m",
            cancellationToken);
        var current = document.RootElement.GetProperty("current");
        var degrees = Degrees(unit);
        return Show(
            $"{at.Name}, {Text(current, "time").Replace('T', ' ')}",
            $"temperature {Number(current, "temperature_2m")} {degrees}, feels like {Number(current, "apparent_temperature")} {degrees}",
            $"wind {Number(current, "wind_speed_10m")} km/h, precipitation {Number(current, "precipitation")} mm",
            WeatherCodes.Describe(Code(current, "weather_code")));
    }

    public async Task<string> GetForecast(
        [Range(1, 7)] int days = 3,
        [StringLength(80)] string place = "",
        string placeName = "Warsaw",
        [Range(-90, 90)] double latitude = 52.23,
        [Range(-180, 180)] double longitude = 21.01,
        TemperatureUnit unit = TemperatureUnit.Celsius,
        string forecastUrl = "https://api.open-meteo.com/v1/forecast",
        string geocodingUrl = "https://geocoding-api.open-meteo.com/v1/search",
        int timeoutSeconds = 10,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(days, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(days, 7);
        var client = new OpenMeteoClient(forecastUrl, geocodingUrl, timeoutSeconds);
        var at = await client.LocateAsync(place, placeName, latitude, longitude, cancellationToken);
        using var document = await client.ForecastAsync(
            at,
            unit,
            $"daily=weather_code,temperature_2m_min,temperature_2m_max,precipitation_sum,precipitation_probability_max,wind_speed_10m_max&forecast_days={days}",
            cancellationToken);
        var daily = document.RootElement.GetProperty("daily");
        var degrees = Degrees(unit);
        var lines = new List<string> { $"{at.Name}, {days} {(days == 1 ? "day" : "days")}" };
        var dates = daily.GetProperty("time");
        for (var day = 0; day < dates.GetArrayLength(); day++)
        {
            var date = DateOnly.ParseExact(dates[day].GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture);
            lines.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"{date:ddd yyyy-MM-dd}: {Number(daily, "temperature_2m_min", day)} to {Number(daily, "temperature_2m_max", day)} {degrees}, "
                + $"rain {Number(daily, "precipitation_sum", day)} mm ({Number(daily, "precipitation_probability_max", day)} %), "
                + $"wind up to {Number(daily, "wind_speed_10m_max", day)} km/h, {WeatherCodes.Describe(Code(daily, "weather_code", day))}"));
        }

        return Show(lines.ToArray());
    }

    public async Task<string> GetRainChance(
        [Range(1, 48)] int hours = 12,
        [StringLength(80)] string place = "",
        string placeName = "Warsaw",
        [Range(-90, 90)] double latitude = 52.23,
        [Range(-180, 180)] double longitude = 21.01,
        string forecastUrl = "https://api.open-meteo.com/v1/forecast",
        string geocodingUrl = "https://geocoding-api.open-meteo.com/v1/search",
        int timeoutSeconds = 10,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(hours, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(hours, 48);
        var client = new OpenMeteoClient(forecastUrl, geocodingUrl, timeoutSeconds);
        var at = await client.LocateAsync(place, placeName, latitude, longitude, cancellationToken);
        using var document = await client.ForecastAsync(
            at,
            TemperatureUnit.Celsius,
            $"current=precipitation&hourly=precipitation_probability,precipitation&forecast_days={hours / 24 + 2}",
            cancellationToken);

        // the hours from the one that is running now, in the local time of the place
        var now = DateTime.ParseExact(Text(document.RootElement.GetProperty("current"), "time"), "yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture);
        var hourly = document.RootElement.GetProperty("hourly");
        var times = hourly.GetProperty("time");
        var coming = Enumerable.Range(0, times.GetArrayLength())
            .Select(index => (Index: index, Time: DateTime.ParseExact(times[index].GetString()!, "yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture)))
            .Where(hour => hour.Time > now.AddHours(-1))
            .Take(hours)
            .Select(hour => (hour.Time, Chance: Value(hourly, "precipitation_probability", hour.Index), Amount: Value(hourly, "precipitation", hour.Index)))
            .ToList();
        var rainy = coming.Where(hour => hour.Chance > 0 || hour.Amount > 0)
            .OrderByDescending(hour => hour.Chance ?? 0)
            .ThenByDescending(hour => hour.Amount ?? 0)
            .ThenBy(hour => hour.Time)
            .Take(MostRainyHours)
            .OrderBy(hour => hour.Time)
            .ToList();
        var header = $"{at.Name}, the next {hours} {(hours == 1 ? "hour" : "hours")}";
        if (rainy.Count == 0)
            return Show(header, "no rain expected");

        var lines = rainy.Select(hour => string.Create(
            CultureInfo.InvariantCulture,
            $"{hour.Time:ddd HH:mm}: {Format(hour.Chance)} % chance, {Format(hour.Amount)} mm"));
        return Show([header, .. lines]);
    }

    private static string Degrees(TemperatureUnit unit)
    {
        return unit == TemperatureUnit.Fahrenheit ? "°F" : "°C";
    }

    private static string Text(JsonElement element, string name)
    {
        return element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : "-";
    }

    private static string Number(JsonElement element, string name, int? index = null)
    {
        return Format(Value(element, name, index));
    }

    private static double? Value(JsonElement element, string name, int? index = null)
    {
        if (!element.TryGetProperty(name, out var value))
            return null;

        if (index is { } at)
            value = at < value.GetArrayLength() ? value[at] : default;

        return value.ValueKind == JsonValueKind.Number ? value.GetDouble() : null;
    }

    private static int? Code(JsonElement element, string name, int? index = null)
    {
        return Value(element, name, index) is { } code ? (int)code : null;
    }

    private static string Format(double? value)
    {
        return value is { } number ? number.ToString("0.#", CultureInfo.InvariantCulture) : "-";
    }

    private static string Show(params string[] lines)
    {
        var text = string.Join("\n", lines);
        Console.WriteLine(text);
        return text;
    }
}
