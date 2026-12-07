# 0002. Use DanskAdresseAPI as the address source

- Status: Accepted
- Date: 2026-12-05

## Context

The server needs authoritative Danish address data: free-text search, lookup by id, reverse geocoding and coordinates.
DAWA (Danmarks Adressers Web API) defined the de-facto JSON API for this, and many tools and examples use it, but it is
being retired by the Danish authorities in favour of Datafordeleren, whose API is different and harder to use.
DanskAdresseAPI offers a DAWA-compatible endpoint (`https://api.danskadresseapi.dk/dawa/`) on current data, with
an API key.

## Decision

We will use DanskAdresseAPI's DAWA-compatible endpoint, with a Bearer API key from configuration
(`DkOpenData__DanskAdresseApi__ApiKey`). All calls go through `DawaClient`, the only class that does HTTP.

## Consequences

- We can use the well-documented DAWA request and response shapes, and the DTOs in `Dawa/` follow them.
- Users need an API key. The server starts without one and every tool then explains how to set it, so a missing key
  is visible to the model instead of a server that fails to start.
- We depend on a third-party service. Keeping HTTP in one class keeps a switch to another provider (for example
  Datafordeleren) limited to `Dawa/` and the mapping in `AddressService`.
