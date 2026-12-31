# Crea TrasferisciOvunque.exe con il compilatore gia' presente in Windows (.NET Framework 4.8): zero installazioni.
#   powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\compila.ps1
param(
    [string]$Uscita = "$PSScriptRoot\TrasferisciOvunque.exe"
)
$ErrorActionPreference = 'Stop'

$net = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$csc = Join-Path $net 'csc.exe'
if (-not (Test-Path -LiteralPath $csc -PathType Leaf)) {
    throw "Compilatore C# non trovato: $csc"
}

$src = Join-Path $PSScriptRoot 'src'
$tmp = Join-Path ([IO.Path]::GetTempPath()) "trasf-compila-$PID"
[void](New-Item -ItemType Directory -Force $tmp)

try {
    $verMatch = [regex]::Match([IO.File]::ReadAllText((Join-Path $src 'NativeStorage.cs'), [Text.Encoding]::UTF8), 'Versione\s*=\s*"([\d.]+)"')
    $versione = if ($verMatch.Success) { $verMatch.Groups[1].Value } else { '2.0.1' }

    $asmInfo = @"
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]
[assembly: System.Reflection.AssemblyTitle("Trasferisci Ovunque")]
[assembly: System.Reflection.AssemblyDescription("Copia, sposta e verifica file su Windows con hash al volo e recupero dischi danneggiati")]
[assembly: System.Reflection.AssemblyVersion("$versione.0")]
[assembly: System.Reflection.AssemblyFileVersion("$versione.0")]
"@
    [IO.File]::WriteAllText((Join-Path $tmp 'Versione.cs'), $asmInfo, (New-Object Text.UTF8Encoding $true))

    # Genera l'icona multi-risoluzione direttamente dal generatore in src\IconGenerator.cs
    Add-Type -Path (Join-Path $src 'IconGenerator.cs') -ReferencedAssemblies System.Drawing
    $icoBytes = [TrasferisciOvunque.IconGenerator]::BuildIco([int[]]@(16, 20, 24, 32, 48, 64, 128, 256))
    $icoPath = Join-Path $tmp 'icona.ico'
    [IO.File]::WriteAllBytes($icoPath, $icoBytes)

    $csFiles = @(Get-ChildItem -LiteralPath $src -Filter '*.cs' | Sort-Object Name | ForEach-Object { $_.FullName })
    $argomenti = @(
        '/nologo',
        '/target:winexe',
        '/platform:x64',
        '/optimize+',
        '/codepage:65001',
        '/warn:4',
        "/out:$Uscita",
        "/win32icon:$icoPath",
        "/win32manifest:$(Join-Path $src 'app.manifest')",
        "/lib:$net\WPF",
        '/r:PresentationFramework.dll,PresentationCore.dll,WindowsBase.dll',
        "/r:$net\System.Xaml.dll",
        '/r:System.dll,System.Core.dll,System.Drawing.dll,System.Windows.Forms.dll,System.Web.Extensions.dll,Microsoft.CSharp.dll',
        "/resource:$(Join-Path $src 'MainWindow.xaml'),MainWindow.xaml",
        (Join-Path $tmp 'Versione.cs')
    ) + $csFiles

    & $csc @argomenti
    if ($LASTEXITCODE -ne 0) {
        throw "Compilazione fallita (codice $LASTEXITCODE)"
    }

    $kb = [math]::Round((Get-Item -LiteralPath $Uscita).Length / 1KB)
    Write-Host "Creato $Uscita (versione $versione, $kb KB)" -ForegroundColor Green
}
finally {
    Remove-Item -LiteralPath $tmp -Recurse -Force -ErrorAction SilentlyContinue
}
