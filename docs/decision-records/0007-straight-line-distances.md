# 0007. Straight-line distances

- Status: Accepted
- Date: 2026-12-05

## Context

Users ask how far apart two addresses are. Language models are unreliable at computing distances from coordinates, so
the server should do it. A route distance (driving, walking) needs a routing service, another API key or
infrastructure, and a choice of travel mode; a straight-line distance needs only the coordinates we already have.

## Decision

`GetDistanceByAddresses` returns the great-circle distance computed with the haversine formula on WGS84 coordinates
(mean Earth radius 6,371,008.8 m), in meters and kilometers. The result states the method, and the tool description
says it is not a route distance.

## Consequences

- No extra dependency, and the result is exact for what it claims to be.
- The result understates travel distance, especially across water (e.g. Zealand to Jutland). The `method` field and
  the description make that explicit so the model does not present it as a driving distance.
- Route distances, if needed later, will be a separate tool rather than a change to this one.
