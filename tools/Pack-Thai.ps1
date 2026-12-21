[CmdletBinding()]
param(
    [string]$Vpk = 'vpk',
    [string]$OutputRoot = (Join-Path $PSScriptRoot '../release')
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$app = Join-Path $root 'src/PoeAncientsPriceHelper'
$project = Join-Path $app 'PoeAncientsPriceHelper.csproj'
$properties = ([xml](Get-Content -LiteralPath $project -Raw -Encoding UTF8)).Project.PropertyGroup
$version = $properties.Version
$publisher = $properties.ThaiInstallerPublisher
if ([string]::IsNullOrWhiteSpace($publisher)) { throw 'Missing ThaiInstallerPublisher in project file' }
if ($version -cnotmatch '^\d+\.\d+\.\d+-th\.[1-9]\d*$') { throw "Invalid Thai version $version" }
$dir = Join-Path $OutputRoot $version
if (Test-Path -LiteralPath $dir) { throw "Use a fresh output directory. Already exists: $dir" }
& (Join-Path $PSScriptRoot 'Get-ThaiModels.ps1')
$stage = Join-Path $dir 'publish'
$assets = Join-Path $dir 'assets'
dotnet publish $project -c Release -r win-x64 --self-contained true -o $stage
if ($LASTEXITCODE) { throw 'Publish failed' }
Copy-Item -LiteralPath (Join-Path $root 'docs/thai.md'),(Join-Path $root 'docs/thai-items.csv') -Destination (Join-Path $stage 'docs')
& $Vpk pack --packId PoeAncientsPriceHelper.Thai --packAuthors $publisher --packVersion $version --packDir $stage `
    --outputDir $assets --channel win-th-x64 --runtime win-x64 --delta None `
    --mainExe PoeAncientsPriceHelper.exe --packTitle 'Poe Ancients Price Helper TH' --icon (Join-Path $app 'app.ico')
if ($LASTEXITCODE) { throw 'Velopack failed' }
$setup = Get-Item -LiteralPath (Join-Path $assets 'PoeAncientsPriceHelper.Thai-win-th-x64-Setup.exe')
if ($setup.VersionInfo.CompanyName -cne $publisher) {
    throw "Unexpected Setup publisher: $($setup.VersionInfo.CompanyName)"
}
$feed = Get-Content -LiteralPath (Join-Path $assets 'releases.win-th-x64.json') -Raw | ConvertFrom-Json
$file = "PoeAncientsPriceHelper.Thai-$version-win-th-x64-full.nupkg"
if ($feed.Assets.Count -ne 1 -or $feed.Assets[0].FileName -cne $file -or
    $feed.Assets[0].SHA256 -ne (Get-FileHash -LiteralPath (Join-Path $assets $file)).Hash) {
    throw 'Release feed does not match the packaged build'
}
Write-Output "Thai release assets: $assets"
