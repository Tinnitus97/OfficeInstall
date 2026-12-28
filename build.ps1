#Requires -Version 5.1
<#
======================================================================
 Build-Skript fuer OfficeInstall (Avalonia / .NET 10)
----------------------------------------------------------------------
 Erzeugt eine native Windows-EXE aus dem C#/Avalonia-Projekt.

 AUFRUF (normale PowerShell, KEINE Admin-Rechte noetig):

   .\build.ps1                          # Standard: Native AOT, sonst Rueckfall
   .\build.ps1 -Mode aot                # Native AOT oder Abbruch, kein Rueckfall
   .\build.ps1 -Mode selfcontained      # ohne C++-Werkzeuge: EXE mit .NET darin
   .\build.ps1 -Mode framework          # kleine EXE, benoetigt .NET 10 Runtime
   .\build.ps1 -Clean                   # vorher bin/ und obj/ loeschen
   .\build.ps1 -Sign -PfxPath cert.pfx  # nach dem Build signieren (PFX)
   .\build.ps1 -Sign                     # signieren mit Zertifikat aus dem Store

 Ergebnis liegt danach unter:  .\publish\OfficeInstall.exe
======================================================================
#>
[CmdletBinding()]
param(
    # Publish-Variante. Was sie im Einzelnen bedeuten, steht in Bauart.targets.
    #   auto          = aot, wenn die C++-Werkzeuge von Visual Studio da sind,
    #                   sonst selfcontained
    #   aot           = Native AOT: am kleinsten, startet am schnellsten.
    #                   Braucht zum Bauen "Desktopentwicklung mit C++".
    #   selfcontained = eigenstaendige EXE mit eingepacktem .NET
    #   framework     = kleine EXE, benoetigt installiertes .NET 10 Desktop Runtime
    # Alle ausser framework laufen auf jedem Zielrechner ohne Installation.
    [ValidateSet('auto', 'aot', 'selfcontained', 'framework')]
    [string]$Mode = 'auto',

    [string]$Runtime = 'win-x64',
    [string]$Configuration = 'Release',
    [string]$OutputDir = (Join-Path $PSScriptRoot 'publish'),

    [switch]$Clean,

    # Signieren (optional)
    [switch]$Sign,
    [string]$PfxPath,
    [string]$PfxPassword,
    [string]$TimestampUrl = 'http://timestamp.digicert.com'
)

$ErrorActionPreference = 'Stop'

$ExeName = 'OfficeInstall.exe'

function Write-Step($msg) { Write-Host "==> $msg" -ForegroundColor Cyan }
function Write-Ok($msg)   { Write-Host "[OK] $msg"  -ForegroundColor Green }
function Write-Warn($msg) { Write-Host "[!] $msg"   -ForegroundColor Yellow }
function Fail($msg)       { Write-Host "[FEHLER] $msg" -ForegroundColor Red; exit 1 }

# ---------------------------------------------------------------------
# 1. Projektdatei finden
# ---------------------------------------------------------------------
$projectFile = Get-ChildItem -Path $PSScriptRoot -Filter '*.csproj' -File | Select-Object -First 1
if (-not $projectFile) {
    Fail "Keine .csproj-Datei neben build.ps1 gefunden. Skript bitte in den Projektordner legen."
}
Write-Step "Projekt: $($projectFile.Name)"

# ---------------------------------------------------------------------
# 2. .NET SDK pruefen (mind. 10.0)
# ---------------------------------------------------------------------
Write-Step "Pruefe .NET SDK..."
$dotnet = Get-Command dotnet -ErrorAction SilentlyContinue
if (-not $dotnet) {
    Fail @"
.NET SDK wurde nicht gefunden.
Bitte das .NET 10 SDK installieren: https://dotnet.microsoft.com/download/dotnet/10.0
(Nach der Installation eine neue PowerShell oeffnen, damit 'dotnet' im PATH ist.)
"@
}

$sdks = (& dotnet --list-sdks) 2>$null
$has10 = $sdks | Where-Object { $_ -match '^\s*10\.' }
if (-not $has10) {
    Write-Warn "Installierte SDKs:"
    $sdks | ForEach-Object { Write-Host "    $_" }
    Fail ".NET 10 SDK nicht gefunden. Bitte .NET 10 SDK installieren: https://dotnet.microsoft.com/download/dotnet/10.0"
}
Write-Ok "SDK vorhanden: $(($has10 | Select-Object -First 1).Trim())"

# ---------------------------------------------------------------------
# 3. Paketquellen pruefen (Ursache von NU1100 = keine nuget.org-Quelle)
# ---------------------------------------------------------------------
Write-Step "Pruefe NuGet-Paketquellen..."
$localConfig = Join-Path $PSScriptRoot 'NuGet.config'
if (Test-Path $localConfig) {
    Write-Ok "Lokale NuGet.config gefunden - nuget.org wird erzwungen."
} else {
    $sources = (& dotnet nuget list source) 2>$null
    $hasNuget = $sources | Where-Object { $_ -match 'nuget\.org' -and $_ -notmatch '\[Disabled\]|\[Deaktiviert\]' }
    if (-not $hasNuget) {
        Write-Warn "Es ist keine aktive nuget.org-Quelle konfiguriert."
        Write-Warn "Fuege sie einmalig hinzu mit:"
        Write-Host  "    dotnet nuget add source https://api.nuget.org/v3/index.json -n nuget.org" -ForegroundColor Yellow
        Write-Warn "Oder lege die mitgelieferte NuGet.config neben die .csproj (empfohlen)."
    } else {
        Write-Ok "nuget.org ist als Quelle vorhanden."
    }
}

# ---------------------------------------------------------------------
# 4. Optional aufraeumen
# ---------------------------------------------------------------------
if ($Clean) {
    Write-Step "Raeume bin/ und obj/ auf..."
    Get-ChildItem -Path $PSScriptRoot -Include 'bin', 'obj' -Directory -Recurse -ErrorAction SilentlyContinue |
        ForEach-Object { Remove-Item $_.FullName -Recurse -Force -ErrorAction SilentlyContinue }
    if (Test-Path $OutputDir) { Remove-Item $OutputDir -Recurse -Force -ErrorAction SilentlyContinue }
    Write-Ok "Aufgeraeumt."
}

# ---------------------------------------------------------------------
# 5. Restore
# ---------------------------------------------------------------------
Write-Step "Stelle NuGet-Pakete wieder her (restore)..."
& dotnet restore $projectFile.FullName
if ($LASTEXITCODE -ne 0) { Fail "dotnet restore fehlgeschlagen." }
Write-Ok "Restore abgeschlossen."

# ---------------------------------------------------------------------
# 6. Publish
# ---------------------------------------------------------------------
# Native AOT linkt mit dem Linker von Visual Studio. Gesucht wird er genauso,
# wie es der AOT-Compiler selbst tut (findvcvarsall.bat): ueber vswhere.
function Find-CppTools {
    $vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
    if (-not (Test-Path $vswhere)) { return $null }
    & $vswhere -latest -prerelease -products * `
        -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 `
        -property installationPath | Select-Object -First 1
}

function Show-CppHint {
    Write-Host '    So kommen sie dazu (einmalig, mehrere GB):' -ForegroundColor Yellow
    Write-Host '      Visual Studio Installer -> Aendern -> "Desktopentwicklung mit C++"' -ForegroundColor Yellow
    Write-Host '    oder ohne Visual Studio:' -ForegroundColor Yellow
    Write-Host '      winget install Microsoft.VisualStudio.2022.BuildTools --override "--wait --passive --add Microsoft.VisualStudio.Workload.VCTools --includeRecommended"' -ForegroundColor Yellow
}

# $bauart steht ab hier fest: aot, selfcontained oder framework.
$bauart = $Mode
$darfZurueckfallen = $false
if ($Mode -eq 'auto' -or $Mode -eq 'aot') {
    $cpp = Find-CppTools
    if ($cpp) {
        Write-Ok "C++-Werkzeuge gefunden: $cpp"
        $bauart = 'aot'
        $darfZurueckfallen = ($Mode -eq 'auto')
    } elseif ($Mode -eq 'aot') {
        Write-Warn 'Native AOT braucht die C++-Werkzeuge von Visual Studio - sie wurden nicht gefunden.'
        Show-CppHint
        Fail 'Ohne C++-Werkzeuge kein Native AOT. Ohne Installation baut: .\build.ps1 -Mode selfcontained'
    } else {
        Write-Warn 'C++-Werkzeuge von Visual Studio nicht gefunden - gebaut wird ohne Native AOT.'
        Write-Warn 'Die EXE funktioniert genauso, ist aber groesser und startet langsamer.'
        Show-CppHint
        $bauart = 'selfcontained'
    }
}

function Invoke-Publish($art) {
    $publishArgs = @(
        'publish', $projectFile.FullName,
        '-c', $Configuration,
        '-r', $Runtime,
        '-o', $OutputDir,
        "-p:DebugType=none",
        "-p:DebugSymbols=false"
    )
    if ($art -eq 'framework') {
        $publishArgs += @(
            "--self-contained", "false",
            "-p:PublishSingleFile=true",
            "-p:IncludeNativeLibrariesForSelfExtract=true"
        )
    } else {
        # Alles Weitere steht in Bauart.targets - an EINER Stelle fuer dieses
        # Skript und die Workflows.
        $publishArgs += "-p:Bauart=$art"
    }

    Write-Step "Kompiliere ($art, $Runtime, $Configuration)..."
    Write-Host "    dotnet $($publishArgs -join ' ')" -ForegroundColor DarkGray
    & dotnet @publishArgs | Out-Host
    return ($LASTEXITCODE -eq 0)
}

$dllsVorher = @(Get-ChildItem -Path $OutputDir -Filter '*.dll' -File -ErrorAction SilentlyContinue | ForEach-Object Name)
if (-not (Invoke-Publish $bauart)) {
    if (-not $darfZurueckfallen) { Fail "dotnet publish fehlgeschlagen." }
    # Etwa: Compiler da, aber das Windows SDK fehlt. Lieber eine EXE, die
    # laeuft, als keine.
    Write-Warn 'Native AOT ist gescheitert (Meldungen oben) - es wird ohne gebaut.'
    Show-CppHint
    $bauart = 'selfcontained'
    if (-not (Invoke-Publish $bauart)) { Fail "dotnet publish fehlgeschlagen." }
}

# ---------------------------------------------------------------------
# 6b. Aufraeumen: native Debug-Symbole (.pdb) entfernen
# ---------------------------------------------------------------------
$pdbFiles = Get-ChildItem -Path $OutputDir -Filter '*.pdb' -File -ErrorAction SilentlyContinue
if ($pdbFiles) {
    foreach ($pdb in $pdbFiles) {
        try { Remove-Item $pdb.FullName -Force -ErrorAction Stop }
        catch { Write-Warn "Konnte $($pdb.Name) nicht loeschen: $($_.Exception.Message)" }
    }
    Write-Ok "Debug-Symbole entfernt: $($pdbFiles.Count) .pdb-Datei(en)."
}

# ---------------------------------------------------------------------
# 7. Ergebnis pruefen
# ---------------------------------------------------------------------
$exePath = Join-Path $OutputDir $ExeName
if (-not (Test-Path $exePath)) {
    Fail "Kompilierung meldete Erfolg, aber $exePath wurde nicht gefunden."
}
$daneben = @(Get-ChildItem -Path $OutputDir -Filter '*.dll' -File | Where-Object { $_.Name -notin $dllsVorher })
if ($daneben.Count -gt 0) {
    Fail "Neben $ExeName liegen DLLs ($($daneben.Name -join ', ')) - ausgeliefert wird aber nur die EXE."
}
$sizeMb = [math]::Round((Get-Item $exePath).Length / 1MB, 1)
Write-Ok "EXE erstellt: $exePath ($sizeMb MB)"

# ---------------------------------------------------------------------
# 8. Optional signieren
# ---------------------------------------------------------------------
if ($Sign) {
    Write-Step "Signiere die EXE..."

    # signtool suchen (Windows SDK)
    $signtool = Get-Command signtool.exe -ErrorAction SilentlyContinue
    if (-not $signtool) {
        $candidates = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin" -Recurse -Filter 'signtool.exe' -ErrorAction SilentlyContinue |
            Where-Object { $_.FullName -match 'x64' } | Sort-Object FullName -Descending
        if ($candidates) { $signtool = $candidates[0] }
    }
    if (-not $signtool) {
        Write-Warn "signtool.exe nicht gefunden (Teil des Windows 10/11 SDK). Signierung uebersprungen."
    } else {
        $stArgs = @('sign', '/fd', 'SHA256', '/tr', $TimestampUrl, '/td', 'SHA256')
        if ($PfxPath) {
            if (-not (Test-Path $PfxPath)) { Fail "PFX-Datei nicht gefunden: $PfxPath" }
            $stArgs += @('/f', $PfxPath)
            if ($PfxPassword) { $stArgs += @('/p', $PfxPassword) }
        } else {
            # Zertifikat automatisch aus dem persoenlichen Zertifikatspeicher waehlen
            $stArgs += '/a'
        }
        $stArgs += $exePath

        & $signtool.Source @stArgs
        if ($LASTEXITCODE -ne 0) { Fail "Signierung fehlgeschlagen." }
        Write-Ok "EXE signiert und zeitgestempelt."
    }
}

# ---------------------------------------------------------------------
# 9. Abschluss
# ---------------------------------------------------------------------
Write-Host ""
Write-Ok "Fertig."
Write-Host "Ausgabe: $exePath" -ForegroundColor Green
Write-Host "Die EXE gehoert in denselben Ordner, in dem frueher die start.bat lag (neben x32 und x64)." -ForegroundColor DarkGray
switch ($bauart) {
    'framework'     { Write-Warn "Framework-abhaengig: Zielrechner benoetigt das .NET 10 Desktop Runtime." }
    'aot'           { Write-Host "Native AOT: laeuft ohne installiertes .NET und startet am schnellsten." -ForegroundColor DarkGray }
    'selfcontained' { Write-Host "Self-contained: laeuft auch ohne installiertes .NET." -ForegroundColor DarkGray }
}
if (-not $Sign) {
    Write-Host "Tipp: Mit -Sign (und ggf. -PfxPath) signieren, um SmartScreen-/Scanner-Warnungen zu reduzieren." -ForegroundColor DarkGray
}
