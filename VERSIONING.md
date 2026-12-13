# Versioning Policy

**Project:** OctopusEnergy.Client
**Last updated:** 13 December 2026

---

## Overview

This project uses [Semantic Versioning 2.0.0](https://semver.org/). The REST customer core shipped as **1.0.0** on 18 September 2026. Later releases follow SemVer; breaking changes appear only in major versions.

---

## Release labels (quick reference)

Docs use three names for the same roadmap. **They are not NuGet major versions.**

| What you see | What it means | Example (GraphQL extras) |
|---|---|---|
| **GitHub milestone** | Release timebox for issues and pull requests | **v1.2** |
| **NuGet version** | Package version on nuget.org (SemVer) | **1.2.x** when shipped - **not** `2.0.0` |
| **SCOPE phase** | Feature-generation label in [SCOPE.md](SCOPE.md) and ADRs only | **v2** (after REST core) |

**Roadmap in one line:** milestone **v1.0** REST core → **v1.1** REST developer experience → **v1.2** GraphQL extras - all ship on NuGet **1.x**.

Prefer **v1.2** in README and consumer docs. Use **SCOPE v2** only when pointing at the scope document or historical ADR text.

---

## Current Stage: Stable

Tag format: `1.x.y` (for example `1.0.0`).

- v1.0 REST customer core is complete (see [SCOPE.md](SCOPE.md)).
- Public API changes follow SemVer.
- Suitable for production use; pin to an exact version if you need reproducible builds.

### Latest on NuGet

| Package version | Git tag | Milestone | What you get |
|---|---|---|---|
| **1.2.2** (published) | `v1.2.2` | v1.2 | Same as **1.2.1**, plus `AddOctopusEnergyClient` GraphQL auth fix (`KT-CT-1143`; [plan/RELEASE.md](plan/RELEASE.md#122---addoctopusenergyclient-graphql-auth-13-december-2026)) |
| **1.2.1** (published) | `v1.2.1` | v1.2 | Same as **1.2.0**, plus GraphQL bug fixes for viewer Relay paging, rate limit wire field, and Home Mini telemetry defaults ([plan/RELEASE.md](plan/RELEASE.md#121---viewer-portfolio-relay-fix-5-december-2026)) |
| **1.2.0** (published) | `v1.2.0` | v1.2 | REST customer core plus developer experience and curated GraphQL-backed services, typed wire enums (`WireField<T>` on selected REST models), `AddOctopusEnergyClient`, and trim-safe GraphQL JSON (`OctopusEnergyJsonContext`) |
| **1.1.0** (published) | `v1.1.0` | v1.1 | REST customer core plus developer experience (hosting, interfaces, retries, trim-safe REST JSON) - no GraphQL accessors |

The newest stable package on [nuget.org](https://www.nuget.org/packages/OctopusEnergy.Client/) is **1.2.2**. Pin `1.1.0` when you only need REST.

**Upgrading 1.2.1 → 1.2.2:** bug fixes only; no intentional public API or source-breaking changes. Prefer **1.2.2** when using `AddOctopusEnergyClient` with GraphQL-backed services (`client.Viewer`, `client.RateLimits`, and so on).

**Upgrading 1.2.0 → 1.2.1:** bug fixes only; no intentional public API or source-breaking changes. Prefer **1.2.1** when using `client.Viewer`, `client.RateLimits`, or parameterless `SmartMeterTelemetry.GetTelemetryAsync`.

**Upgrading 1.1.0 → 1.2.0:** expect source-breaking changes on a few REST model properties (`Product.Direction`, `MeterRegister.Rate`, `TariffCharge.PaymentMethod` become `WireField<T>`). See [plan/RELEASE.md](plan/RELEASE.md#120--graphql-customer-extras-9-november-2026) (*Source-breaking changes*) and [products](docs/how-to/products.md), [accounts](docs/how-to/accounts.md), and [tariff rates](docs/how-to/tariff-rates.md).

---

## Stage Progression

| Stage | Tag format | Entry criteria | Exit criteria |
|---|---|---|---|
| **Alpha** | `0.x.y-alpha.n` | Project inception | All v1.0 items in SCOPE.md implemented and tested |
| **Beta** | `0.x.y-beta.n` | v1 feature-complete | No known blocking issues; API surface ready for feedback |
| **Stable** | `1.0.0` and above | Beta sign-off | Goals in GOALS.md met |

**Shipped:** `1.0.0` (18 September 2026) - first stable release of the REST customer core.

GraphQL work (milestone **v1.2**, SCOPE phase **v2**) ships as NuGet `1.x` minors. It must not block **1.0.0** REST MVP. See [release labels](#release-labels-quick-reference) above.

---

## Criteria for First Stable 1.0.0

1. [In Scope - v1.0](SCOPE.md) implemented and covered by tests (default CI uses recorded fixtures; optional live contract checks run in a separate maintainer workflow when secrets are set - see [contributing setup](docs/contributing-setup.md#live-api-keys)).
2. Goals `G1`–`G6` in [GOALS.md](GOALS.md) met for the REST customer core.
3. SDK used in at least one application owned by the author.
4. No known breaking changes planned immediately.
5. Public API reviewed.

All criteria were met for the `1.0.0` release.

---

## Release Workflow

Releases are triggered by pushing a Git tag matching `v*.*.*` (for example `v1.0.0`).

See [plan/RELEASE.md](plan/RELEASE.md).

The workflow builds, tests, packs `OctopusEnergy.Client`, publishes to NuGet.org, and creates a GitHub Release.

---

## Compatibility Expectations

- **Alpha:** expect breaking changes.
- **Beta:** breaking changes avoided where possible and called out.
- **Stable:** SemVer; breaking changes only in major versions.

```xml
<PackageReference Include="OctopusEnergy.Client" Version="1.0.2" />
```

---

## Revision History

| Date | Change | Reason |
|---|---|---|
| 13 December 2026 | Publish `1.2.2` (`AddOctopusEnergyClient` GraphQL auth) | Patch release for DI handler `KT-CT-1143` (#122) |
| 5 December 2026 | Publish `1.2.1` (GraphQL bug fixes) | Patch release for viewer, rate limits, and telemetry |
| 30 November 2026 | Confirm `1.2.0` as current stable on NuGet | Documentation sweep after v1.2 tag |
| 9 November 2026 | Publish `1.2.0` (milestone v1.2) | GraphQL customer extras on NuGet |
| 8 November 2026 | Add *Latest on NuGet* and 1.1.0 → 1.2.0 upgrade pointer | Pre–1.2.0 consumer clarity |
| 7 November 2026 | Add release labels quick reference; clarify v1.2 vs SCOPE v2 | Reduce doc scanning confusion |
| 21 October 2026 | Release `1.1.0` | REST developer-experience milestone v1.1 (NuGet publish) |
| 19 September 2026 | Retarget GraphQL extras milestone v1.1 → v1.2; v1.1 is REST DX | Align VERSIONING.md with GitHub milestone reorganisation (#61) |
| 18 September 2026 | Clarify SCOPE.md v2 vs NuGet `1.x` | Milestone renamed v2.0 → v1.1 |
| 18 September 2026 | Release `1.0.2` | Point NuGet PackageProjectUrl at consumer docs site |
| 18 September 2026 | Release `1.0.1` | Add NuGet package README for nuget.org |
| 18 September 2026 | Promote to Stable `1.0.0` | REST customer core shipped |
| 13 September 2026 | Initial draft | Project kickoff |
