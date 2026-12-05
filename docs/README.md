# OctopusEnergy.Client documentation

Unofficial .NET SDK for the Octopus Energy **customer** APIs. These pages help you install the package, authenticate with a dashboard API key, and call REST catalogue, account, and consumption endpoints, plus curated GraphQL-backed features in NuGet **1.2.0** and later (viewer, billing, devices, and so on).

**Package version:** The latest package on [nuget.org](https://www.nuget.org/packages/OctopusEnergy.Client/) is **1.2.1** (REST through milestone **v1.1** plus GraphQL extras in **v1.2**). Pin `OctopusEnergy.Client@1.1.0` when you only need REST; see [API coverage](reference/api-coverage.md).

**New here?** Start with [Getting started](tutorial/getting-started.md).

## Contributors

These pages are for people **building and changing** the SDK, not for NuGet consumers only.

| Topic | What it covers |
|---|---|
| [Contributor setup](contributing-setup.md) | SDKs, build, test, HTTP fixtures, optional live API and contract CI |
| [Dev Container](../.devcontainer/README.md) | Optional in-container toolchain (Azure CLI, Solo Dev Vault, Cursor CLI) |
| [CONTRIBUTING.md](../CONTRIBUTING.md) | Issues, branches, and pull request expectations |

## Guides

| Topic | What it covers |
|---|---|
| [Getting started](tutorial/getting-started.md) | Install the package, construct the client, first API calls |
| [Authentication](how-to/authentication.md) | API keys and HTTP Basic |
| [Pagination](how-to/pagination.md) | Listing resources without managing `next` links |
| [Products catalogue](how-to/products.md) | List products and load product detail |
| [Account detail](how-to/accounts.md) | Fetch properties, meters, and agreements |
| [Consumption](how-to/consumption.md) | Electricity and gas smart-meter intervals |
| [Meter readings](how-to/meter-readings.md) | Submit electricity and gas readings; query consent granularity (GraphQL) |
| [Account billing](how-to/account-billing.md) | Bills, transactions, and payments (GraphQL) |
| [SmartFlex devices](how-to/devices.md) | Device discovery and planned dispatches (GraphQL) |
| [Smart-meter telemetry](how-to/smart-meter-telemetry.md) | Home Mini EUI64 discovery and telemetry (GraphQL) |
| [Octoplus](how-to/octoplus.md) | Enrolment, loyalty points, and wheel of fortune (GraphQL) |
| [Product switch](how-to/product-switch.md) | Initiate a tariff product switch (GraphQL) |
| [Tariff rates](how-to/tariff-rates.md) | Standing charges and unit-rate history |
| [Industry lookups](how-to/industry.md) | GSP by postcode and MPAN lookup |
| [Tariff codes and GSP](how-to/tariff-codes.md) | Parse tariff codes and build charge paths |
| [Error handling](how-to/error-handling.md) | API failures and exception types |

## Reference and concepts

| Topic | What it covers |
|---|---|
| [API coverage](reference/api-coverage.md) | What the SDK implements today |
| [Units, VAT, and time](explanation/units-vat-and-time.md) | kWh, pence, VAT fields, BST, Agile 16:00 |
| [Customer vs partner](explanation/customer-vs-partner.md) | Why the public surface is small |
| [REST and GraphQL](explanation/rest-and-graphql.md) | One client; **1.2.0** adds GraphQL-backed resources; **1.1.0** is REST-only |

## Related links

- [Repository README](https://github.com/markheydon/octopus-energy-dotnet/blob/main/README.md)
- [VERSIONING.md](https://github.com/markheydon/octopus-energy-dotnet/blob/main/VERSIONING.md)
- [SUPPORT.md](https://github.com/markheydon/octopus-energy-dotnet/blob/main/SUPPORT.md)
- [Octopus API documentation](https://docs.octopus.energy/)
