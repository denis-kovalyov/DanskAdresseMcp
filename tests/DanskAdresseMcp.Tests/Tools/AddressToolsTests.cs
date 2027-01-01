using System.ComponentModel;
using System.Globalization;
using System.Net;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using DanskAdresseMcp.Addresses;
using DanskAdresseMcp.Common;
using DanskAdresseMcp.Tools;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using static DanskAdresseMcp.Tests.Fixture;

namespace DanskAdresseMcp.Tests.Tools;

public class AddressToolsTests
{
    private static AddressTools Create(FakeHttpHandler handler, int toolTimeoutSeconds = 50) =>
        new(new AddressService(handler.CreateDawaClient()),
            Options.Create(new ServerOptions { ToolTimeoutSeconds = toolTimeoutSeconds }));

    private static string Text(CallToolResult result) => Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text;

    private static string Error(CallToolResult result)
    {
        Assert.True(result.IsError);
        return Text(result);
    }

    private static JsonElement Ok(CallToolResult result)
    {
        Assert.NotEqual(true, result.IsError);
        return JsonDocument.Parse(Text(result)).RootElement;
    }

    [Fact]
    public void Tools_are_published_under_the_names_their_descriptions_use()
    {
        var tools = typeof(AddressTools).GetMethods()
            .Select(m => (Method: m, Tool: m.GetCustomAttribute<McpServerToolAttribute>()))
            .Where(t => t.Tool is not null)
            .ToList();
        var names = tools.Select(t => t.Tool!.Name).ToList();

        Assert.Equal(["SearchAddresses", "GetAddress", "FindAddressByCoordinates", "GetDistanceByAddresses"], names);
        Assert.Equal(tools.Select(t => t.Method.Name), names);
        var mentioned = tools
            .SelectMany(t => Regex.Matches(t.Method.GetCustomAttribute<DescriptionAttribute>()!.Description, @"\b(?:Search|Get|Find)[A-Z]\w+"))
            .Select(m => m.Value);
        Assert.All(mentioned, name => Assert.Contains(name, names));
    }

    [Fact]
    public void Numbers_in_descriptions_match_the_constants()
    {
        // Attribute texts can't be built from double constants, so this keeps them in step.
        static string Describe(string method, string? parameter = null)
        {
            var m = typeof(AddressTools).GetMethod(method)!;
            ICustomAttributeProvider target = parameter is null ? m : m.GetParameters().Single(p => p.Name == parameter);
            return target.GetCustomAttributes(typeof(DescriptionAttribute), false).Cast<DescriptionAttribute>().Single().Description;
        }
        static string Invariant(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);

        Assert.Contains(Invariant($"({AddressTools.MinSearchResults}-{AddressTools.MaxSearchResults})"),
            Describe(nameof(AddressTools.SearchAddresses), "maxResults"));
        var reverse = Describe(nameof(AddressTools.FindAddressByCoordinates));
        Assert.Contains(Invariant($"within {AddressService.MaxReverseDistanceMeters / 1000} km"), reverse);
        Assert.Contains(Invariant($"up to {AddressService.MaxReverseDistanceMeters / 1000} km across the border"), reverse);
        Assert.Contains(Invariant(
            $"latitude about {Geo.DisplayMinLatitude}-{Geo.DisplayMaxLatitude}, longitude about {Geo.DisplayMinLongitude}-{Geo.DisplayMaxLongitude}"),
            reverse);
    }

    [Theory]
    [InlineData(5, 5)]
    [InlineData(0, 1)]
    [InlineData(-3, 1)]
    [InlineData(21, 20)]
    [InlineData(int.MaxValue, 20)]
    public async Task SearchAddresses_clamps_maxResults(int maxResults, int sent)
    {
        var handler = FakeHttpHandler.Always(HttpStatusCode.OK, Read(AutocompleteKoebenhavnJson));

        await Create(handler).SearchAddresses("Rådhuspladsen 1", maxResults, Ct);

        Assert.EndsWith($"&per_side={sent}", Assert.Single(handler.Requests).RequestUri!.AbsoluteUri);
    }

    [Fact]
    public async Task SearchAddresses_returns_our_output_model()
    {
        var tools = Create(FakeHttpHandler.Always(HttpStatusCode.OK, Read(AutocompleteKoebenhavnJson)));

        var json = Ok(await tools.SearchAddresses("Rådhuspladsen 1", ct: Ct));

        Assert.Equal(5, json.GetArrayLength());
        var first = json[0];
        Assert.Equal("22409c67-8b88-4c44-b4fb-4406762703b1", first.GetProperty("id").GetString());
        Assert.Equal("address", first.GetProperty("kind").GetString());
        Assert.Equal("Rådhuspladsen 1, 1., 1550 København V", first.GetProperty("text").GetString());
        Assert.Equal("0101", first.GetProperty("municipalityCode").GetString());
        Assert.Equal(55.6756275, first.GetProperty("latitude").GetDouble());
        Assert.Equal(12.56957768, first.GetProperty("longitude").GetDouble());
    }

    [Fact]
    public async Task SearchAddresses_reports_an_empty_query()
    {
        var handler = FakeHttpHandler.Unreachable();

        var message = Error(await Create(handler).SearchAddresses(" ", ct: Ct));

        Assert.Contains("search text is empty", message);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task SearchAddresses_reports_an_upstream_error()
    {
        var tools = Create(FakeHttpHandler.Always(HttpStatusCode.Unauthorized, Read(MissingKeyJson)));

        Assert.Contains("DkOpenData__DanskAdresseApi__ApiKey", Error(await tools.SearchAddresses("Rådhuspladsen 1", ct: Ct)));
    }

    [Fact]
    public async Task GetAddress_returns_the_address_with_municipality_name()
    {
        var tools = Create(FakeHttpHandler.Always(HttpStatusCode.OK, Read(AddressJson)));

        var json = Ok(await tools.GetAddress(AddressId, Ct));

        Assert.Equal(AddressId, json.GetProperty("id").GetString());
        Assert.Equal("1550", json.GetProperty("postcode").GetString());
        Assert.Equal("København V", json.GetProperty("city").GetString());
        Assert.Equal("0101", json.GetProperty("municipalityCode").GetString());
        Assert.Equal("København", json.GetProperty("municipalityName").GetString());
        Assert.False(json.TryGetProperty("distanceMeters", out _));
        // æ/ø/å stay readable for the model.
        Assert.Contains("\"text\": \"Rådhuspladsen 1, 1550 København V\"", Text(await tools.GetAddress(AddressId, Ct)));
    }

    [Theory]
    [InlineData("Rådhuspladsen 1", HttpStatusCode.OK)]
    [InlineData("11111111-2222-3333-4444-555555555555", HttpStatusCode.NotFound)]
    public async Task GetAddress_points_to_SearchAddresses_for_a_bad_or_unknown_id(string id, HttpStatusCode status)
    {
        var tools = Create(FakeHttpHandler.Always(status, Read(NotFoundJson)));

        Assert.EndsWith("Use SearchAddresses to find one.", Error(await tools.GetAddress(id, Ct)));
    }

    [Fact]
    public async Task FindAddressByCoordinates_returns_the_access_address()
    {
        var tools = Create(FakeHttpHandler.Always(HttpStatusCode.OK, Read(ReverseJson)));

        var json = Ok(await tools.FindAddressByCoordinates(55.6761, 12.5683, Ct));

        Assert.Equal(AccessAddressId, json.GetProperty("id").GetString());
        Assert.Equal("accessAddress", json.GetProperty("kind").GetString());
        // 95.80 m from (55.6761, 12.5683) to the fixture's access point (separate Python haversine).
        Assert.Equal(95.8, json.GetProperty("distanceMeters").GetDouble());
    }

    [Fact]
    public async Task FindAddressByCoordinates_reports_swapped_coordinates()
    {
        var handler = FakeHttpHandler.Unreachable();

        var message = Error(await Create(handler).FindAddressByCoordinates(12.5683, 55.6761, Ct));

        Assert.Contains("look swapped", message);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task GetDistanceByAddresses_returns_the_distance()
    {
        var tools = Create(FakeHttpHandler.Routes(
            ("/dawa/adresser/" + AddressId, HttpStatusCode.OK, Read(AddressJson)),
            ("/dawa/adresser/autocomplete", HttpStatusCode.OK, Read(AutocompleteAarhusJson))));

        var json = Ok(await tools.GetDistanceByAddresses(AddressId, "Rådhuspladsen 2, 8000 Aarhus", Ct));

        // 156 705.46 m by a separate Python haversine on the fixture coordinates.
        Assert.Equal(156_705.5, json.GetProperty("meters").GetDouble());
        Assert.Equal(156.705, json.GetProperty("kilometers").GetDouble());
        Assert.Equal(AddressId, json.GetProperty("from").GetProperty("id").GetString());
        Assert.Equal("1148a560-21dc-41ed-87d1-94d1b766f48d", json.GetProperty("to").GetProperty("id").GetString());
        Assert.Contains("Not a driving", json.GetProperty("method").GetString());
    }

    [Theory]
    [InlineData("", "Aarhus", "fromAddress is empty.")]
    [InlineData("Aarhus", " ", "toAddress is empty.")]
    [InlineData("", " ", "fromAddress and toAddress are empty.")]
    public async Task GetDistanceByAddresses_names_the_empty_parameter(string from, string to, string message)
    {
        var handler = FakeHttpHandler.Unreachable();

        Assert.StartsWith(message, Error(await Create(handler).GetDistanceByAddresses(from, to, Ct)));
        Assert.Empty(handler.Requests);
    }

    [Theory]
    [InlineData("[]", "No Danish address matches 'Nowhere 1'")]
    [InlineData("[null]", "sent an address record that could not be read")]
    [InlineData("""[{"tekst": "Nowhere 1", "adresse": {"id": "x", "x": 0, "y": 0}}]""", "has an unusable coordinate")]
    public async Task GetDistanceByAddresses_suggests_SearchAddresses_when_free_text_has_no_usable_match(string autocomplete, string reason)
    {
        var tools = Create(FakeHttpHandler.Always(HttpStatusCode.OK, autocomplete));

        var message = Error(await tools.GetDistanceByAddresses("Nowhere 1", "Nowhere 2", Ct));

        Assert.StartsWith("Could not resolve the first address 'Nowhere 1'", message);
        Assert.Contains(reason, message);
        Assert.EndsWith("Try SearchAddresses and pass the id instead.", message);
    }

    [Fact]
    public async Task GetDistanceByAddresses_suggests_a_search_for_an_unknown_id()
    {
        const string unknownId = "11111111-2222-3333-4444-555555555555";
        // The unknown id is not found as an address or as an access address; the other address resolves normally.
        var tools = Create(FakeHttpHandler.Routes(
            (unknownId, HttpStatusCode.NotFound, Read(NotFoundJson)),
            ("/dawa/adresser/" + AddressId, HttpStatusCode.OK, Read(AddressJson))));

        var message = Error(await tools.GetDistanceByAddresses(unknownId, AddressId, Ct));

        Assert.Equal($"Could not resolve the first address '{unknownId}': No address or access address has the id {unknownId}. " +
                     "Use SearchAddresses to find one.", message);
    }

    [Fact]
    public async Task A_call_over_the_tool_timeout_returns_a_readable_error()
    {
        var tools = Create(FakeHttpHandler.Hanging(), toolTimeoutSeconds: 1);

        var message = Error(await tools.SearchAddresses("Rådhuspladsen 1", ct: Ct));

        Assert.Equal("SearchAddresses took longer than 1 s; try again in a minute.", message);
    }

    [Fact]
    public async Task An_upstream_timeout_suggests_trying_again()
    {
        var tools = Create(new FakeHttpHandler((_, _) =>
            Task.FromException<HttpResponseMessage>(new Polly.Timeout.TimeoutRejectedException())));

        Assert.EndsWith("did not answer in time. Try again in a minute.", Error(await tools.GetAddress(AddressId, Ct)));
    }

    [Fact]
    public async Task An_open_circuit_is_a_tool_error_not_an_exception()
    {
        var tools = Create(new FakeHttpHandler((_, _) =>
            Task.FromException<HttpResponseMessage>(new Polly.CircuitBreaker.BrokenCircuitException())));

        Assert.Contains("temporarily unavailable", Error(await tools.SearchAddresses("Rådhuspladsen 1", ct: Ct)));
    }

    [Fact]
    public async Task Caller_cancellation_is_thrown_with_the_callers_token()
    {
        using var caller = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
        var tools = Create(FakeHttpHandler.Hanging());

        var ex = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => tools.GetAddress(AddressId, caller.Token));

        Assert.Equal(caller.Token, ex.CancellationToken);
    }
}
