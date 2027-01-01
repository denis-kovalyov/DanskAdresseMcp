using System.ComponentModel;
using System.Globalization;
using System.Text.Json;
using DanskAdresseMcp.Addresses;
using DanskAdresseMcp.Common;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace DanskAdresseMcp.Tools;

// Tool names are set explicitly: descriptions and error hints refer to them by these names.
[McpServerToolType]
public sealed class AddressTools(AddressService addresses, IOptions<ServerOptions> options)
{
    public const int MinSearchResults = 1;
    public const int MaxSearchResults = 20;

    private const string SearchHint = " Use SearchAddresses to find one.";
    private const string RetryHint = " Try again in a minute.";

    [McpServerTool(Name = nameof(SearchAddresses)), Description("Search Danish addresses by free text (autocomplete), e.g. 'Rådhuspladsen 1'. Returns matching addresses with ids.")]
    public Task<CallToolResult> SearchAddresses(
        [Description("Free-text address, street name or partial address")] string query,
        [Description("Maximum number of suggestions (1-20)")] int maxResults = 5,
        CancellationToken ct = default) =>
        RunAsync(nameof(SearchAddresses),
            t => addresses.SearchAsync(query, Math.Clamp(maxResults, MinSearchResults, MaxSearchResults), t),
            e => e.Message, ct);

    [McpServerTool(Name = nameof(GetAddress)), Description(
        "Get full details (postcode, municipality, coordinates) for one address by its id (UUID): " +
        "an address id from SearchAddresses or an access-address id from FindAddressByCoordinates.")]
    public Task<CallToolResult> GetAddress(
        [Description("Address id or access-address id (UUID)")] string id,
        CancellationToken ct = default) =>
        RunAsync(nameof(GetAddress),
            t => addresses.GetByIdAsync(id, t),
            e => e.Kind is ErrorKind.InvalidInput or ErrorKind.NotFound ? e.Message + SearchHint : e.Message, ct);

    [McpServerTool(Name = nameof(FindAddressByCoordinates)), Description(
        "Find the nearest Danish address to a WGS84 coordinate (reverse geocoding). The coordinate must be in Denmark " +
        "(latitude about 54.5-57.8, longitude about 8-15.2); pass latitude first. Returns the access address " +
        "(adgangsadresse, the building entrance); its id works with GetAddress and GetDistanceByAddresses. " +
        "Returns an error if no Danish address is within 3 km (at sea, or well inside Sweden or Germany). " +
        "A point up to 3 km across the border still gets the nearest Danish address: check distanceMeters, " +
        "the distance from the point to that address.")]
    public Task<CallToolResult> FindAddressByCoordinates(
        [Description("Latitude, e.g. 55.6761")] double latitude,
        [Description("Longitude, e.g. 12.5683")] double longitude,
        CancellationToken ct = default) =>
        RunAsync(nameof(FindAddressByCoordinates),
            t => addresses.ReverseAsync(latitude, longitude, t),
            e => e.Message, ct);

    [McpServerTool(Name = nameof(GetDistanceByAddresses)), Description(
        "Calculate the straight-line (great-circle / as-the-crow-flies) distance between two Danish addresses. " +
        "Each address can be an address id (UUID) from SearchAddresses, an access-address id from FindAddressByCoordinates, " +
        "or free text, e.g. 'Rådhuspladsen 1, 1550 København V'. " +
        "Free text resolves to the best autocomplete match, so check the resolved addresses in the result. " +
        "Always use this tool for address distances instead of calculating them yourself. " +
        "Returns the resolved addresses, their coordinates and the distance in meters and kilometers. Not a driving or route distance.")]
    public Task<CallToolResult> GetDistanceByAddresses(
        [Description("First address: id (UUID) or free text")] string fromAddress,
        [Description("Second address: id (UUID) or free text")] string toAddress,
        CancellationToken ct = default)
    {
        // Checked here as well as in the service, so the message can name the parameters.
        var empty = (string.IsNullOrWhiteSpace(fromAddress), string.IsNullOrWhiteSpace(toAddress)) switch
        {
            (true, true) => $"{nameof(fromAddress)} and {nameof(toAddress)} are",
            (true, false) => $"{nameof(fromAddress)} is",
            (false, true) => $"{nameof(toAddress)} is",
            _ => null,
        };
        if (empty is not null) return Task.FromResult(Failure(EmptyInput(empty)));

        return RunAsync(nameof(GetDistanceByAddresses),
            t => addresses.GetDistanceAsync(fromAddress, toAddress, t),
            // An unknown id: search for a valid one, as in GetAddress. Free text with no usable match: search (which
            // skips unusable records and shows the others), then pass an id.
            e => (e.Kind, Guid.TryParse(e.Input, out _)) switch
            {
                (ErrorKind.NotFound, true) => e.Message + SearchHint,
                (ErrorKind.NotFound or ErrorKind.UnusableRecord, false) => e.Message + " Try SearchAddresses and pass the id instead.",
                _ => e.Message,
            }, ct);
    }

    /// <summary>
    /// Runs one service call under the tool's overall deadline and turns the result into a tool result.
    /// Only the caller's cancellation is thrown.
    /// </summary>
    private async Task<CallToolResult> RunAsync<T>(
        string tool, Func<CancellationToken, Task<Result<T>>> call, Func<Error, string> describe, CancellationToken ct)
    {
        var seconds = options.Value.ToolTimeoutSeconds;
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(options.Value.ToolTimeout);

        Result<T> result;
        try
        {
            result = await call(deadline.Token);
        }
        catch (OperationCanceledException ex) when (ct.IsCancellationRequested)
        {
            throw new OperationCanceledException(ex.Message, ex, ct);
        }
        catch (OperationCanceledException) when (deadline.IsCancellationRequested)
        {
            return Failure(string.Create(CultureInfo.InvariantCulture,
                $"{tool} took longer than {seconds} s; try again in a minute."));
        }

        if (result.IsOk)
            return new CallToolResult { Content = [new TextContentBlock { Text = JsonSerializer.Serialize(result.Value, Json.Options) }] };

        return Failure(result.Error.Kind == ErrorKind.Timeout ? result.Error.Message + RetryHint : describe(result.Error));
    }

    private static string EmptyInput(string parametersAre) =>
        $"{parametersAre} empty. Pass an address id (UUID) or free text such as 'Rådhuspladsen 1, 1550 København V'.";

    private static CallToolResult Failure(string message) =>
        new() { IsError = true, Content = [new TextContentBlock { Text = message }] };
}
