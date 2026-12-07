using System.Text.Json;
using System.Text.Json.Nodes;
using DanskAdresseMcp.Common;

namespace DanskAdresseMcp.Addresses;

/// <summary>Thin wrapper over the DAWA-compatible DanskAdresseAPI.</summary>
public class AddressService(HttpClient http)
{
    // Keep æ/ø/å readable instead of æ-style escapes.
    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public Task<string> AutocompleteAsync(string query, int max, CancellationToken ct) =>
        GetAsync($"adresser/autocomplete?q={Uri.EscapeDataString(query)}&per_side={max}", ct);

    public Task<string> GetByIdAsync(string id, CancellationToken ct) =>
        GetAsync($"adresser/{Uri.EscapeDataString(id)}", ct);

    // DAWA reverse geocoding uses x = longitude, y = latitude (WGS84).
    public Task<string> ReverseAsync(double lat, double lon, CancellationToken ct) =>
        GetAsync(FormattableString.Invariant($"adgangsadresser/reverse?x={lon}&y={lat}"), ct);

    /// <summary>
    /// Resolves both addresses (UUID or free text) and computes the straight-line
    /// (great-circle) distance between them with the haversine formula.
    /// </summary>
    public async Task<string> GetDistanceAsync(string from, string to, CancellationToken ct)
    {
        var a = await ResolveAsync(from, ct);
        if (a.Error is not null) return a.Error;
        var b = await ResolveAsync(to, ct);
        if (b.Error is not null) return b.Error;

        var meters = Geo.Haversine(a.Lat, a.Lon, b.Lat, b.Lon);

        var result = new JsonObject
        {
            ["from"] = ToJson(a),
            ["to"] = ToJson(b),
            ["distanceMeters"] = Math.Round(meters, 1),
            ["distanceKilometers"] = Math.Round(meters / 1000, 3),
            ["method"] = "Straight-line (great-circle) distance, haversine formula on WGS84 coordinates. Not a driving/walking route distance.",
        };
        return result.ToJsonString(JsonOptions);
    }

    /// <summary>Resolves an address id (UUID) or free text to a single address with coordinates.</summary>
    public async Task<ResolvedAddress> ResolveAsync(string input, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input))
            return ResolvedAddress.Fail("Address input must not be empty.");

        input = input.Trim();

        if (Guid.TryParse(input, out _))
        {
            var (ok, body) = await TryGetAsync($"adresser/{Uri.EscapeDataString(input)}", ct);
            if (!ok) return ResolvedAddress.Fail($"Could not look up address id '{input}': {body}");

            var node = JsonNode.Parse(body);
            var coords = node?["adgangsadresse"]?["adgangspunkt"]?["koordinater"]?.AsArray();
            if (coords is null || coords.Count < 2)
                return ResolvedAddress.Fail($"Address id '{input}' has no coordinates.");

            return new ResolvedAddress(
                input,
                node?["id"]?.GetValue<string>() ?? input,
                node?["adressebetegnelse"]?.GetValue<string>() ?? input,
                Lat: coords[1]!.GetValue<double>(),
                Lon: coords[0]!.GetValue<double>());
        }
        else
        {
            var (ok, body) = await TryGetAsync($"adresser/autocomplete?q={Uri.EscapeDataString(input)}&per_side=1", ct);
            if (!ok) return ResolvedAddress.Fail($"Could not search for address '{input}': {body}");

            var first = JsonNode.Parse(body)?.AsArray().FirstOrDefault();
            var adr = first?["adresse"];
            if (adr?["x"] is null || adr["y"] is null)
                return ResolvedAddress.Fail($"No address found matching '{input}'. Try SearchAddresses and pass the id instead.");

            return new ResolvedAddress(
                input,
                adr["id"]?.GetValue<string>() ?? "",
                first?["tekst"]?.GetValue<string>() ?? input,
                Lat: adr["y"]!.GetValue<double>(),
                Lon: adr["x"]!.GetValue<double>());
        }
    }

    public static JsonObject ToJson(ResolvedAddress r) => new()
    {
        ["input"] = r.Input,
        ["id"] = r.Id,
        ["address"] = r.Text,
        ["latitude"] = r.Lat,
        ["longitude"] = r.Lon,
    };

    private async Task<(bool Ok, string Body)> TryGetAsync(string relativeUrl, CancellationToken ct)
    {
        using var response = await http.GetAsync(relativeUrl, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        return (response.IsSuccessStatusCode,
                response.IsSuccessStatusCode ? body : $"API error {(int)response.StatusCode}: {body}");
    }

    private async Task<string> GetAsync(string relativeUrl, CancellationToken ct) =>
        (await TryGetAsync(relativeUrl, ct)).Body;

    public sealed record ResolvedAddress(string Input, string Id, string Text, double Lat, double Lon, string? Error = null)
    {
        public static ResolvedAddress Fail(string error) => new("", "", "", 0, 0, error);
    }
}
