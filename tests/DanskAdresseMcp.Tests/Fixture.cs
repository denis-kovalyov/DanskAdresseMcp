using DanskAdresseMcp.Addresses;

namespace DanskAdresseMcp.Tests;

/// <summary>
/// Recorded real API responses in Fixtures/ (see its README), the ids in them and the address tests expect from them.
/// Test files use it with <c>using static</c>.
/// </summary>
internal static class Fixture
{
    public const string AddressJson = "dawa-address-by-id.json";
    public const string AccessAddressJson = "dawa-access-address-by-id.json";
    public const string ReverseJson = "dawa-reverse-raadhuspladsen.json";
    public const string AutocompleteKoebenhavnJson = "dawa-autocomplete-raadhuspladsen-1-koebenhavn.json";
    public const string AutocompleteAarhusJson = "dawa-autocomplete-raadhuspladsen-2-aarhus.json";
    public const string NotFoundJson = "dawa-error-404-unknown-id.json";
    public const string MissingKeyJson = "dawa-error-missing-key.json";

    /// <summary>Københavns Rådhus, Rådhuspladsen 1: the address and its access address (building entrance).</summary>
    public const string AddressId = "70865c44-d570-44e7-a6f5-6f7c90add725";
    public const string AccessAddressId = "0a3f507a-ec01-32b8-e044-0003ba298018";

    /// <summary>Københavns Rådhus as the address fixture describes it.</summary>
    public static readonly Address Raadhus = new(AddressId, AddressKind.Address, "Rådhuspladsen 1, 1550 København V",
        "1550", "København V", "0101", "København", 55.6756275, 12.56957768);

    public static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static string Read(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));
}
