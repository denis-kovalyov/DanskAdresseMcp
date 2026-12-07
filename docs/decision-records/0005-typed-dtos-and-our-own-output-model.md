# 0005. Typed DTOs and our own output model

- Status: Accepted
- Date: 2026-12-05

## Context

DAWA responses are large, nested and in Danish (`adgangsadresse`, `postnummer`, `kommune`), with coordinates as
`[longitude, latitude]`. Passing them to the model wastes context and invites mistakes such as swapped coordinates.
Walking the JSON by hand (`JsonNode`) spreads knowledge of the format through the code and fails late and unclearly
when the format changes.

## Decision

We will parse DAWA JSON into typed DTOs (`Dawa/DawaDtos.cs`) with `System.Text.Json`, respecting nullable annotations
and required properties, and map them to our own output model (`Address`, `Distance`). The `[longitude, latitude]`
mapping exists in exactly one place. Output is serialized with `Json.Options`: camelCase, indented, æ/ø/å unescaped.

## Consequences

- The model gets a small, stable, English shape that is the same for every tool, with an explicit `kind`
  (`address` or `accessAddress`).
- A change in the DAWA format fails at parsing, with a clear "unexpected response" error, instead of producing wrong data.
- Fields in our output model are a public contract: removing or renaming one is a breaking change (see CHANGELOG.md).
