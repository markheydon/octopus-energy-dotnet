# Contributing to OctopusEnergy.Client

Thanks for your interest.

This project aims to provide a modern, strongly typed .NET SDK for the **Octopus Energy customer APIs**.

## Before You Start

- Read [GOALS.md](GOALS.md), [SCOPE.md](SCOPE.md), [CONVENTIONS.md](CONVENTIONS.md), and [VERSIONING.md](VERSIONING.md).
- Read [docs/planning/coding-notes.md](docs/planning/coding-notes.md) before adding endpoints.
- Partner-only APIs are out of scope.

## Ways to Contribute

- Report bugs using the bug report template.
- Propose capabilities using the feature or story templates.
- Improve documentation and tests.
- Submit fixes for confirmed defects.

For setup and usage questions, use [GitHub Discussions](https://github.com/markheydon/octopus-energy-dotnet/discussions) first.

## Development Setup

See **[docs/contributing-setup.md](docs/contributing-setup.md)**.

Optional: open the repository in the [Dev Container](.devcontainer/README.md) and use [Solo Vault](docs/contributing-setup.md#solo-vault-optional) (`sv` plus `az login`) for local live API smoke. Never commit dashboard API keys; forks should point [`solo-vault.json`](solo-vault.json) at their own Key Vault or export variables manually.

Requirements:

- .NET 8.0 SDK and runtime (`net8.0` target).
- .NET 10.0 SDK and runtime (primary focus).

```bash
bash scripts/verify-no-em-dash.sh
dotnet format OctopusEnergy.slnx --verify-no-changes
dotnet build OctopusEnergy.slnx -c Release -warnaserror
dotnet test --solution OctopusEnergy.slnx -c Release --no-build
```

For documentation-only or mixed changes, run `bash scripts/verify-no-em-dash.sh` to guard against em dashes in product-scope markdown.

`TreatWarningsAsErrors` is set in [`Directory.Build.props`](Directory.Build.props).

## Branch and Pull Request Workflow

1. Fork (or use a feature branch) from `main`.
2. Keep changes focused.
3. Add or update tests for behavioural changes.
4. Update docs affected by your change.
5. Open a pull request using the PR template.

## Pull Request Expectations

- Follow `CONVENTIONS.md`.
- Preserve backwards compatibility unless a breaking change is discussed.
- Do not commit API keys, JWTs, or live account numbers in fixtures (redact).
- Ensure CI is green before requesting final review. The default [CI workflow](.github/workflows/ci.yml) runs on all pull requests. The optional [Live API contract](.github/workflows/live-api.yml) workflow runs on `main` pushes, scheduled runs, and same-repo pull requests when repository secrets are set; fork and Dependabot pull requests rely on fixture-based CI (live checks run after merge to `main`).

## Code of Conduct

[CODE_OF_CONDUCT.md](CODE_OF_CONDUCT.md)
