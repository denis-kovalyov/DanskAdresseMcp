using System.Net;
using System.Text.Json.Nodes;
using DanskAdresseMcp.Addresses;
using DanskAdresseMcp.Common;

namespace DanskAdresseMcp.Tests.Addresses;

public class AddressServiceTests
{
    private const string AddressId = "70865c44-d570-44e7-a6f5-6f7c90add725";
    private const string AccessAddressId = "0a3f507a-ec01-32b8-e044-0003ba298018";
    private const string AddressUrl = "/dawa/adresser/" + AddressId;
    private const string AccessAddressUrl = "/dawa/adgangsadresser/" + AccessAddressId;

    // Københavns Rådhus as in the fixtures.
    private static readonly Address Raadhus = new(AddressId, AddressKind.Address, "Rådhuspladsen 1, 1550 København V",
        "1550", "København V", "0101", "København", 55.6756275, 12.56957768);

    private static readonly (string, HttpStatusCode, string) AddressFound = (AddressUrl, HttpStatusCode.OK, Fixture.Read("dawa-address-by-id.json"));
    private static readonly (string, HttpStatusCode, string) AddressMissing = (AddressUrl, HttpStatusCode.NotFound, Fixture.Read("dawa-error-404-unknown-id.json"));
    private static readonly (string, HttpStatusCode, string) AccessAddressFound = (AccessAddressUrl, HttpStatusCode.OK, Fixture.Read("dawa-access-address-by-id.json"));

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static (AddressService Service, FakeHttpHandler Handler) Create(FakeHttpHandler handler) =>
        (new AddressService(handler.CreateDawaClient()), handler);

    [Fact]
    public async Task Search_maps_autocomplete_results()
    {
        var (service, handler) = Create(FakeHttpHandler.Always(HttpStatusCode.OK, Fixture.Read("dawa-autocomplete-raadhuspladsen-1-koebenhavn.json")));

        var result = await service.SearchAsync("  Rådhuspladsen 1 ", 5, Ct);

        Assert.Equal(5, result.Value!.Count);
        Assert.Equal(new Address("22409c67-8b88-4c44-b4fb-4406762703b1", AddressKind.Address, "Rådhuspladsen 1, 1., 1550 København V",
            "1550", "København V", "0101", null, 55.6756275, 12.56957768), result.Value[0]);
        Assert.EndsWith("autocomplete?q=R%C3%A5dhuspladsen%201&per_side=5", Assert.Single(handler.Requests).RequestUri!.AbsoluteUri);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Search_rejects_empty_query_without_a_request(string query)
    {
        var (service, handler) = Create(FakeHttpHandler.Unreachable());

        var result = await service.SearchAsync(query, 5, Ct);

        Assert.Equal(ErrorKind.InvalidInput, result.Error!.Kind);
        Assert.Empty(handler.Requests);
    }

    // Records the API sent but we can't use: no usable coordinate, or not readable at all.
    private const string ZeroCoordinate = """{"tekst": "Nullø 1", "adresse": {"id": "x", "x": 0, "y": 0}}""";
    private const string NullAdresse = """{"tekst": "Nullø 2", "adresse": null}""";
    private const string TextCoordinate = """{"tekst": "Nullø 3", "adresse": {"id": "z", "x": "12.5", "y": 55.6}}""";

    [Theory]
    [InlineData("[" + ZeroCoordinate + "]")]
    [InlineData("[null, " + NullAdresse + ", " + TextCoordinate + "]")]
    public async Task Search_rejects_a_list_of_only_unusable_records(string json)
    {
        var (service, _) = Create(FakeHttpHandler.Always(HttpStatusCode.OK, json));

        var result = await service.SearchAsync("Nullø", 5, Ct);

        Assert.Equal(ErrorKind.UnusableRecord, result.Error!.Kind);
        Assert.Equal("DanskAdresseAPI returned only address records it couldn't use (unreadable, or without a usable coordinate).",
            result.Error.Message);
    }

    [Theory]
    [InlineData(""", "x": null, "y": null""")]
    [InlineData("")]
    public async Task Search_skips_records_without_a_usable_coordinate(string coordinates)
    {
        var good = JsonNode.Parse(Fixture.Read("dawa-autocomplete-raadhuspladsen-1-koebenhavn.json"))!.AsArray()[0]!.ToJsonString();
        var json = $$$"""
        [{"tekst": "Nullø 1", "adresse": {"id": "x", "postnr": null, "postnrnavn": null,
          "kommunekode": null, "adgangsadresseid": null{{{coordinates}}}}}, {{{good}}}]
        """;
        var (service, _) = Create(FakeHttpHandler.Always(HttpStatusCode.OK, json));

        var result = await service.SearchAsync("Rådhuspladsen 1", 5, Ct);

        Assert.Equal("Rådhuspladsen 1, 1., 1550 København V", Assert.Single(result.Value!).Text); // the fixture's first record
    }

    [Theory]
    [InlineData("null")]
    [InlineData(NullAdresse)]
    [InlineData(TextCoordinate)]
    public async Task Search_skips_records_that_cannot_be_read(string bad)
    {
        var good = JsonNode.Parse(Fixture.Read("dawa-autocomplete-raadhuspladsen-1-koebenhavn.json"))!.AsArray()[0]!.ToJsonString();
        var (service, _) = Create(FakeHttpHandler.Always(HttpStatusCode.OK, $"[{bad}, {good}]"));

        var result = await service.SearchAsync("Rådhuspladsen 1", 5, Ct);

        Assert.Equal("Rådhuspladsen 1, 1., 1550 København V", Assert.Single(result.Value!).Text); // the fixture's first record
    }

    [Theory]
    [InlineData("null")]
    [InlineData(ZeroCoordinate)]
    public async Task Resolve_fails_when_the_best_match_is_unusable(string first)
    {
        var (service, _) = Create(FakeHttpHandler.Always(HttpStatusCode.OK, $"[{first}]"));

        var result = await service.ResolveAsync("Nullø 1", Ct);

        Assert.Equal(ErrorKind.UnusableRecord, result.Error!.Kind);
    }

    [Fact]
    public async Task GetById_finds_an_address_and_sends_the_canonical_id()
    {
        var (service, handler) = Create(FakeHttpHandler.Routes(AddressFound));

        var result = await service.GetByIdAsync(" {70865C44-D570-44E7-A6F5-6F7C90ADD725} ", Ct);

        Assert.Equal(Raadhus, result.Value);
        Assert.EndsWith(AddressUrl, Assert.Single(handler.Requests).RequestUri!.AbsoluteUri);
    }

    [Fact]
    public async Task GetById_falls_back_to_the_access_address()
    {
        var (service, handler) = Create(FakeHttpHandler.Routes(
            ("/dawa/adresser/" + AccessAddressId, HttpStatusCode.NotFound, Fixture.Read("dawa-error-404-unknown-id.json")),
            AccessAddressFound));

        var result = await service.GetByIdAsync(AccessAddressId, Ct);

        Assert.Equal(Raadhus with { Id = AccessAddressId, Kind = AddressKind.AccessAddress }, result.Value);
        Assert.Equal(2, handler.Requests.Count);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Rådhuspladsen 1")]
    [InlineData("70865c44")]
    public async Task GetById_rejects_an_invalid_id_without_a_request(string id)
    {
        var (service, handler) = Create(FakeHttpHandler.Unreachable());

        var result = await service.GetByIdAsync(id, Ct);

        Assert.Equal(ErrorKind.InvalidInput, result.Error!.Kind);
        Assert.Contains("is not an address id", result.Error.Message);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task GetById_reports_an_unknown_id_as_not_found()
    {
        const string unknownId = "11111111-2222-3333-4444-555555555555";
        var (service, handler) = Create(FakeHttpHandler.Always(HttpStatusCode.NotFound, Fixture.Read("dawa-error-404-unknown-id.json")));

        var result = await service.GetByIdAsync(unknownId, Ct);

        Assert.Equal(new Error(ErrorKind.NotFound, $"No address or access address has the id {unknownId}."), result.Error);
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task GetById_reports_both_problems_when_the_fallback_fails_otherwise()
    {
        var (service, _) = Create(FakeHttpHandler.Routes(AddressMissing, ("/dawa/adgangsadresser/", HttpStatusCode.InternalServerError, "")));

        var result = await service.GetByIdAsync(AddressId, Ct);

        Assert.Equal(ErrorKind.Upstream, result.Error!.Kind);
        Assert.Contains($"No address has the id {AddressId}", result.Error.Message);
        Assert.Contains("returned an error (500)", result.Error.Message);
    }

    [Fact]
    public async Task Reverse_returns_the_nearest_access_address_within_3_km()
    {
        var (service, handler) = Create(FakeHttpHandler.Always(HttpStatusCode.OK, Fixture.Read("dawa-reverse-raadhuspladsen.json")));

        var result = await service.ReverseAsync(55.6761, 12.5683, Ct);

        Assert.Equal(Raadhus with { Id = AccessAddressId, Kind = AddressKind.AccessAddress }, result.Value);
        Assert.EndsWith("reverse?x=12.5683&y=55.6761", Assert.Single(handler.Requests).RequestUri!.AbsoluteUri);
    }

    [Fact]
    public async Task Reverse_rejects_an_address_more_than_3_km_away()
    {
        var (service, _) = Create(FakeHttpHandler.Always(HttpStatusCode.OK, Fixture.Read("dawa-reverse-raadhuspladsen.json")));

        // 8.27 km from the fixture's access point (separate Python haversine).
        var result = await service.ReverseAsync(55.75, 12.57, Ct);

        Assert.Equal(ErrorKind.NotFound, result.Error!.Kind);
        Assert.Contains("is 8.3 km from (55.75, 12.57)", result.Error.Message);
        Assert.Contains("probably outside Denmark or at sea", result.Error.Message);
    }

    [Theory]
    [InlineData(12.5683, 55.6761, "look swapped: did you mean (55.6761, 12.5683)?")]
    [InlineData(59.3293, 18.0686, "(59.3293, 18.0686) is outside Denmark (latitude about 54.5 to 57.8, longitude about 8 to 15.2).")]
    [InlineData(double.NaN, 12.5683, "(NaN, 12.5683) is not a valid coordinate")]
    [InlineData(91, 12.5683, "is not a valid coordinate")]
    public async Task Reverse_rejects_coordinates_outside_Denmark_without_a_request(double lat, double lon, string message)
    {
        var (service, handler) = Create(FakeHttpHandler.Unreachable());

        var result = await service.ReverseAsync(lat, lon, Ct);

        Assert.Equal(ErrorKind.InvalidInput, result.Error!.Kind);
        Assert.Contains(message, result.Error.Message);
        Assert.Equal(message.Contains("swapped"), result.Error.Message.Contains("swapped"));
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task Distance_between_Copenhagen_and_Aarhus_city_halls()
    {
        var (service, handler) = Create(FakeHttpHandler.Routes(
            AddressFound,
            ("/dawa/adresser/autocomplete", HttpStatusCode.OK, Fixture.Read("dawa-autocomplete-raadhuspladsen-2-aarhus.json"))));

        var result = await service.GetDistanceAsync(AddressId, "Rådhuspladsen 2, 8000 Aarhus", Ct);

        var d = result.Value!;
        Assert.Equal(Raadhus, d.From);
        Assert.Equal(new Address("1148a560-21dc-41ed-87d1-94d1b766f48d", AddressKind.Address, "Rådhuspladsen 2, 2., 8000 Aarhus C",
            "8000", "Aarhus C", "0751", null, 56.15263055, 10.20320628), d.To);
        // 156 705.46 m by a separate Python haversine on the fixture coordinates.
        Assert.Equal(156_705.5, d.Meters);
        Assert.Equal(156.705, d.Kilometers);
        Assert.Contains("Not a driving or walking route", d.Method);
        Assert.Contains(handler.Requests, r => r.RequestUri!.AbsoluteUri.EndsWith("&per_side=1", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Distance_names_the_input_that_could_not_be_resolved()
    {
        var (service, _) = Create(FakeHttpHandler.Routes(AddressFound, ("/dawa/adresser/autocomplete", HttpStatusCode.OK, "[]")));

        var result = await service.GetDistanceAsync(AddressId, "Nowhere 999", Ct);

        Assert.Equal(new Error(ErrorKind.NotFound,
            "Could not resolve the second address 'Nowhere 999': No Danish address matches 'Nowhere 999'.", Input: "Nowhere 999"),
            result.Error);
    }

    [Theory]
    [InlineData("", "Aarhus", "The first address is empty.")]
    [InlineData("Aarhus", "  ", "The second address is empty.")]
    public async Task Distance_validates_both_inputs_before_any_request(string from, string to, string message)
    {
        var (service, handler) = Create(FakeHttpHandler.Unreachable());

        var result = await service.GetDistanceAsync(from, to, Ct);

        Assert.Equal(new Error(ErrorKind.InvalidInput, message), result.Error);
        Assert.Empty(handler.Requests);
    }
}
