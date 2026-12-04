# Samples

Opt-in console apps that call the live Octopus Energy UK API. They are for local smoke checks by humans and agents. CI runs the file-based products smoke only; the Products console sample is not run in CI.

## File-based products (`.NET 10+`)

Smoke-tests the readme-style quick start in a [file-based app](https://learn.microsoft.com/en-us/dotnet/core/sdk/file-based-apps) with reflection-based JSON disabled by default. CI references the client via `#:project`; after installing from NuGet, use `#:package OctopusEnergy.Client@<version>` instead (no `JsonSerializerIsReflectionEnabledByDefault` workaround).

```bash
dotnet run samples/FileBasedProducts/ListProducts.cs
```

The script lists up to five public products and prints the first display name. It calls the live UK API.

## Products console

Smoke-tests every implemented public SDK surface against `https://api.octopus.energy/v1/`:

| Section | SDK surface | Auth | What it does |
|---|---|---|---|
| Authenticated client | `Accounts`, `Consumption`, `Products`, `Viewer`, `RateLimits`, `MeterReadings`, `AccountBilling`, `Devices`, `SmartMeterTelemetry`, `Octoplus`, `ProductSwitch` (summary skip) | API key | Account detail when an account number is set; otherwise lists one product to prove HTTP Basic auth. Electricity and gas consumption fetch the latest interval (or report empty for non-smart meters). Reports linked account count via `Viewer` (no account numbers printed). Fetches hourly GraphQL points allowance via `RateLimits`. Queries reading consent granularity when an import MPAN is known (no MPAN or serial numbers printed). Electricity and gas meter reading **mutations** run only when `OCTOPUS_ENERGY_ENABLE_METER_READING_MUTATIONS=1` (historic probe dates; Kraken may persist if a mutation succeeds). The smoke summary records meter reading **queries** and **mutations** on separate lines. When an account number is set, fetches the first Relay page of bills, transactions, and payments (counts only; no PDF URLs printed); lists SmartFlex devices (and planned dispatches when a device id is returned); discovers Home Mini EUI64 ids and fetches telemetry when discovery returns a device (counts only); probes Octoplus enrolment and points balance (counts only; `KT-CT-1111` when the account is not enrolled is treated as a successful query-path check). `ProductSwitch` appears in the smoke summary as a documented skip (live switch is not invoked). |
| Public catalogue | `Products` | None | Lists five products and fetches detail for the first. |
| Tariff rates | `TariffRates` | None | Reads one standing charge and one standard unit rate for an example tariff from the product detail. |
| Industry lookups | `Industry` | None | Resolves GSP for a postcode. Fetches MPAN metadata using the import electricity MPAN from account detail when authenticated, or `OCTOPUS_ENERGY_MPAN` as an optional override. |

`ProductSwitch.InitiateAsync` is implemented in the SDK but is not called from Products console: a live switch changes tariffs and is not suitable for automated smoke checks. See [product switch](../docs/how-to/product-switch.md).

When `OCTOPUS_ENERGY_API_KEY` is set, authenticated sections run first so an invalid key fails fast. Public sections always run.

At the end, a **smoke summary** lists each check with ✓ (pass), `-` (skip), or ✗ (fail), plus counts. Skips are expected when optional data is missing (no gas meter, no MPAN override, and so on). Exit code `0` when nothing failed.

### Prerequisites

- .NET 10.0 SDK
- Optional: Octopus dashboard API key ([create one](https://octopus.energy/dashboard/new/accounts/personal-details/api-access))
- Optional: account number (`A-XXXXXXXX`) for account detail and consumption meter identifiers

### Environment variables

| Variable | Required | Default | Purpose |
|---|---|---|---|
| `OCTOPUS_ENERGY_API_KEY` | No | - | Enables authenticated sections (account, consumption). |
| `OCTOPUS_ENERGY_ACCOUNT_NUMBER` | No | - | Account detail and meter identifiers for consumption. |
| `OCTOPUS_ENERGY_POSTCODE` | No | `W1 1AA` | Postcode for industry GSP lookup. |
| `OCTOPUS_ENERGY_MPAN` | No | From account | Optional override for industry meter-point lookup; pair with `OCTOPUS_ENERGY_ELECTRICITY_METER_SERIAL` for consumption without an account number. |
| `OCTOPUS_ENERGY_ELECTRICITY_METER_SERIAL` | No | From account | Electricity meter serial for consumption. |
| `OCTOPUS_ENERGY_MPRN` | No | From account | Gas MPRN for consumption without an account number. |
| `OCTOPUS_ENERGY_GAS_METER_SERIAL` | No | From account | Gas meter serial for consumption. |
| `OCTOPUS_ENERGY_ENABLE_METER_READING_MUTATIONS` | No | - | When set to `1`, runs electricity and gas meter reading **mutations** in Products console smoke (not enabled by default; may persist readings on the probe account). |

The sample never logs your key.

### Run

Without a key (public catalogue, tariff rates, and industry only):

```bash
dotnet run --project samples/ProductsConsole
```

With a key and account number (full smoke):

```bash
export OCTOPUS_ENERGY_API_KEY="your-key-here"
export OCTOPUS_ENERGY_ACCOUNT_NUMBER="A-12345678"
dotnet run --project samples/ProductsConsole
```

In the Dev Container with [Solo Dev Vault](../solo-vault.json) (`az login` required):

```bash
az account show || az login
sv run dotnet run --project samples/ProductsConsole
```

The checked-in `vault` in `solo-vault.json` targets the maintainer's Key Vault. Forks should replace `vault` (and secret mappings if needed) or export environment variables manually. See [contributor setup - Solo Vault](../docs/contributing-setup.md#solo-vault-optional).

PowerShell:

```powershell
$env:OCTOPUS_ENERGY_API_KEY = "your-key-here"
$env:OCTOPUS_ENERGY_ACCOUNT_NUMBER = "A-12345678"
dotnet run --project samples/ProductsConsole
```

### More samples

Additional samples may be added later as the SDK surface grows. Each sample should reflect implemented SDK behaviour only.
