# Compila l'app e mette l'exe in dist\. Senza parametri chiede quale versione creare.
#   piccola    dist\PlainLeaf.exe            per PC con .NET 10 Desktop Runtime (se manca, l'exe avvisa e propone il download)
#   completa   dist\PlainLeaf-completo.exe   con .NET incluso, per qualsiasi PC Windows a 64 bit
#   entrambe
# Con -Zip crea anche dist\PlainLeaf-completo.zip, piu' comodo da scaricare.
param([ValidateSet('piccola', 'completa', 'entrambe')][string]$Versione, [switch]$Zip)
$ErrorActionPreference = 'Stop'
$dist = "$PSScriptRoot\dist"
if (-not $Versione) {
    Write-Host "Quale versione vuoi creare?`n  1  piccola   (3 MB, richiede .NET 10)`n  2  completa  (172 MB, .NET incluso)`n  3  entrambe"
    $Versione = switch (Read-Host 'Scelta') { '1' { 'piccola' } '2' { 'completa' } '3' { 'entrambe' } default { throw 'Scelta non valida: scrivi 1, 2 o 3' } }
}
$work = Join-Path $env:TEMP "PlainLeaf-build-$PID"

function Build-App([string]$name, [string]$selfContained) {
    # Le due versioni non devono condividere i file intermedi: uscirebbe un exe che non parte.
    $obj = "$PSScriptRoot\src\obj\Release\net10.0-windows\win-x64"
    if (Test-Path $obj) { Remove-Item -Recurse -Force $obj }
    dotnet publish "$PSScriptRoot\src\PlainLeaf.csproj" -c Release -r win-x64 --self-contained $selfContained -o "$work\$name" -v q `
        -p:PublishSingleFile=true -p:PublishReadyToRun=true -p:DebugType=none -p:IncludeNativeLibrariesForSelfExtract=true | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "Compilazione $name non riuscita" }

    # Prova di avvio, nascosta e con note finte.
    $exe = "$work\$name\PlainLeaf.exe"
    $dataDir = "$work\prova-$name"
    New-Item -ItemType Directory -Force $dataDir | Out-Null
    '{"File":"","QuickKey":"","OpenKey":""}' | Out-File "$dataDir\settings.json" -Encoding ascii
    $env:PLAINLEAF_HOME = $dataDir
    try {
        $p = Start-Process $exe '--tray' -PassThru
        if ($p.WaitForExit(6000)) { throw "La versione $name non parte (codice $($p.ExitCode))" }
        Stop-Process -Id $p.Id
        $p.WaitForExit()
        if (-not (Test-Path "$dataDir\PlainLeaf\Note.md")) { throw "La versione $name non crea il file delle note" }
    } finally { $env:PLAINLEAF_HOME = $null }
    return $exe
}

try {
    New-Item -ItemType Directory -Force $dist | Out-Null
    $jobs = @(
        if ($Versione -ne 'completa') { , @('piccola', 'false', "$dist\PlainLeaf.exe") }
        if ($Versione -ne 'piccola') { , @('completa', 'true', "$dist\PlainLeaf-completo.exe") }
    )
    foreach ($job in $jobs) {
        # Meglio saperlo subito che dopo la compilazione.
        if (Test-Path $job[2]) {
            try { [IO.File]::Open($job[2], 'Open', 'ReadWrite', 'None').Dispose() }
            catch { throw "$($job[2]) e' in uso: chiudi PlainLeaf (icona vicino all'orologio, Esci) e riprova" }
        }
    }
    $made = @()
    foreach ($job in $jobs) {
        Write-Host "Creo la versione $($job[0])..."
        $exe = Build-App $job[0] $job[1]
        Copy-Item $exe $job[2] -Force
        $made += $job[2]
        if ($Zip -and $job[0] -eq 'completa') {
            Compress-Archive $exe "$dist\PlainLeaf-completo.zip" -Force
            $made += "$dist\PlainLeaf-completo.zip"
        }
    }
    Write-Host "Fatto, in ${dist}:"
    Get-Item $made | ForEach-Object { '  {0}  {1:N1} MB' -f $_.Name, ($_.Length / 1MB) }
    $old = @(Get-ChildItem $dist -File | Where-Object { $made -notcontains $_.FullName })
    if ($old) {
        Write-Host 'Non rifatti questa volta, sono quelli di prima:'
        $old | ForEach-Object { '  {0}  del {1:dd/MM/yyyy HH:mm}' -f $_.Name, $_.LastWriteTime }
    }
} finally {
    if (Test-Path $work) { Remove-Item -Recurse -Force $work -ErrorAction SilentlyContinue }
}
