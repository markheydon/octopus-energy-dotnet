# Recorded HTTP fixtures

CI and default `dotnet test` runs replay JSON from this folder through
`QueuedHttpMessageHandler`. No network calls or API keys are required.

## Adding a fixture

1. Capture a representative API response locally (curl, browser, or the
   [products console sample](../../../samples/README.md)).
2. Redact secrets, real account numbers, MPANs, MPRNs, postcodes, and API keys.
   Use obvious placeholders (`A-TEST0001`, `1000000000001`, `W1 1AA`).
3. Save the body as `kebab-case-name.json` in this directory.
4. Load it in tests with `FixtureFile.Read("kebab-case-name.json")`.
5. Queue the handler response: `handler.Enqueue(HttpStatusCode.OK, FixtureFile.Read(...))`.

Pagination fixtures should include realistic `next` URLs. Error fixtures should
match the API error JSON shape (`detail` field).

## BST and Agile fixtures

Clock-change fixtures (`consumption-bst-*.json`, `agile-rates-utc-*.json`) support
tests that join UTC Agile prices to consumption intervals with mixed `Z` and
`+01:00` offsets. See `ConsumptionPricePeriodMatchingTests` for expected
behaviour around the skipped spring-forward half-hour and the duplicated
autumn-back local hour.

`agile-rates-short-day-46-slots.json` models a short Agile day (46 half-hours
before the 16:00 Europe/London day-ahead publish window).

## GraphQL fixtures

`graphql-obtain-token.json`, `graphql-obtain-refresh.json`, `graphql-error-kt-ct-1112.json`,
and `graphql-rate-limit-info.json` support Kraken token obtain, refresh, and `KT-CT-1112`
retry tests. Tokens are obvious placeholders, not real JWTs.

`graphql-allow-list-*.json` are **redacted** envelopes from the customer GraphQL allow-list
spike (issue #21). They document allowed vs denied operations for v1.2 stories; regenerate
via `LiveGraphQlAllowListProbeTests` and update
[graphql-customer-allow-list.md](../../../../docs/planning/graphql-customer-allow-list.md).

## Live checks

Live API smoke tests live under `tests/OctopusEnergy.Client.Tests/Live/` and are
skipped unless `OCTOPUS_ENERGY_ENABLE_LIVE_TESTS=1` is set. The default **CI**
job does not enable them. The separate **Live API contract** workflow runs a
narrow live filter when repository secrets are configured (see
[contributing-setup.md](../../../../docs/contributing-setup.md#live-api-keys)).
