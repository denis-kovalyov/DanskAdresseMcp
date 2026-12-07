# Recorded API responses

Real responses captured on 2026-12-02 (the Copenhagen autocomplete on 2026-12-07) for Københavns Rådhus (Rådhuspladsen 1, 1550 København V) with curl,
using exactly the URLs and queries the server sends.
They check that the parsers work on what the APIs really return (all fields, real nesting, real error bodies).
Edge cases (HTML pages, empty bodies, wrong shapes) stay as small hand-written JSON in the tests.

| File | Source | Request |
|---|---|---|
| `dawa-address-by-id.json` | DanskAdresseAPI | `GET /dawa/adresser/70865c44-d570-44e7-a6f5-6f7c90add725` |
| `dawa-autocomplete-raadhuspladsen-1-koebenhavn.json` | DanskAdresseAPI | `GET /dawa/adresser/autocomplete?q=Rådhuspladsen 1, 1550 København&per_side=5` |
| `dawa-autocomplete-raadhuspladsen-2-aarhus.json` | DanskAdresseAPI | `GET /dawa/adresser/autocomplete?q=Rådhuspladsen 2, 8000 Aarhus&per_side=1` |
| `dawa-reverse-raadhuspladsen.json` | DanskAdresseAPI | `GET /dawa/adgangsadresser/reverse?x=12.56957768&y=55.6756275` |
| `dawa-access-address-by-id.json` | DanskAdresseAPI | `GET /dawa/adgangsadresser/0a3f507a-ec01-32b8-e044-0003ba298018` (the id the reverse lookup returned; identical content) |
| `dawa-error-404-unknown-id.json` | DanskAdresseAPI | `GET /dawa/adresser/11111111-2222-3333-4444-555555555555` |
| `dawa-error-missing-key.json` | DanskAdresseAPI | autocomplete without `Authorization`. A *wrong* key returned the identical body. |

Notes:

- `dawa-autocomplete-raadhuspladsen-1-koebenhavn.json` holds five units of Københavns Rådhus: they share the City Hall's
  access address, and four have a floor but no door. No residential addresses.
- No API key appears in any file. To refresh a fixture, capture it again the same way and update the
  expected values in the tests (they are checked against an independent calculation, not copied from the code).
