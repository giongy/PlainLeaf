# Crea in dist\ le due versioni dell'app:
#   SimpleNotes.exe            leggera, per PC con .NET 10 Desktop Runtime (se manca, l'exe avvisa e propone il download)
#   SimpleNotes-completo.zip   con .NET incluso, per qualsiasi PC Windows a 64 bit
# Con -Leggera crea solo la prima.
param([switch]$Leggera)
$ErrorActionPreference = 'Stop'
$dist = "$PSScriptRoot\dist"
$work = Join-Path $env:TEMP "SimpleNotes-build-$PID"

function Build-App([string]$name, [string]$selfContained) {
    # Le due versioni non devono condividere i file intermedi: uscirebbe un exe che non parte.
    $obj = "$PSScriptRoot\src\obj\Release\net10.0-windows\win-x64"
    if (Test-Path $obj) { Remove-Item -Recurse -Force $obj }
    dotnet publish "$PSScriptRoot\src\SimpleNotes.csproj" -c Release -r win-x64 --self-contained $selfContained -o "$work\$name" -v q `
        -p:PublishSingleFile=true -p:PublishReadyToRun=true -p:DebugType=none -p:IncludeNativeLibrariesForSelfExtract=true | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "Compilazione $name non riuscita" }

    # Prova di avvio, nascosta e con note finte.
    $exe = "$work\$name\SimpleNotes.exe"
    $dataDir = "$work\prova-$name"
    New-Item -ItemType Directory -Force $dataDir | Out-Null
    '{"File":"","QuickKey":"","OpenKey":""}' | Out-File "$dataDir\settings.json" -Encoding ascii
    $env:SIMPLENOTES_HOME = $dataDir
    try {
        $p = Start-Process $exe '--tray' -PassThru
        if ($p.WaitForExit(6000)) { throw "La versione $name non parte (codice $($p.ExitCode))" }
        Stop-Process -Id $p.Id
        $p.WaitForExit()
        if (-not (Test-Path "$dataDir\SimpleNotes\Note.md")) { throw "La versione $name non crea il file delle note" }
    } finally { $env:SIMPLENOTES_HOME = $null }
    return $exe
}

try {
    New-Item -ItemType Directory -Force $dist | Out-Null
    $light = Build-App 'leggera' 'false'
    Copy-Item $light "$dist\SimpleNotes.exe" -Force
    if (-not $Leggera) {
        $full = Build-App 'completa' 'true'
        Compress-Archive $full "$dist\SimpleNotes-completo.zip" -Force
    }
    Get-ChildItem $dist | ForEach-Object { '{0}  {1:N1} MB' -f $_.Name, ($_.Length / 1MB) }
} finally {
    if (Test-Path $work) { Remove-Item -Recurse -Force $work -ErrorAction SilentlyContinue }
}
