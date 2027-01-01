using System.Globalization;
using DanskAdresseMcp.Common;
using DanskAdresseMcp.Dawa;

namespace DanskAdresseMcp.Addresses;

/// <summary>Address lookup, resolving, reverse geocoding and distances on top of DanskAdresseAPI.</summary>
public sealed class AddressService(DawaClient dawa)
{
    /// <summary>A reverse lookup farther away than this is not "the address at" the coordinate.</summary>
    public const double MaxReverseDistanceMeters = 3_000;

    public const string DistanceMethod =
        "Straight-line (great-circle) distance, haversine formula on WGS84 coordinates. Not a driving or walking route distance.";

    private const string ExampleId = "0a3f507a-ec01-32b8-e044-0003ba298018";

    public async Task<Result<IReadOnlyList<Address>>> SearchAsync(string query, int max, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(query))
            return Result<IReadOnlyList<Address>>.Fail(ErrorKind.InvalidInput,
                "The search text is empty. Give part of a Danish address, e.g. 'Rådhuspladsen 1'.");

        var found = await dawa.AutocompleteAsync(query.Trim(), max, ct);
        if (!found.IsOk) return Result<IReadOnlyList<Address>>.Fail(found.Error);

        // Skip unreadable records and those without a usable coordinate: one bad record should not hide the good matches.
        var addresses = found.Value
            .Select(CheckedFromAutocomplete)
            .Where(address => address.IsOk)
            .Select(address => address.Value!)
            .ToList();
        if (addresses.Count == 0 && found.Value.Count > 0)
            return Result<IReadOnlyList<Address>>.Fail(ErrorKind.UnusableRecord,
                "DanskAdresseAPI returned only address records it couldn't use (unreadable, or without a usable coordinate).");

        return Result<IReadOnlyList<Address>>.Ok(addresses);
    }

    /// <summary>Looks up an address id, falling back to an access-address id (reverse geocoding returns those).</summary>
    public async Task<Result<Address>> GetByIdAsync(string id, CancellationToken ct)
    {
        if (!Guid.TryParse(id?.Trim(), out var guid))
            return Result<Address>.Fail(ErrorKind.InvalidInput,
                $"'{id}' is not an address id. An id is a UUID such as {ExampleId}.");

        var canonical = guid.ToString("D");
        var address = await dawa.GetAddressAsync(canonical, ct);
        if (address.IsOk) return Checked(FromAddress(address.Value));
        if (address.Error.Kind != ErrorKind.NotFound) return Result<Address>.Fail(address.Error);

        var access = await dawa.GetAccessAddressAsync(canonical, ct);
        if (access.IsOk) return Checked(FromAccessAddress(access.Value));
        if (access.Error.Kind == ErrorKind.NotFound)
            return Result<Address>.Fail(ErrorKind.NotFound, $"No address or access address has the id {canonical}.");

        return Result<Address>.Fail(access.Error.Kind,
            $"No address has the id {canonical}, and looking it up as an access address failed: {access.Error.Message}");
    }

    /// <summary>The nearest access address to a WGS84 coordinate in Denmark.</summary>
    public async Task<Result<Address>> ReverseAsync(double lat, double lon, CancellationToken ct)
    {
        var point = Invariant($"({lat}, {lon})");
        if (!Geo.IsValidCoordinate(lat, lon))
            return Result<Address>.Fail(ErrorKind.InvalidInput,
                $"{point} is not a valid coordinate: latitude must be between -90 and 90, longitude between -180 and 180.");

        if (!Geo.IsInDenmark(lat, lon))
        {
            var message = point + Invariant(
                $" is outside Denmark (latitude about {Geo.DisplayMinLatitude} to {Geo.DisplayMaxLatitude}, longitude about {Geo.DisplayMinLongitude} to {Geo.DisplayMaxLongitude}).");
            if (Geo.IsInDenmark(lon, lat))
                message += Invariant($" Latitude and longitude look swapped: did you mean ({lon}, {lat})? Latitude comes first.");
            return Result<Address>.Fail(ErrorKind.InvalidInput, message);
        }

        var found = await dawa.ReverseAsync(lat, lon, ct);
        if (!found.IsOk) return Result<Address>.Fail(found.Error);

        var address = Checked(FromAccessAddress(found.Value));
        if (!address.IsOk) return address;

        var meters = Geo.Haversine(lat, lon, address.Value.Latitude, address.Value.Longitude);
        if (meters > MaxReverseDistanceMeters)
            return Result<Address>.Fail(ErrorKind.NotFound, Invariant(
                $"The nearest Danish address ({address.Value.Text}) is {meters / 1000:0.0} km from {point}, so the point is probably outside Denmark or at sea."));

        return Result<Address>.Ok(address.Value with { DistanceMeters = Math.Round(meters, 1) });
    }

    /// <summary>An id (UUID) or free text, resolved to one address; free text takes the best autocomplete match.</summary>
    public async Task<Result<Address>> ResolveAsync(string input, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input))
            return Result<Address>.Fail(ErrorKind.InvalidInput, "The address is empty.");

        input = input.Trim();
        if (Guid.TryParse(input, out _))
            return await GetByIdAsync(input, ct);

        var found = await dawa.AutocompleteAsync(input, 1, ct);
        if (!found.IsOk) return Result<Address>.Fail(found.Error);
        if (found.Value.Count == 0)
            return Result<Address>.Fail(ErrorKind.NotFound, $"No Danish address matches '{input}'.");

        return CheckedFromAutocomplete(found.Value[0]);
    }

    public async Task<Result<Distance>> GetDistanceAsync(string from, string to, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(from))
            return Result<Distance>.Fail(ErrorKind.InvalidInput, "The first address is empty.");
        if (string.IsNullOrWhiteSpace(to))
            return Result<Distance>.Fail(ErrorKind.InvalidInput, "The second address is empty.");
        from = from.Trim();
        to = to.Trim();

        var resolveFrom = ResolveAsync(from, ct);
        var resolveTo = ResolveAsync(to, ct);
        await Task.WhenAll(resolveFrom, resolveTo);

        var a = resolveFrom.Result;
        if (!a.IsOk)
            return Result<Distance>.Fail(new Error(a.Error.Kind,
                $"Could not resolve the first address '{from}': {a.Error.Message}", from));
        var b = resolveTo.Result;
        if (!b.IsOk)
            return Result<Distance>.Fail(new Error(b.Error.Kind,
                $"Could not resolve the second address '{to}': {b.Error.Message}", to));

        var meters = Geo.Haversine(a.Value.Latitude, a.Value.Longitude, b.Value.Latitude, b.Value.Longitude);
        return Result<Distance>.Ok(new Distance(a.Value, b.Value,
            Meters: Math.Round(meters, 1), Kilometers: Math.Round(meters / 1000, 3), DistanceMethod));
    }

    private static Address FromAddress(DawaAddress a) =>
        FromAccessAddress(a.Adgangsadresse) with { Id = a.Id, Kind = AddressKind.Address, Text = a.Adressebetegnelse };

    private static Address FromAccessAddress(DawaAccessAddress a) =>
        new(a.Id, AddressKind.AccessAddress, a.Adressebetegnelse, a.Postnummer?.Nr, a.Postnummer?.Navn, a.Kommune?.Kode,
            a.Kommune?.Navn, a.Adgangspunkt.Latitude, a.Adgangspunkt.Longitude);

    /// <summary>A record the API sent but we could not read (null) is unusable, like one without a coordinate.</summary>
    private static Result<Address> CheckedFromAutocomplete(DawaAutocompleteItem? item) =>
        item is null
            ? Result<Address>.Fail(ErrorKind.UnusableRecord, "DanskAdresseAPI sent an address record that could not be read.")
            : Checked(new Address(item.Adresse.Id, AddressKind.Address, item.Tekst, item.Adresse.Postnr, item.Adresse.Postnrnavn,
                item.Adresse.Kommunekode, MunicipalityName: null, item.Adresse.Latitude ?? double.NaN, item.Adresse.Longitude ?? double.NaN));

    /// <summary>Rejects records whose coordinate would give wrong distances or a wrong place.</summary>
    private static Result<Address> Checked(Address a) =>
        Geo.IsValidCoordinate(a.Latitude, a.Longitude) && Geo.IsInDenmark(a.Latitude, a.Longitude)
            ? Result<Address>.Ok(a)
            : Result<Address>.Fail(ErrorKind.UnusableRecord, Invariant(
                $"The address record {a.Id} ('{a.Text}') has an unusable coordinate ({a.Latitude}, {a.Longitude})."));

    private static string Invariant(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);
}
