using System.Text.Json.Serialization;

namespace DanskAdresseMcp.Dawa;

// Only the DAWA fields we use. With RespectRequiredConstructorParameters every constructor parameter without a
// default is required, and RespectNullableAnnotations rejects null for a non-nullable one: a record without them is
// "unexpected". Every nullable parameter defaults to null, so a missing optional key or a missing coordinate is
// allowed; callers reject a record without a usable coordinate.

/// <summary>Access address (adgangsadresse): <c>adgangsadresser/{id}</c> and <c>adgangsadresser/reverse</c>.</summary>
internal sealed record DawaAccessAddress(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("adressebetegnelse")] string Adressebetegnelse,
    [property: JsonPropertyName("adgangspunkt")] DawaAccessPoint Adgangspunkt,
    [property: JsonPropertyName("postnummer")] DawaPostcode? Postnummer = null,
    [property: JsonPropertyName("kommune")] DawaMunicipality? Kommune = null);

internal sealed record DawaPostcode(
    [property: JsonPropertyName("nr")] string Nr,
    [property: JsonPropertyName("navn")] string Navn);

internal sealed record DawaMunicipality(
    [property: JsonPropertyName("kode")] string Kode,
    [property: JsonPropertyName("navn")] string Navn);

internal sealed record DawaAccessPoint(
    [property: JsonPropertyName("koordinater")] IReadOnlyList<double?>? Koordinater = null)
{
    // DAWA coordinates are [longitude, latitude] (x, y). NaN when missing, so callers reject them.
    [JsonIgnore] public double Longitude => Koordinater is { Count: >= 2 } k ? k[0] ?? double.NaN : double.NaN;
    [JsonIgnore] public double Latitude => Koordinater is { Count: >= 2 } k ? k[1] ?? double.NaN : double.NaN;
}

/// <summary>Address (adresse, may include floor and door): <c>adresser/{id}</c>.</summary>
internal sealed record DawaAddress(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("adressebetegnelse")] string Adressebetegnelse,
    [property: JsonPropertyName("adgangsadresse")] DawaAccessAddress Adgangsadresse,
    [property: JsonPropertyName("etage")] string? Etage = null,
    [property: JsonPropertyName("dør")] string? Dør = null);

/// <summary>One suggestion from <c>adresser/autocomplete</c>.</summary>
internal sealed record DawaAutocompleteItem(
    [property: JsonPropertyName("tekst")] string Tekst,
    [property: JsonPropertyName("adresse")] DawaAutocompleteAddress Adresse);

internal sealed record DawaAutocompleteAddress(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("postnr")] string? Postnr = null,
    [property: JsonPropertyName("postnrnavn")] string? Postnrnavn = null,
    [property: JsonPropertyName("kommunekode")] string? Kommunekode = null,
    [property: JsonPropertyName("adgangsadresseid")] string? Adgangsadresseid = null,
    [property: JsonPropertyName("x")] double? Longitude = null,
    [property: JsonPropertyName("y")] double? Latitude = null);

/// <summary>DAWA error body: <c>{ type, title, details }</c>.</summary>
internal sealed record DawaErrorBody(
    [property: JsonPropertyName("type")] string? Type = null,
    [property: JsonPropertyName("title")] string? Title = null);
