# Source map

Veylisk uses a WPF window loaded from embedded XAML. The desktop app and the installer are separate entry points. Build order is defined in the root PowerShell script.

| File | Responsibility |
| --- | --- |
| [Main.cs](../src/Main.cs) | Application startup, navigation, background work, review and report screens, built-in smoke tests |
| [Main.xaml](../src/Main.xaml) | Window layout and WPF templates |
| [Brand.cs](../src/Brand.cs) | Shared dialogs, application metadata and icon |
| [Theme.cs](../src/Theme.cs) | Runtime palette and account preference |
| [Orbit.cs](../src/Orbit.cs) | Storage gauge, ranking, category breakdown and table sizing |
| [Inventory.cs](../src/Inventory.cs) | Installed programs and integration discovery |
| [Direct.cs](../src/Direct.cs) | Package inventory, removal routing, confirmation and outcome checks |
| [Uninstall.cs](../src/Uninstall.cs) | Process, service and orphan review |
| [Storage.cs](../src/Storage.cs) | Folder scans, eligibility rules and file-handle validation |
| [Setup.cs](../installer/Setup.cs) | Per-user setup, shortcuts, registration and uninstall helper |
| [Checks.cs](../tests/Checks.cs) and [Fixture.cs](../tests/Fixture.cs) | Local routing checks and a harmless stand-in process |
| [Demo.cs](../tests/Demo.cs) | Sample dashboard generator excluded from the shipping application |

## Assets

The [SVG mark](../icons/veylisk.svg), PNG and multi-size Windows ICO are checked in. The build embeds the PNG and ICO. To regenerate them after editing the mark, start in the repository root on Windows.

```powershell
$fx = "$env:windir\Microsoft.NET\Framework64\v4.0.30319"
& "$fx\csc.exe" /nologo /out:MakeIcon.exe /r:"$fx\WPF\WindowsBase.dll" /r:"$fx\WPF\PresentationCore.dll" /r:System.Xaml.dll icons\MakeIcon.cs
.\MakeIcon.exe
```

The generator reads the first path from the SVG. Keep the inline mark in Main.xaml and the [preview](../icons/preview.html) in sync. No font binaries are bundled.
