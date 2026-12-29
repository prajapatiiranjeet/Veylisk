# Build, test and release

## Requirements

Use a Windows x64 workstation with .NET Framework 4.8 and 64-bit PowerShell 7. The build expects the compiler under `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319`, WPF assemblies in its WPF directory, and Windows runtime metadata under `%WINDIR%\System32\WinMetadata`. No developer signing key or package manager is required. If your organization blocks local scripts, use the Windows build workflow on GitHub or consult your administrator. Run builds from a local writable directory on a fixed drive.

## Commands

| Command | Result |
| --- | --- |
| `.\build.ps1` | Compiles the desktop app, embeds it in setup and writes checksums. |
| `.\build.ps1 -Test` | Also checks command parsing, app navigation, selection state, synthetic file handling, installer extraction and launch. |
| `.\build.ps1 -Screenshots` | Recreates both dashboard PNGs in docs using example data. This deliberately updates tracked files. |

Tests create disposable directories under `artifacts`. The file test deletes a generated fixture and verifies refusal after another fixture changes. The routing test runs a harmless test executable whose expected exit code is 42. The setup test installs only into a temporary test folder. It does not create real shortcuts or an uninstall registration. On failure inspect the local error files under artifacts. Do not attach them to public reports without redaction.

## Release checklist

1. Run the test command on a clean checkout. Review the CI run for the same revision.
2. In a disposable Windows VM, test normal setup, the installed app, shortcuts and uninstall. Record Windows versions and any limitations.
3. Check that the version in Brand.cs matches Setup.cs, README and the changelog.
4. Create a version tag and a GitHub release only after review. Attach the following files from artifacts and include the root LICENSE with the distribution.

- Veylisk.exe
- Veylisk-Setup-x64.exe
- SHA256SUMS.txt

The workflow only uploads build artifacts. It does not publish releases or sign binaries. Verify downloaded assets against the checksums for that exact build with `Get-FileHash .\Veylisk.exe -Algorithm SHA256`. Separate compiler runs may produce different hashes.
