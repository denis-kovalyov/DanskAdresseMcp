namespace DanskAdresseMcp.Addresses;

/// <summary>
/// One address as the tools return it. MunicipalityName is null for search and free-text results:
/// autocomplete only carries the municipality code.
/// </summary>
public sealed record Address(string Id, string Kind /* "address" | "accessAddress" */, string Text,
    string? Postcode, string? City, string? MunicipalityCode, string? MunicipalityName, double Latitude, double Longitude);
public sealed record Distance(Address From, Address To, double Meters, double Kilometers, string Method);
