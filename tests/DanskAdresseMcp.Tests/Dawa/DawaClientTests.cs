using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using DanskAdresseMcp.Common;
using DanskAdresseMcp.Dawa;
using Polly.CircuitBreaker;
using Polly.Timeout;
using static DanskAdresseMcp.Tests.Fixture;

namespace DanskAdresseMcp.Tests.Dawa;

public class DawaClientTests
{
    private static FakeHttpHandler Handler(string scenario) => scenario switch
    {
        "200 OK" => FakeHttpHandler.Always(HttpStatusCode.OK, Read(AddressJson)),
        "404" => FakeHttpHandler.Always(HttpStatusCode.NotFound, Read(NotFoundJson)),
        "401" => FakeHttpHandler.Always(HttpStatusCode.Unauthorized, Read(MissingKeyJson)),
        "403 without body" => FakeHttpHandler.Always(HttpStatusCode.Forbidden, ""),
        "500" => FakeHttpHandler.Always(HttpStatusCode.InternalServerError, "upstream exploded", "text/plain"),
        "HTML 200" => FakeHttpHandler.Always(HttpStatusCode.OK,
            "<!DOCTYPE html>\n<html>\n  <body>Maintenance</body>\n</html>", "text/html"),
        "empty 200" => FakeHttpHandler.Always(HttpStatusCode.OK, ""),
        "null 200" => FakeHttpHandler.Always(HttpStatusCode.OK, "null"),
        "array instead of object" => FakeHttpHandler.Always(HttpStatusCode.OK, "[1, 2, 3]"),
        "object without required fields" => FakeHttpHandler.Always(HttpStatusCode.OK, """{"id": "x"}"""),
        "unreachable" => FakeHttpHandler.Unreachable(),
        "resilience timeout" => new FakeHttpHandler((_, _) =>
            Task.FromException<HttpResponseMessage>(new TimeoutRejectedException())),
        "circuit open" => new FakeHttpHandler((_, _) =>
            Task.FromException<HttpResponseMessage>(new BrokenCircuitException())),
        "200 windows-1252" => WithCharset(HttpStatusCode.OK, Read(AddressJson), "windows-1252"),
        "200 utf8" => WithCharset(HttpStatusCode.OK, Read(AddressJson), "utf8"),
        "404 windows-1252" => WithCharset(HttpStatusCode.NotFound, Read(NotFoundJson), "windows-1252"),
        "404 utf8" => WithCharset(HttpStatusCode.NotFound, Read(NotFoundJson), "utf8"),
        "502 windows-1252" => WithCharset(HttpStatusCode.BadGateway, "<html>Bad gateway</html>", "windows-1252"),
        "502 utf8" => WithCharset(HttpStatusCode.BadGateway, "<html>Bad gateway</html>", "utf8"),
        _ => throw new ArgumentOutOfRangeException(nameof(scenario)),
    };

    /// <summary>UTF-8 bytes under a Content-Type that names a charset .NET doesn't know.</summary>
    private static FakeHttpHandler WithCharset(HttpStatusCode status, string body, string charset) => new((_, _) =>
    {
        var content = new ByteArrayContent(Encoding.UTF8.GetBytes(body));
        content.Headers.ContentType = new MediaTypeHeaderValue("application/json") { CharSet = charset };
        return Task.FromResult(new HttpResponseMessage(status) { Content = content });
    });

    [Theory]
    [InlineData("200 OK", null, null)]
    [InlineData("404", ErrorKind.NotFound, "404 The resource was not found")]
    [InlineData("401", ErrorKind.Upstream, "401 Request not authorized.): the API key is missing or invalid. Set DkOpenData__DanskAdresseApi__ApiKey")]
    [InlineData("403 without body", ErrorKind.Upstream, "(403): the API key is missing or invalid")]
    [InlineData("500", ErrorKind.Upstream, "returned an error (500)")]
    [InlineData("HTML 200", ErrorKind.Upstream, "unexpected response: <!DOCTYPE html> <html> <body>Maintenance</body> </html>")]
    [InlineData("empty 200", ErrorKind.Upstream, "unexpected response: (empty body)")]
    [InlineData("null 200", ErrorKind.Upstream, "unexpected response: null")]
    [InlineData("array instead of object", ErrorKind.Upstream, "unexpected response: [1, 2, 3]")]
    [InlineData("object without required fields", ErrorKind.Upstream, "unexpected response")]
    [InlineData("unreachable", ErrorKind.Upstream, "not reachable (No such host is known.)")]
    [InlineData("resilience timeout", ErrorKind.Timeout, "did not answer in time")]
    [InlineData("circuit open", ErrorKind.Upstream, "temporarily unavailable (too many failed requests); try again in a minute.")]
    [InlineData("200 windows-1252", null, null)]
    [InlineData("200 utf8", null, null)]
    [InlineData("404 windows-1252", ErrorKind.NotFound, "404 The resource was not found")]
    [InlineData("404 utf8", ErrorKind.NotFound, "404 The resource was not found")]
    [InlineData("502 windows-1252", ErrorKind.Upstream, "returned an error (502)")]
    [InlineData("502 utf8", ErrorKind.Upstream, "returned an error (502)")]
    public async Task GetAddressAsync_turns_every_response_into_a_result(string scenario, ErrorKind? kind, string? message)
    {
        var result = await Handler(scenario).CreateDawaClient().GetAddressAsync(AddressId, Ct);

        if (kind is null)
        {
            Assert.True(result.IsOk, result.Error?.Message);
            return;
        }

        Assert.False(result.IsOk);
        Assert.Equal(kind, result.Error.Kind);
        Assert.Contains(message!, result.Error.Message);
        Assert.DoesNotContain('\n', result.Error.Message);
    }

    [Fact]
    public async Task A_body_is_read_as_UTF_8_with_or_without_a_byte_order_mark()
    {
        byte[] body = [.. Encoding.UTF8.Preamble, .. Encoding.UTF8.GetBytes(Read(AddressJson))];
        var client = new FakeHttpHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(body) })).CreateDawaClient();

        var result = await client.GetAddressAsync(AddressId, Ct);

        Assert.Equal("Rådhuspladsen 1, 1550 København V", result.Value?.Adressebetegnelse);
    }

    [Fact]
    public async Task Unexpected_body_is_cut_to_about_100_characters()
    {
        var body = new string('x', 500);
        var client = FakeHttpHandler.Always(HttpStatusCode.OK, body, "text/plain").CreateDawaClient();

        var result = await client.GetAddressAsync(AddressId, Ct);

        Assert.EndsWith(new string('x', 100) + "…", result.Error!.Message);
        Assert.DoesNotContain(new string('x', 101), result.Error.Message);
    }

    [Fact]
    public async Task Caller_cancellation_is_thrown()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
        var client = FakeHttpHandler.Hanging().CreateDawaClient();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.GetAddressAsync(AddressId, cts.Token));
    }

    [Fact]
    public async Task Address_fixture_deserializes()
    {
        var client = FakeHttpHandler.Always(HttpStatusCode.OK, Read(AddressJson)).CreateDawaClient();

        var a = (await client.GetAddressAsync(AddressId, Ct)).Value!;

        Assert.Equal(AddressId, a.Id);
        Assert.Equal("Rådhuspladsen 1, 1550 København V", a.Adressebetegnelse);
        AssertRaadhuspladsen1AccessAddress(a.Adgangsadresse);
    }

    [Theory]
    [InlineData(AccessAddressJson)]
    [InlineData(ReverseJson)]
    public async Task Access_address_fixtures_deserialize(string fixture)
    {
        var client = FakeHttpHandler.Always(HttpStatusCode.OK, Read(fixture)).CreateDawaClient();

        var result = await client.GetAccessAddressAsync(AccessAddressId, Ct);

        AssertRaadhuspladsen1AccessAddress(result.Value!);
    }

    [Fact]
    public async Task Autocomplete_fixture_deserializes()
    {
        var client = FakeHttpHandler.Always(HttpStatusCode.OK, Read(AutocompleteKoebenhavnJson)).CreateDawaClient();

        var items = (await client.AutocompleteAsync("Rådhuspladsen 1", 5, Ct)).Value!;

        Assert.Equal(5, items.Count);
        Assert.All(items, Assert.NotNull);
        var first = items[0]!;
        Assert.Equal("Rådhuspladsen 1, 1., 1550 København V", first.Tekst);
        Assert.Equal("22409c67-8b88-4c44-b4fb-4406762703b1", first.Adresse.Id);
        Assert.Equal("1550", first.Adresse.Postnr);
        Assert.Equal("København V", first.Adresse.Postnrnavn);
        Assert.Equal("0101", first.Adresse.Kommunekode);
        Assert.Equal(AccessAddressId, first.Adresse.Adgangsadresseid);
        Assert.Equal(12.56957768, first.Adresse.Longitude);
        Assert.Equal(55.6756275, first.Adresse.Latitude);
    }

    [Fact]
    public async Task Autocomplete_reads_items_one_by_one_and_keeps_the_count()
    {
        const string json = """
            [null,
             {"tekst": "Nullø 1", "adresse": {"id": "a", "x": 12.5, "y": 55.6}},
             {"tekst": "Nullø 2", "adresse": null},
             {"tekst": "Nullø 3", "adresse": {"id": "c", "x": "12.5", "y": 55.6}},
             {"adresse": {"id": "d"}}]
            """;
        var client = FakeHttpHandler.Always(HttpStatusCode.OK, json).CreateDawaClient();

        var items = (await client.AutocompleteAsync("Nullø", 5, Ct)).Value!;

        Assert.Equal(5, items.Count);
        Assert.Equal([null, "a", null, null, null], items.Select(i => i?.Adresse.Id));
        // Missing optional keys (postnr, adgangsadresseid, ...) are null, not an error.
        Assert.Null(items[1]!.Adresse.Adgangsadresseid);
        Assert.Null(items[1]!.Adresse.Postnr);
    }

    [Fact]
    public async Task An_object_with_a_duplicate_property_is_unexpected()
    {
        var body = Read(AddressJson).Replace("\"id\":", "\"id\": \"other\", \"id\":", StringComparison.Ordinal);
        var client = FakeHttpHandler.Always(HttpStatusCode.OK, body).CreateDawaClient();

        var result = await client.GetAddressAsync(AddressId, Ct);

        Assert.Contains("unexpected response", result.Error?.Message);
    }

    [Fact]
    public async Task A_list_item_with_a_duplicate_property_is_unreadable_and_the_others_are_kept()
    {
        const string json = """
            [{"tekst": "Nullø 1", "tekst": "Nullø 2", "adresse": {"id": "a"}},
             {"tekst": "Nullø 3", "adresse": {"id": "b", "id": "c"}},
             {"tekst": "Nullø 4", "adresse": {"id": "d"}}]
            """;
        var client = FakeHttpHandler.Always(HttpStatusCode.OK, json).CreateDawaClient();

        var result = await client.AutocompleteAsync("Nullø", 5, Ct);

        Assert.True(result.IsOk, result.Error?.Message);
        Assert.Equal([null, null, "d"], result.Value.Select(i => i?.Adresse.Id));
    }

    [Fact]
    public async Task An_error_body_with_a_duplicate_property_gives_no_title()
    {
        var client = FakeHttpHandler.Always(HttpStatusCode.NotFound, """{"title": "One", "title": "Two"}""").CreateDawaClient();

        var result = await client.GetAddressAsync(AddressId, Ct);

        Assert.Equal("DanskAdresseAPI found nothing (404).", result.Error?.Message);
    }

    // Half of a surrogate pair: valid JSON syntax, but not a string that can be decoded.
    [Theory]
    [InlineData(HttpStatusCode.OK, """{"\uD800": 1}""", "unexpected response")]
    [InlineData(HttpStatusCode.NotFound, """{"\uD800": 1}""", "found nothing (404)")]
    public async Task A_lone_surrogate_in_a_property_name_is_an_error(HttpStatusCode status, string body, string message)
    {
        var client = FakeHttpHandler.Always(status, body).CreateDawaClient();

        var result = await client.GetAddressAsync(AddressId, Ct);

        Assert.Contains(message, result.Error?.Message);
    }

    [Fact]
    public async Task A_lone_surrogate_in_a_list_items_property_name_does_not_fail_the_list()
    {
        const string json = """[{"\uD800": 1}, {"tekst": "Nullø 1", "adresse": {"id": "d"}}]""";
        var client = FakeHttpHandler.Always(HttpStatusCode.OK, json).CreateDawaClient();

        var result = await client.AutocompleteAsync("Nullø", 5, Ct);

        Assert.True(result.IsOk, result.Error?.Message);
        Assert.Equal([null, "d"], result.Value.Select(i => i?.Adresse.Id));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"tekst": "Nullø 1"}""")]
    public async Task Autocomplete_body_that_is_not_an_array_is_unexpected(string body)
    {
        var client = FakeHttpHandler.Always(HttpStatusCode.OK, body).CreateDawaClient();

        var result = await client.AutocompleteAsync("Nullø", 5, Ct);

        Assert.Contains("unexpected response", result.Error!.Message);
    }

    [Theory]
    [InlineData("""{"koordinater": null}""")]
    [InlineData("{}")]
    public async Task Access_address_without_coordinates_deserializes_with_NaN(string accessPoint)
    {
        var json = $$"""{"id": "x", "adressebetegnelse": "Nullø 1", "postnummer": null, "kommune": null, "adgangspunkt": {{accessPoint}}}""";
        var client = FakeHttpHandler.Always(HttpStatusCode.OK, json).CreateDawaClient();

        var point = (await client.GetAccessAddressAsync("x", Ct)).Value!.Adgangspunkt;

        Assert.True(double.IsNaN(point.Latitude) && double.IsNaN(point.Longitude));
    }

    [Fact]
    public void Access_point_without_two_coordinates_gives_NaN()
    {
        DawaAccessPoint[] points = [new(null), new([12.5]), new([null, null])];

        Assert.All(points, p => Assert.True(double.IsNaN(p.Latitude) && double.IsNaN(p.Longitude)));
    }

    [Fact]
    public async Task Urls_are_escaped_and_use_invariant_culture_with_x_as_longitude()
    {
        var handler = FakeHttpHandler.Always(HttpStatusCode.OK, "{}");
        var client = handler.CreateDawaClient();
        var culture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("da-DK"); // decimal comma
        try
        {
            await client.AutocompleteAsync("Ny Østergade 3&per_side=99", 7, Ct);
            await client.GetAddressAsync(AddressId, Ct);
            await client.GetAccessAddressAsync(AccessAddressId, Ct);
            await client.ReverseAsync(55.6756275, 12.56957768, Ct);
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }

        Assert.Equal(
        [
            "https://api.danskadresseapi.dk/dawa/adresser/autocomplete?q=Ny%20%C3%98stergade%203%26per_side%3D99&per_side=7",
            $"https://api.danskadresseapi.dk/dawa/adresser/{AddressId}",
            $"https://api.danskadresseapi.dk/dawa/adgangsadresser/{AccessAddressId}",
            "https://api.danskadresseapi.dk/dawa/adgangsadresser/reverse?x=12.56957768&y=55.6756275",
        ], handler.Requests.Select(r => r.RequestUri!.AbsoluteUri));
    }

    private static void AssertRaadhuspladsen1AccessAddress(DawaAccessAddress a)
    {
        Assert.Equal(AccessAddressId, a.Id);
        Assert.Equal("Rådhuspladsen 1, 1550 København V", a.Adressebetegnelse);
        Assert.Equal(new DawaPostcode("1550", "København V"), a.Postnummer);
        Assert.Equal(new DawaMunicipality("0101", "København"), a.Kommune);
        Assert.Equal(12.56957768, a.Adgangspunkt.Longitude);
        Assert.Equal(55.6756275, a.Adgangspunkt.Latitude);
    }
}
