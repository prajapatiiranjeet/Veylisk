param([switch]$Test, [switch]$Screenshots)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
Push-Location $PSScriptRoot
try {
    $fx = "$env:windir\Microsoft.NET\Framework64\v4.0.30319"
    $csc = Join-Path $fx 'csc.exe'
    if (!(Test-Path $csc)) { throw "Missing x64 .NET Framework compiler: $csc" }
    $out = Join-Path $PSScriptRoot 'artifacts'
    New-Item -ItemType Directory -Path $out -Force | Out-Null
    $runtime = @('System.Runtime', 'System.Runtime.InteropServices.WindowsRuntime',
        'System.Runtime.WindowsRuntime', 'System.Threading.Tasks', 'System.Collections',
        'System.ObjectModel') | ForEach-Object { "/r:$fx\$_.dll" }
    $metadata = @('Management', 'ApplicationModel', 'Foundation', 'Storage', 'System') |
        ForEach-Object { "/r:$env:windir\System32\WinMetadata\Windows.$_.winmd" }
    $common = @('/nologo','/codepage:65001','/platform:x64','/optimize+',
        '/win32icon:icons\Veylisk.ico', '/resource:icons\Veylisk.png,brand.png',
        "/r:$fx\WPF\WindowsBase.dll", "/r:$fx\WPF\PresentationCore.dll",
        "/r:$fx\WPF\PresentationFramework.dll", '/r:System.Xaml.dll')
    $desktop = $common + $runtime + $metadata + @('/r:System.Management.dll',
        '/r:System.ServiceProcess.dll','/resource:src\Main.xaml,Main.xaml',
        'src\Main.cs','src\Brand.cs','src\Theme.cs','src\Orbit.cs','src\Direct.cs',
        'src\Storage.cs','src\Inventory.cs','src\Uninstall.cs')
    function Compile-Veylisk([string[]]$Options) {
        $ordered = @($Options | Where-Object { $_.StartsWith("/") }) + @($Options | Where-Object { !$_.StartsWith("/") })
        & $csc @ordered
        if ($LASTEXITCODE -ne 0) { throw "Compiler failed with exit code $LASTEXITCODE" }
    }
    Compile-Veylisk ($desktop + @('/target:winexe','/out:artifacts\Veylisk.exe'))
    Compile-Veylisk ($common + @('/target:winexe','/out:artifacts\Veylisk-Setup-x64.exe',
        '/resource:artifacts\Veylisk.exe,program.exe','installer\Setup.cs','src\Brand.cs'))
    if ($Test) {
        Compile-Veylisk @('/nologo','/target:winexe','/out:artifacts\UninstallFixture.exe','tests\Fixture.cs')
        Compile-Veylisk ($desktop + @('/target:exe','/main:Checks','/out:artifacts\Checks.exe','tests\Checks.cs'))
        Push-Location $out
        try {
            & .\Checks.exe
            if ($LASTEXITCODE -ne 0) { throw 'Routing checks failed' }
            foreach ($file in 'Veylisk.exe','Veylisk-Setup-x64.exe') {
                $proc = Start-Process -FilePath (Join-Path $out $file) -ArgumentList '--test' -WorkingDirectory $out -PassThru -Wait
                if ($proc.ExitCode -ne 0) { throw "$file failed. Inspect the error file in artifacts." }
            }
            Get-Content test-result.txt
            Write-Host 'Installer extraction, byte comparison and installed application tests passed.'
        } finally { Pop-Location }
    }
    if ($Screenshots) {
        Compile-Veylisk ($desktop + @('/target:exe','/main:Demo','/out:artifacts\Demo.exe','tests\Demo.cs'))
        & .\artifacts\Demo.exe
        if ($LASTEXITCODE -ne 0) { throw 'Demo rendering failed' }
    }
    Get-FileHash .\artifacts\Veylisk.exe, .\artifacts\Veylisk-Setup-x64.exe |
        ForEach-Object { $_.Hash.ToLowerInvariant() + '  ' + (Split-Path $_.Path -Leaf) } |
        Set-Content -Encoding ASCII .\artifacts\SHA256SUMS.txt
} finally { Pop-Location }
