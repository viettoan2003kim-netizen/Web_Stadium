$proj = Join-Path $PSScriptRoot "Web_Stadium\Web_Stadium.csproj"
if (-not (Test-Path $proj)) {
    Write-Error "Khong tim thay project tai: $proj"
    exit 1
}
Write-Host "Khoi chay app voi che do watch (tu reload khi sua code)..." -ForegroundColor Cyan
Write-Host "Nhan Ctrl+C de dung." -ForegroundColor Yellow
Write-Host ""
& dotnet watch run --project $proj @args
