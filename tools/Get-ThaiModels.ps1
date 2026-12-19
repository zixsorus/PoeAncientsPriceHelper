$ErrorActionPreference = "Stop"
$root = Join-Path $PSScriptRoot "../src/PoeAncientsPriceHelper/tessdata"
New-Item -ItemType Directory -Force -Path $root | Out-Null
$base = 'https://raw.githubusercontent.com/tesseract-ocr/tessdata_fast/87416418657359cb625c412a48b6e1d6d41c29bd'
$hashes = @{
    'tha.traineddata' = '294227CC2D1292B0ACB28D61D4115C88252B96D466CA90B417CF4CF0C67BF07C'
    'eng.traineddata' = '7D4322BD2A7749724879683FC3912CB542F19906C83BCC1A52132556427170B2'
    'LICENSE' = 'CFC7749B96F63BD31C3C42B5C471BF756814053E847C10F3EB003417BC523D30'
}
foreach ($name in $hashes.Keys) {
    $path = Join-Path $root $name
    if (!(Test-Path -LiteralPath $path)) {
        Invoke-WebRequest "$base/$name" -OutFile "$path.partial" -UseBasicParsing
        if ((Get-FileHash -LiteralPath "$path.partial").Hash -ne $hashes[$name]) { throw "Download mismatch: $name" }
        Move-Item -LiteralPath "$path.partial" -Destination $path
    }
    if ((Get-FileHash -LiteralPath $path).Hash -ne $hashes[$name]) { throw "Unexpected file: $path" }
    Write-Output "Verified $name"
}
