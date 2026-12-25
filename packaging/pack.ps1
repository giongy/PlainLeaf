# Puts together the Microsoft Store package (MSIX) of PlainLeaf: builds the program with .NET included, adds the
# images and the manifest.
#
#   powershell -ExecutionPolicy Bypass -File packaging\pack.ps1
#
# Writes packaging\out\layout (the content of the package) and store\upload\PlainLeaf-<version>.msix, ready for
# Partner Center: the Store signs it. makeappx and makepri come from the Windows SDK, or without it from its NuGet
# package (Microsoft.Windows.SDK.BuildTools), fetched once into packaging\out. With Developer Mode on, the layout can
# be tried before sending it:
#   Add-AppxPackage -Register packaging\out\layout\AppxManifest.xml
# The images come from src\app.ico, the version from src\PlainLeaf.csproj: nothing to keep in step.

param(
    [string]$Out = (Join-Path $PSScriptRoot 'out'),
    [string]$Upload = (Join-Path $PSScriptRoot '..\store\upload'),
    [string]$BuildToolsVersion = '10.0.28000.2957',   # used only without the Windows SDK
    [switch]$NoDownload
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$root = Resolve-Path (Join-Path $PSScriptRoot '..')

# The version of the package has four numbers, and the Store wants the last one to be zero.
$project = Join-Path $root 'src\PlainLeaf.csproj'
$found = Select-String -Path $project -Pattern '<Version>(\d+\.\d+\.\d+)</Version>'
if (-not $found) { throw '<Version> with three numbers not found in src\PlainLeaf.csproj' }
$version = $found.Matches[0].Groups[1].Value + '.0'

$layout = Join-Path $Out 'layout'
if (Test-Path $layout) { Remove-Item $layout -Recurse -Force }
New-Item -ItemType Directory -Force $layout, $Upload | Out-Null
# With .NET inside: a program of the Store cannot ask to download it. As plain files, not as the single exe of
# pubblica.ps1, which would unpack itself elsewhere at the first start. Intermediate files of its own: those of
# pubblica.ps1 are for other options.
dotnet publish $project -c Release -r win-x64 --self-contained true -o $layout -v q --artifacts-path (Join-Path $Out 'build') `
    -p:PublishSingleFile=false -p:PublishReadyToRun=true -p:DebugType=none | Out-Host
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed' }
if (-not (Test-Path (Join-Path $layout 'coreclr.dll'))) { throw '.NET is not in the layout' }
Copy-Item (Join-Path $root 'THIRD-PARTY-NOTICES.txt') $layout
New-Item -ItemType Directory -Force (Join-Path $layout 'Assets') | Out-Null

$manifest = Get-Content (Join-Path $PSScriptRoot 'AppxManifest.xml') -Raw -Encoding UTF8
$manifest = $manifest -replace '(<Identity[^>]*\sVersion=")[^"]*', "`${1}$version"
[IO.File]::WriteAllText((Join-Path $layout 'AppxManifest.xml'), $manifest, (New-Object Text.UTF8Encoding $false))
if ($manifest -match 'PLACEHOLDER') {
    Write-Warning 'Identity still has placeholder values: the package installs for testing, but the Store will refuse it (see the comment in AppxManifest.xml).'
}

# --- Images ---------------------------------------------------------------------------------------------------
# The largest frame of the icon, a PNG inside the .ico, and the small ones as they were drawn for their size.
$ico = Join-Path $root 'src\app.ico'
$bytes = [IO.File]::ReadAllBytes($ico)
$largest = $null
$frames = @{}
for ($i = 0; $i -lt [BitConverter]::ToUInt16($bytes, 4); $i++) {
    $entry = 6 + 16 * $i
    $side = if ($bytes[$entry] -eq 0) { 256 } else { $bytes[$entry] }
    $frames[[int]$side] = @{ Side = $side; Length = [BitConverter]::ToInt32($bytes, $entry + 8); Offset = [BitConverter]::ToInt32($bytes, $entry + 12) }
    if (-not $largest -or $side -gt $largest.Side) { $largest = $frames[[int]$side] }
}
function Get-Frame($frame) {
    $stream = New-Object IO.MemoryStream(, $bytes[$frame.Offset..($frame.Offset + $frame.Length - 1)])
    return New-Object Drawing.Bitmap ([Drawing.Image]::FromStream($stream))
}
$big = Get-Frame $largest

# The icon on a transparent image of the given size, 'share' of its shorter side. A size the .ico has
# a frame of is taken as it was drawn: sharper than one shrunk from the largest.
function Save-Image([string]$name, [int]$width, [int]$height, [double]$share) {
    $side = [int][Math]::Round([Math]::Min($width, $height) * $share)
    $source = $big
    if ($frames.ContainsKey($side)) { $source = Get-Frame $frames[$side] }
    $image = New-Object Drawing.Bitmap($width, $height)
    $g = [Drawing.Graphics]::FromImage($image)
    $g.InterpolationMode = [Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.PixelOffsetMode = [Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.DrawImage($source, [int](($width - $side) / 2), [int](($height - $side) / 2), $side, $side)
    $g.Dispose()
    $image.Save((Join-Path $layout "Assets\$name"), [Drawing.Imaging.ImageFormat]::Png)
    $image.Dispose()
}

# Each image at 100% under its plain name, the larger scales qualified: makepri picks the right one. The
# tiles stop at 200%, beyond which the icon would have to be enlarged past its largest frame.
$tile = 0.6   # the icon on a tile of Start leaves it room around
foreach ($scale in 100, 125, 150, 200, 400) {
    $suffix = if ($scale -eq 100) { '' } else { ".scale-$scale" }
    $k = $scale / 100
    Save-Image "Square44x44Logo$suffix.png" (44 * $k) (44 * $k) 1
    Save-Image "StoreLogo$suffix.png" (50 * $k) (50 * $k) 1
    if ($scale -gt 200) { continue }
    Save-Image "Square150x150Logo$suffix.png" (150 * $k) (150 * $k) $tile
    Save-Image "Wide310x150Logo$suffix.png" (310 * $k) (150 * $k) $tile
}
# Taskbar, Start list and file dialogs ask for exact sizes; "unplated" is the same icon without a backplate.
foreach ($size in 16, 20, 24, 32, 40, 48, 64, 256) {
    Save-Image "Square44x44Logo.targetsize-$size.png" $size $size 1
    Save-Image "Square44x44Logo.targetsize-${size}_altform-unplated.png" $size $size 1
}

# --- Package --------------------------------------------------------------------------------------------------
$kits = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\bin'
$tools = Get-ChildItem $kits -Directory -Filter '10.*' -ErrorAction SilentlyContinue | Sort-Object { [Version]$_.Name } -Descending |
    ForEach-Object { Join-Path $_.FullName 'x64' } | Where-Object { Test-Path (Join-Path $_ 'makeappx.exe') } | Select-Object -First 1
# Without the Windows SDK, the same two tools from its NuGet package, fetched once into the output folder (out of git).
if (-not $tools -and -not $NoDownload) {
    $buildTools = Join-Path $Out "buildtools-$BuildToolsVersion"
    $tools = Join-Path $buildTools ('bin\{0}.0\x64' -f ($BuildToolsVersion -replace '\.\d+$'))
    if (-not (Test-Path (Join-Path $tools 'makeappx.exe'))) {
        $zip = "$buildTools.zip"
        Write-Host "Windows SDK not found: fetching makeappx and makepri (Microsoft.Windows.SDK.BuildTools $BuildToolsVersion)..."
        Invoke-WebRequest "https://www.nuget.org/api/v2/package/Microsoft.Windows.SDK.BuildTools/$BuildToolsVersion" -OutFile $zip -UseBasicParsing
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        if (Test-Path $buildTools) { Remove-Item $buildTools -Recurse -Force }
        [IO.Compression.ZipFile]::ExtractToDirectory($zip, $buildTools)
        Remove-Item $zip
    }
    if (-not (Test-Path (Join-Path $tools 'makeappx.exe'))) { $tools = $null }
}
if (-not $tools) {
    Write-Warning 'Windows SDK not found (makeappx, makepri): only the layout was written.'
    Write-Host "Layout: $layout"
    exit 0
}
# Only the images are indexed: the folders of the .NET texts (it, fr, es) would be taken for translations of the package.
$index = Join-Path $Out 'index'
if (Test-Path $index) { Remove-Item $index -Recurse -Force }
New-Item -ItemType Directory -Force $index | Out-Null
Copy-Item (Join-Path $layout 'Assets'), (Join-Path $layout 'AppxManifest.xml') $index -Recurse
$config = Join-Path $Out 'priconfig.xml'
& (Join-Path $tools 'makepri.exe') createconfig /cf $config /dq en-US /pv 10.0.0 /o | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'makepri createconfig failed' }
# The configuration it writes splits the scales into resource packages of their own, which only a bundle has:
# in a single package their indexes would be left unread, and Windows would enlarge the 100% images. One index
# for every scale instead.
$priConfig = New-Object Xml.XmlDocument
$priConfig.Load($config)
$split = $priConfig.SelectSingleNode('//packaging')
if ($split) { [void]$split.ParentNode.RemoveChild($split) }
$priConfig.Save($config)
& (Join-Path $tools 'makepri.exe') new /pr $index /cf $config /mn (Join-Path $layout 'AppxManifest.xml') /of (Join-Path $layout 'resources.pri') /o | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'makepri new failed' }
$msix = Join-Path $Upload "PlainLeaf-$version.msix"
& (Join-Path $tools 'makeappx.exe') pack /d $layout /p $msix /o | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'makeappx pack failed' }
Write-Host "Package: $msix"
# Only now that the new one is there: the packages of the other versions are of no use any more.
Get-ChildItem $Upload -File -Filter 'PlainLeaf-*.msix' | Where-Object { $_.Name -ne "PlainLeaf-$version.msix" } | ForEach-Object {
    Remove-Item $_.FullName
    Write-Host "Removed: $($_.Name)"
}
