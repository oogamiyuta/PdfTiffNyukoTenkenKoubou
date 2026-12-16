# PDF・TIFF入稿点検工房 (無料版) publish手順
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
Push-Location $root
try {
    dotnet publish PdfTiffNyukoTenkenKoubou.vbproj -c Release -r win-x64 --self-contained false `
        -p:PublishSingleFile=false -o publish
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed" }
    $proc = Start-Process -FilePath ".\publish\PdfTiffNyukoTenkenKoubou.exe" `
        -ArgumentList "--selftest", "selftest-output" -Wait -PassThru
    if ($proc.ExitCode -ne 0) { throw "selftest failed" }
    Write-Host "publish完了: $root\publish"
}
finally { Pop-Location }
