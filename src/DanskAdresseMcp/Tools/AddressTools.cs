using System.ComponentModel;
using DanskAdresseMcp.Addresses;
using ModelContextProtocol.Server;

namespace DanskAdresseMcp.Tools;

[McpServerToolType]
public class AddressTools(AddressService addresses)
{
    [McpServerTool, Description("Search Danish addresses by free text (autocomplete), e.g. 'Rådhuspladsen 1'. Returns matching addresses with ids.")]
    public Task<string> SearchAddresses(
        [Description("Free-text address, street name or partial address")] string query,
        [Description("Maximum number of suggestions (1-20)")] int maxResults = 5,
        CancellationToken ct = default) =>
        addresses.AutocompleteAsync(query, Math.Clamp(maxResults, 1, 20), ct);

    [McpServerTool, Description("Get full details (postcode, municipality, coordinates) for one address by its id (UUID) from SearchAddresses.")]
    public Task<string> GetAddress(
        [Description("Address id (UUID)")] string id,
        CancellationToken ct = default) =>
        addresses.GetByIdAsync(id, ct);

    [McpServerTool, Description("Find the nearest Danish address to a WGS84 coordinate (reverse geocoding).")]
    public Task<string> FindAddressByCoordinates(
        [Description("Latitude, e.g. 55.6761")] double latitude,
        [Description("Longitude, e.g. 12.5683")] double longitude,
        CancellationToken ct = default) =>
        addresses.ReverseAsync(latitude, longitude, ct);

    [McpServerTool, Description(
        "Calculate the straight-line (great-circle / as-the-crow-flies) distance between two Danish addresses. " +
        "Each address can be an address id (UUID) from SearchAddresses or free text, e.g. 'Rådhuspladsen 1, 1550 København V'. " +
        "Free text resolves to the best autocomplete match, so check the resolved addresses in the result. " +
        "Always use this tool for address distances instead of calculating them yourself. " +
        "Returns the resolved addresses, their coordinates and the distance in meters and kilometers. Not a driving or route distance.")]
    public Task<string> GetDistanceByAddresses(
        [Description("First address: id (UUID) or free text")] string fromAddress,
        [Description("Second address: id (UUID) or free text")] string toAddress,
        CancellationToken ct = default) =>
        addresses.GetDistanceAsync(fromAddress, toAddress, ct);
}
