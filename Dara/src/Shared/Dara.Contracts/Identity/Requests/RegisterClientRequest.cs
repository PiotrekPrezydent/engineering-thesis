namespace Dara.Contracts.Identity.Requests;

// Code is the registration code from the panel, Kind one of ClientKinds; ClientDeviceType is Pc, Phone, Tablet, Watch or Other
// (unknown text is Other), an empty name gets the label of the type with a number ("Phone 2")
public record RegisterClientRequest(string Code, string Kind, string? ClientDeviceType, string? Name);
