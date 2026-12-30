namespace Dara.Plugins.Weather.Api;

// a place with the name shown in the results
internal sealed record Place(string Name, double Latitude, double Longitude);
