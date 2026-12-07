using System.Text.Json.Serialization;

namespace DanskAdresseMcp.Dawa;

// Only the DAWA fields we use. Non-nullable members are required: a response without them is "unexpected".

/// <summary>Access address (adgangsadresse): <c>adgangsadresser/{id}</c> and <c>adgangsadresser/reverse</c>.</summary>
internal sealed record DawaAccessAddress(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("adressebetegnelse")] string Adressebetegnelse,
    [property: JsonPropertyName("postnummer")] DawaPostcode? Postnummer,
    [property: JsonPropertyName("kommune")] DawaMunicipality? Kommune,
    [property: JsonPropertyName("adgangspunkt")] DawaAccessPoint Adgangspunkt);

internal sealed record DawaPostcode(
    [property: JsonPropertyName("nr")] string Nr,
    [property: JsonPropertyName("navn")] string Navn);

internal sealed record DawaMunicipality(
    [property: JsonPropertyName("kode")] string Kode,
    [property: JsonPropertyName("navn")] string Navn);

internal sealed record DawaAccessPoint(
    [property: JsonPropertyName("koordinater")] IReadOnlyList<double> Koordinater)
{
    // DAWA coordinates are [longitude, latitude] (x, y). NaN when missing, so callers reject them.
    [JsonIgnore] public double Longitude => Koordinater.Count >= 2 ? Koordinater[0] : double.NaN;
    [JsonIgnore] public double Latitude => Koordinater.Count >= 2 ? Koordinater[1] : double.NaN;
}

/// <summary>Address (adresse, may include floor and door): <c>adresser/{id}</c>.</summary>
internal sealed record DawaAddress(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("adressebetegnelse")] string Adressebetegnelse,
    [property: JsonPropertyName("etage")] string? Etage,
    [property: JsonPropertyName("dør")] string? Dør,
    [property: JsonPropertyName("adgangsadresse")] DawaAccessAddress Adgangsadresse);

/// <summary>One suggestion from <c>adresser/autocomplete</c>.</summary>
internal sealed record DawaAutocompleteItem(
    [property: JsonPropertyName("tekst")] string Tekst,
    [property: JsonPropertyName("adresse")] DawaAutocompleteAddress Adresse);

internal sealed record DawaAutocompleteAddress(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("postnr")] string? Postnr,
    [property: JsonPropertyName("postnrnavn")] string? Postnrnavn,
    [property: JsonPropertyName("kommunekode")] string? Kommunekode,
    [property: JsonPropertyName("adgangsadresseid")] string? Adgangsadresseid,
    [property: JsonPropertyName("x")] double Longitude,
    [property: JsonPropertyName("y")] double Latitude);

/// <summary>DAWA error body: <c>{ type, title, details }</c>.</summary>
internal sealed record DawaErrorBody(
    [property: JsonPropertyName("type")] string? Type,
    [property: JsonPropertyName("title")] string? Title);
