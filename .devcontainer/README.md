# Dev Container

.NET 10 on the official `mcr.microsoft.com/devcontainers/dotnet:10.0` image, with the [dotnet devcontainer feature](https://github.com/devcontainers/features/tree/main/src/dotnet) installing **.NET 8.0** side-by-side so `dotnet test` can run both `net8.0` and `net10.0`. Also includes GitHub CLI, **Azure CLI**, [dev-agent-tools](https://github.com/markheydon/devcontainer-features) (`rg`, `fd`, `jq`, and similar), **Solo Dev Vault** (`sv`), and Cursor CLI.

See [docs/contributing-setup.md](../docs/contributing-setup.md) for clone, build, and test commands.

## Live API credentials (Solo Vault)

Optional live smoke uses **Solo Vault** and [`solo-vault.json`](../solo-vault.json) at the repository root. From the repo root:

```bash
az account show   # if this fails, run az login
sv run dotnet run --project samples/ProductsConsole
```

`sv` fetches dashboard API values from Azure Key Vault; you need `az login` and permission to read that vault. Coding agents should ask you to sign in rather than requesting API keys in chat. The checked-in vault name in [`solo-vault.json`](../solo-vault.json) is maintainer-specific; forks should replace it or skip `sv` (see [Solo Vault](../docs/contributing-setup.md#solo-vault-optional)). Contributors without any vault access can set environment variables manually (see [contributing setup](../docs/contributing-setup.md#live-api-keys)).

## Host secrets (optional)

[devcontainer.json](devcontainer.json) passes `CURSOR_API_KEY` and `GH_TOKEN` from your **host** environment into the container when set. Both are optional: omit them on the host if you do not need Cursor Cloud Agents or authenticated `gh` in-container.

- Do not commit tokens or paste them into tracked files.
- Treat the Dev Container as untrusted for secret display (avoid tools that dump the full environment in logs or issues).

## Feature lock file

The first successful Dev Container build may refresh [devcontainer-lock.json](devcontainer-lock.json). Commit updates so Dependabot can propose `devcontainers` dependency PRs.

After edits to [devcontainer.json](devcontainer.json), run **Dev Containers: Rebuild Container** so new features (for example Azure CLI and `sv`) are installed.
