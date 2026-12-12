# Contributor setup

This guide is for developers **working on this repository**, not for NuGet consumers.

## Prerequisites

Install **both** .NET SDKs:

| SDK | Why |
|-----|-----|
| **.NET 10.0** | Primary focus; `global.json` orchestrator |
| **.NET 8.0** | SDK package multi-targets `net8.0` |

CI installs `8.0.x` and `10.0.x`.

```bash
dotnet --list-sdks
```

[global.json](../global.json) pins the `10.0.400` feature band with `rollForward: latestPatch` (CI and dev containers install the current `10.0.x` patch).

## Dev Container (optional)

Open the repository in the [Dev Container](../.devcontainer/devcontainer.json) for .NET 10 and 8, GitHub CLI, Azure CLI, Solo Dev Vault (`sv`), and agent tooling. See [.devcontainer/README.md](../.devcontainer/README.md).

`remoteEnv` can forward **`GH_TOKEN`** and **`CURSOR_API_KEY`** from your host for GitHub CLI and Cursor CLI inside the container. Set them only in your local environment; never commit tokens or keys to the repository.

## Clone and build

```bash
git clone https://github.com/markheydon/octopus-energy-dotnet.git
cd octopus-energy-dotnet
bash scripts/verify-no-em-dash.sh
dotnet format OctopusEnergy.slnx --verify-no-changes
dotnet build OctopusEnergy.slnx -c Release -warnaserror
dotnet test --solution OctopusEnergy.slnx -c Release --no-build
```

Microsoft Testing Platform (configured in [global.json](../global.json)) requires `--solution` when testing the `.slnx` file; a positional solution path is rejected on current .NET 10 SDKs.

Warnings fail the build (`TreatWarningsAsErrors` in [`Directory.Build.props`](../Directory.Build.props)).

## Recorded HTTP fixtures

Default `dotnet test` and CI use **recorded JSON fixtures** only. Tests queue
responses with `QueuedHttpMessageHandler` and `FixtureFile.Read(...)`; they never
call `api.octopus.energy` unless you opt in.

To add a fixture:

1. Capture a representative response locally and redact secrets and real account identifiers.
2. Save it under `tests/OctopusEnergy.Client.Tests/TestSupport/Fixtures/`.
3. Load it in tests with `FixtureFile.Read("your-fixture.json")`.

See [Fixtures/README.md](../tests/OctopusEnergy.Client.Tests/TestSupport/Fixtures/README.md) for naming and pagination notes.

## Live API keys

Do not put API keys in the repo. The default [**CI**](../.github/workflows/ci.yml) job uses recorded fixtures only. Optional live checks are opt-in locally; the upstream repository also runs a separate [**Live API contract**](../.github/workflows/live-api.yml) workflow when secrets are configured (see below).

### Solo Vault (optional)

In the Dev Container (or anywhere `sv` and `az` are installed), [`solo-vault.json`](../solo-vault.json) maps `OCTOPUS_ENERGY_API_KEY` and `OCTOPUS_ENERGY_ACCOUNT_NUMBER` to Azure Key Vault secret names. The checked-in `vault` name targets the maintainer's Key Vault; forks and other contributors should replace `vault` (and secret name mappings if needed) or skip `sv` and export variables manually. From the repository root:

```bash
az account show || az login
sv run dotnet run --project samples/ProductsConsole
```

For opt-in live xUnit tests, set the enable flag in the shell (it is not a vault secret):

```bash
OCTOPUS_ENERGY_ENABLE_LIVE_TESTS=1 sv run dotnet test tests/OctopusEnergy.Client.Tests/OctopusEnergy.Client.Tests.csproj \
  -c Release --filter "FullyQualifiedName~LiveGraphQlAllowListProbeTests"
```

Without Solo Vault, export `OCTOPUS_ENERGY_API_KEY` (and optional account number) manually as below.

Set `OCTOPUS_ENERGY_ENABLE_LIVE_TESTS=1` to run live xUnit smoke tests under
`tests/OctopusEnergy.Client.Tests/Live/`. The default **CI** job still uses recorded fixtures only.

**Live API contract CI** ([`live-api.yml`](../.github/workflows/live-api.yml)) runs on pushes to `main`, same-repo pull requests (except Dependabot), a weekly schedule (Mondays 06:00 UTC), and manual dispatch. It needs repository secrets `OCTOPUS_ENERGY_API_KEY` and `OCTOPUS_ENERGY_ACCOUNT_NUMBER` (not committed). Fork and Dependabot pull requests skip that job (forks cannot use repository secrets; Dependabot-triggered runs cannot read Actions secrets). Merges to `main` still run live contract checks. Locally, run the same filter as CI:

```bash
OCTOPUS_ENERGY_ENABLE_LIVE_TESTS=1 sv run dotnet test tests/OctopusEnergy.Client.Tests/OctopusEnergy.Client.Tests.csproj \
  -c Release --filter "FullyQualifiedName~LiveShippedApiContractTests|FullyQualifiedName~LiveProductsApiTests|FullyQualifiedName~LiveGraphQlTokenProbeTests"
```

`LiveShippedApiContractTests` exercises shipped customer **reads** through `OctopusEnergyClient` (viewer, rate limits, account, billing pages, devices, telemetry when present, industry GSP and MPAN lookups, consumption, Octoplus queries, and related paths). It fails on GraphQL document validation and other hard contract breaks (`LiveApiContractExceptionGate`); unentitled `KT-CT-1111` is tolerated where the test opts in (for example Octoplus and optional SmartFlex or Home Mini calls on the probe account). The probe account must expose a property postcode and an import electricity meter. It does **not** replace `LiveGraphQlAllowListProbeTests` for regenerating the allow-list matrix.

To regenerate the v1.2 GraphQL customer allow-list matrix (issue #21), run with Solo Vault:

```bash
OCTOPUS_ENERGY_ENABLE_LIVE_TESTS=1 sv run dotnet test tests/OctopusEnergy.Client.Tests/OctopusEnergy.Client.Tests.csproj \
  -c Release --filter "FullyQualifiedName~LiveGraphQlAllowListProbeTests" \
  --output detailed
```

Without `sv`, export `OCTOPUS_ENERGY_ENABLE_LIVE_TESTS=1` and `OCTOPUS_ENERGY_API_KEY` manually, then use the same `dotnet test` command.

Results belong in [docs/planning/graphql-customer-allow-list.md](planning/graphql-customer-allow-list.md) (redacted). See `AllowListProbeQueries` for probe documents.

To smoke-test the SDK against the live UK API without xUnit, run the [products console sample](../samples/README.md):

```bash
sv run dotnet run --project samples/ProductsConsole
```

Or export `OCTOPUS_ENERGY_API_KEY` (and optional account number) and run `dotnet run --project samples/ProductsConsole`.

Set `OCTOPUS_ENERGY_API_KEY` and `OCTOPUS_ENERGY_ACCOUNT_NUMBER` for authenticated smoke (account, consumption, viewer, rate limits, meter reading queries, account billing, devices, telemetry, and Octoplus when the account has the right data). Set `OCTOPUS_ENERGY_ENABLE_METER_READING_MUTATIONS=1` to opt in to electricity and gas meter reading mutations. Public catalogue, tariff rates, and industry lookups run without a key. See [samples/README.md](../samples/README.md) for the full checklist and environment variables.

Read [CONTRIBUTING.md](../CONTRIBUTING.md), [CONVENTIONS.md](../CONVENTIONS.md), and [AGENTS.md](../AGENTS.md).
