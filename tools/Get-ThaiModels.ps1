$ErrorActionPreference = "Stop"
$root = Join-Path $PSScriptRoot "../src/PoeAncientsPriceHelper/openthai"
New-Item -ItemType Directory -Force -Path $root | Out-Null
# OpenThai 2.2 OCR Text (iApp). Our panel detector already isolates each line.
$openThai = 'https://huggingface.co/iapp/OpenThai2.2-OCR-Text-20261127/resolve/81237a7e44cee9588ca31bea0f0abdf0653adcb1'
$hashes = @{
    'rec.onnx' = '82EC89533346FAADCB30DF96703DAD2DD7521DE65709E60D83FD9745B8968124'
    'rec_dict.txt' = '259EF2636CEC0EEAE225AE9FD9A63FA9305285650C22D7EC34FE8A82B24C2F1A'
    'NOTICE' = 'BF146B77496B7893D28A5900DC7286631C767429240B61BA04AA1D495A86168D'
}
foreach ($name in $hashes.Keys) {
    $path = Join-Path $root "openthai-$name"
    if (!(Test-Path -LiteralPath $path)) {
        Invoke-WebRequest "$openThai/$name" -OutFile "$path.partial" -UseBasicParsing
        if ((Get-FileHash -LiteralPath "$path.partial").Hash -ne $hashes[$name]) { throw "Download mismatch: $name" }
        Move-Item -LiteralPath "$path.partial" -Destination $path
    }
    if ((Get-FileHash -LiteralPath $path).Hash -ne $hashes[$name]) { throw "Unexpected file: $path" }
    Write-Output "Verified $name"
}
