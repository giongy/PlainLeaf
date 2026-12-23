# Crea dist\SimpleNotes.exe (richiede .NET 10 Desktop Runtime sul PC che lo esegue).
# Con -Autonomo l'exe include .NET: molto più grande, ma funziona su qualsiasi PC Windows.
param([switch]$Autonomo)
$self = if ($Autonomo) { 'true' } else { 'false' }
dotnet publish "$PSScriptRoot\src\SimpleNotes.csproj" -c Release -r win-x64 --self-contained $self -o "$PSScriptRoot\dist" `
  -p:PublishSingleFile=true -p:PublishReadyToRun=true -p:DebugType=none -p:IncludeNativeLibrariesForSelfExtract=true
exit $LASTEXITCODE
