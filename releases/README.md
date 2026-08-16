# Prebuilt Releases

Prebuilt OKF MCP downloads are hosted as [GitHub Release assets](https://github.com/travis-pettry/OKF_MCP/releases). This directory is the local staging location used by the release tooling; generated archives under `releases/v*/` are intentionally excluded from Git history.

## Supported downloads

| Platform | Runtime identifier | Release asset |
| --- | --- | --- |
| Windows x64 | `win-x64` | `okf-mcp-VERSION-win-x64.zip` |
| Linux x64 | `linux-x64` | `okf-mcp-VERSION-linux-x64.tar.gz` |
| macOS Intel | `osx-x64` | `okf-mcp-VERSION-osx-x64.tar.gz` |
| macOS Apple Silicon | `osx-arm64` | `okf-mcp-VERSION-osx-arm64.tar.gz` |

Each archive is self-contained and does not require a separate .NET installation. It contains:

- `OkfMcp.exe` on Windows or `OkfMcp` on Linux and macOS
- `appsettings.json`
- `LICENSE`

## Install and configure

Download the archive for your platform from the [latest release](https://github.com/travis-pettry/OKF_MCP/releases/latest), extract it, and change into the extracted directory.

Windows PowerShell:

```powershell
Expand-Archive .\okf-mcp-1.2.3-win-x64.zip
Set-Location .\okf-mcp-1.2.3-win-x64
notepad .\appsettings.json
.\OkfMcp.exe
```

Linux or macOS:

```bash
tar -xzf okf-mcp-1.2.3-linux-x64.tar.gz
cd okf-mcp-1.2.3-linux-x64
${EDITOR:-vi} appsettings.json
./OkfMcp
```

Configure at least `Okf.Root`, `Okf.Name`, and `Okf.Description` in `appsettings.json`. An absolute `Root` path is recommended. Relative paths are resolved from the directory in which the server is started, which is why the examples change into the extracted directory first.

The packaged configuration listens on `http://localhost:2526` by default. Change the top-level `Port` value in `appsettings.json`, set the `PORT` environment variable, or start the executable with `--Port=8080` to select another port. After startup, verify the server at `http://localhost:<port>/healthz` and connect an MCP client to `http://localhost:<port>/mcp`.

## Verify a download

Every GitHub Release includes `SHA256SUMS.txt`. Run the appropriate command from the directory containing both the archive and checksum file.

Windows PowerShell:

```powershell
Get-FileHash .\okf-mcp-1.2.3-win-x64.zip -Algorithm SHA256
Get-Content .\SHA256SUMS.txt
```

Linux:

```bash
sha256sum --check SHA256SUMS.txt
```

macOS:

```bash
shasum -a 256 okf-mcp-1.2.3-osx-arm64.tar.gz
grep okf-mcp-1.2.3-osx-arm64.tar.gz SHA256SUMS.txt
```

Checksums detect corrupted or modified downloads, but they do not replace code signing. Initial OKF MCP releases are unsigned, so Windows SmartScreen or macOS Gatekeeper may require explicit approval before the executable can run.

## Build an archive locally

PowerShell 7 and the .NET 10 SDK are required:

```powershell
pwsh ./scripts/Publish-Release.ps1 -Version 1.2.3 -RuntimeIdentifier win-x64
```

The archive is written to `releases/v1.2.3/`. Use a machine matching the target platform when validating a release so the packaged executable can be smoke-tested natively.

## Publish a release

Release tags must use stable `vMAJOR.MINOR.PATCH` form and point to a commit contained in `main`:

```bash
git switch main
git pull --ff-only
git tag -a v1.2.3 -m "OKF MCP v1.2.3"
git push origin v1.2.3
```

The release workflow runs the test suite, builds and smoke-tests all four packages, creates `SHA256SUMS.txt`, and publishes a GitHub Release with generated notes. Its manual dispatch mode performs the same validation and uploads temporary Actions artifacts without publishing a public release.
