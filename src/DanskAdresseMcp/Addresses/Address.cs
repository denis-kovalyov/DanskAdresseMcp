using System.Text.Json.Serialization;

namespace DanskAdresseMcp.Addresses;

/// <summary>An address (may include floor and door) or an access address (the building entrance).</summary>
[JsonConverter(typeof(JsonStringEnumConverter<AddressKind>))]
public enum AddressKind
{
    [JsonStringEnumMemberName("address")] Address,
    [JsonStringEnumMemberName("accessAddress")] AccessAddress,
}

/// <summary>
/// One address as the tools return it. MunicipalityName is null for search and free-text results:
/// autocomplete only carries the municipality code. DistanceMeters, from the given point, is only in a reverse
/// geocoding result.
/// </summary>
public sealed record Address(string Id, AddressKind Kind, string Text,
    string? Postcode, string? City, string? MunicipalityCode, string? MunicipalityName, double Latitude, double Longitude,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] double? DistanceMeters = null);
public sealed record Distance(Address From, Address To, double Meters, double Kilometers, string Method);
