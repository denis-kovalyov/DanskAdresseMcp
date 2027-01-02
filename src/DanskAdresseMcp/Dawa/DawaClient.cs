using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using DanskAdresseMcp.Common;
using Polly;
using Polly.Timeout;

namespace DanskAdresseMcp.Dawa;

/// <summary>The only class that talks HTTP to DanskAdresseAPI (DAWA-compatible). Failures come back as <see cref="Error"/>.</summary>
public sealed partial class DawaClient(HttpClient http)
{
    /// <summary>The trailing slash matters: relative URLs are resolved against it.</summary>
    public static readonly Uri BaseAddress = new("https://api.danskadresseapi.dk/dawa/");

    private const string ApiName = "DanskAdresseAPI";
    private const int SnippetLength = 100;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        // Otherwise the last value silently wins.
        AllowDuplicateProperties = false,
    };

    // Only for splitting a list into its items: a duplicate in one item must not fail the others. Each item is then
    // read with JsonOptions.
    private static readonly JsonSerializerOptions ListOptions = new(JsonOptions) { AllowDuplicateProperties = true };

    /// <summary>
    /// One item per record the API returned; an item that is null or can't be read is null, so one bad record
    /// doesn't fail the list (System.Text.Json doesn't check nullability of list elements).
    /// </summary>
    internal async Task<Result<IReadOnlyList<DawaAutocompleteItem?>>> AutocompleteAsync(string query, int max, CancellationToken ct)
    {
        var found = await GetAsync<IReadOnlyList<JsonElement>>(
            string.Create(CultureInfo.InvariantCulture, $"adresser/autocomplete?q={Uri.EscapeDataString(query)}&per_side={max}"), ct, ListOptions);
        if (!found.IsOk) return Result<IReadOnlyList<DawaAutocompleteItem?>>.Fail(found.Error);

        return Result<IReadOnlyList<DawaAutocompleteItem?>>.Ok(found.Value.Select(TryRead<DawaAutocompleteItem>).ToList());
    }

    internal Task<Result<DawaAddress>> GetAddressAsync(string id, CancellationToken ct) =>
        GetAsync<DawaAddress>($"adresser/{Uri.EscapeDataString(id)}", ct);

    internal Task<Result<DawaAccessAddress>> GetAccessAddressAsync(string id, CancellationToken ct) =>
        GetAsync<DawaAccessAddress>($"adgangsadresser/{Uri.EscapeDataString(id)}", ct);

    // DAWA reverse geocoding takes x = longitude, y = latitude (WGS84).
    internal Task<Result<DawaAccessAddress>> ReverseAsync(double lat, double lon, CancellationToken ct) =>
        GetAsync<DawaAccessAddress>(string.Create(CultureInfo.InvariantCulture, $"adgangsadresser/reverse?x={lon}&y={lat}"), ct);

    private async Task<Result<T>> GetAsync<T>(string relativeUrl, CancellationToken ct, JsonSerializerOptions? options = null)
    {
        string body;
        HttpStatusCode status;
        try
        {
            using var response = await http.GetAsync(relativeUrl, ct);
            status = response.StatusCode;
            // Not ReadAsStringAsync: it throws on a charset .NET doesn't know, and JSON is UTF-8 anyway.
            body = Encoding.UTF8.GetString(await response.Content.ReadAsByteArrayAsync(ct)).TrimStart('\uFEFF');
        }
        catch (HttpRequestException ex)
        {
            return Result<T>.Fail(ErrorKind.Upstream, $"{ApiName} is not reachable ({ex.Message}).");
        }
        catch (TimeoutRejectedException)
        {
            return Result<T>.Fail(ErrorKind.Timeout, $"{ApiName} did not answer in time.");
        }
        catch (ExecutionRejectedException)
        {
            // Circuit breaker or rate limiter of the standard resilience handler.
            return Result<T>.Fail(ErrorKind.Upstream,
                $"{ApiName} is temporarily unavailable (too many failed requests); try again in a minute.");
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            // HttpClient.Timeout, not the caller.
            return Result<T>.Fail(ErrorKind.Timeout, $"{ApiName} did not answer in time.");
        }

        if ((int)status is < 200 or > 299)
            return Result<T>.Fail(DescribeFailure(status, body));

        try
        {
            var value = JsonSerializer.Deserialize<T>(body, options ?? JsonOptions);
            return value is not null ? Result<T>.Ok(value) : UnexpectedResponse<T>(body);
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            return UnexpectedResponse<T>(body);
        }
    }

    private static Result<T> UnexpectedResponse<T>(string body) =>
        Result<T>.Fail(ErrorKind.Upstream, $"{ApiName} sent an unexpected response: {Snippet(body)}");

    private static Error DescribeFailure(HttpStatusCode status, string body)
    {
        var code = ((int)status).ToString(CultureInfo.InvariantCulture);
        var title = TryReadTitle(body);
        var what = title is null ? code : $"{code} {title}";

        return status switch
        {
            HttpStatusCode.NotFound => new Error(ErrorKind.NotFound, $"{ApiName} found nothing ({what})."),
            HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => new Error(ErrorKind.Upstream,
                $"{ApiName} rejected the request ({what}): the API key is missing or invalid. " +
                "Set DkOpenData__DanskAdresseApi__ApiKey to a key from https://danskadresseapi.dk/dashboard/noegler."),
            HttpStatusCode.TooManyRequests => new Error(ErrorKind.Upstream,
                $"{ApiName} refused the request ({what}): its rate limit or the API key's quota is reached. " +
                "Try again later, or check the DanskAdresseAPI plan at https://danskadresseapi.dk/dashboard."),
            _ => new Error(ErrorKind.Upstream, $"{ApiName} returned an error ({what})."),
        };
    }

    private static T? TryRead<T>(JsonElement element) where T : class
    {
        try
        {
            return element.Deserialize<T>(JsonOptions);
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            return null;
        }
    }

    private static string? TryReadTitle(string body)
    {
        try
        {
            var title = JsonSerializer.Deserialize<DawaErrorBody>(body, JsonOptions)?.Title;
            return string.IsNullOrWhiteSpace(title) ? null : title.Trim();
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            return null;
        }
    }

    /// <summary>The start of a body on one line, enough to recognise an HTML page or a proxy message.</summary>
    private static string Snippet(string body)
    {
        var line = Whitespace().Replace(body, " ").Trim();
        if (line.Length == 0) return "(empty body)";
        return line.Length <= SnippetLength ? line : line[..SnippetLength] + "…";
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
