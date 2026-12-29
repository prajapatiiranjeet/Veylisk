# Veylisk

**Inspect what an app leaves on Windows before deciding what to remove.**

Veylisk is a Windows x64 desktop utility built with C# and WPF. Compare reported install sizes, measure related folders, launch supported uninstallers and review leftover files. The app also lists startup entries and scans common caches.

**2.3.1 preview** · [MIT license](LICENSE) · [Contributing](CONTRIBUTING.md) · [Security](SECURITY.md)

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/dashboard-dark.png">
  <img alt="Veylisk dashboard showing disk usage and six example apps ranked by reported size" src="docs/dashboard-light.png">
</picture>

The screenshot uses fictional apps and a sample drive. Veylisk reads your local Windows inventory when you run it.

## Run it

Use a 64-bit Windows 10 or 11 PC with .NET Framework 4.8. The preview builds are unsigned. Windows 10 x64 was tested locally. Windows 11 remains unverified.

If a release is available, choose **Veylisk.exe** for a portable copy or **Veylisk-Setup-x64.exe** for a per-user installation. Setup creates a Start menu shortcut and offers a desktop shortcut. Run normally first. Use the admin window only when needed.

### Build from source

Extract or clone the project into a writable directory. Open 64-bit PowerShell 7 at the project root.

```powershell
.\build.ps1 -Test
.\artifacts\Veylisk.exe
```

The build uses the Framework64 C# compiler, WPF and Windows metadata supplied by Windows. No NuGet restore or network download is needed. The installer and SHA-256 checksums are written to `artifacts/` alongside the app. See the [build guide](docs/build.md).

## Try an inspection first

1. Open **Uninstaller** and search by app name or publisher. Double-click a row to inspect it.
2. Expand a category to see the candidate paths. A matching folder name is a clue to ownership. Shared and uncertain items can appear in the report.
3. To stop after inspecting, select **All apps**. To remove a program, select **Uninstall** and review its command, publisher and account scope before confirming.
4. Finish any vendor prompts. Select **Rescan** while the original app record is still open. Check only the eligible leftovers you want to remove and review the confirmation.

> **Deletion is permanent.** Checked files bypass the Recycle Bin. Checking a category selects all eligible files in it, including later pages. Back up important data and close browsers before cleaning. A vendor uninstaller can remove its own files and settings independently.

## What each screen shows

| Screen | What to expect |
| --- | --- |
| Dashboard | Measured fixed-drive usage and up to six large installations ranked by Windows size estimates. Missing estimates can appear as zero. |
| Uninstaller | Registry and current-user package records, associated folders, and available integration details. Removal uses registered vendor programs, Windows Installer or Windows package APIs. |
| Disk Cleaner | Eligible user temp files older than seven days and selected browser caches. Emptying the Recycle Bin is a separate action. Windows manages thumbnail and update caches. |
| Startup Manager | Run and RunOnce registry entries with a shortcut to Windows startup settings. |

## Limits and privacy

- Windows can block removal. Veylisk respects protected components and reports recognized Edge installer blocks. An absent registration does not prove every file was removed.
- Scans skip linked and offline files and stop at 250,000 distinct file paths. Reported file sizes are logical bytes. Changes in free space can include other disk activity.
- The app reads local paths, registry entries and installer metadata. The theme preference is stored in `HKCU\Software\Veylisk\Appearance`. Uninstalling Veylisk leaves that preference and its uninstall helper.
- Real vendor removal, elevated changes, system restore and live Store removal were not exercised in the automated tests.

## Developer portfolio

**Ranjeet** · Windows desktop development in C# and WPF

I built Veylisk to answer a question I had when uninstalling software on Windows. How much space belongs to an app, and what stays behind after the uninstaller closes?

- **Desktop UI** — [The dashboard](src/Orbit.cs) compares drive usage with publisher estimates. [Theme switching](src/Theme.cs) preserves the current selection.
- **Windows integration** — [The removal workflow](src/Direct.cs) selects a supported installer or package API and checks registration after it exits.
- **File handling** — [The scanner](src/Storage.cs) separates review-only items from cleanup candidates and rechecks files before deletion.

## Development

See the [build and test guide](docs/build.md), [source map](docs/architecture.md), [release notes](CHANGELOG.md) and [contribution guide](CONTRIBUTING.md). Report sensitive issues through the [security process](SECURITY.md).

Made with Love by **Ranjeet** ♥
