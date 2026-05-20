$p = Get-Process Web_Stadium -ErrorAction SilentlyContinue
if ($p) {
    $p | Stop-Process -Force
    Write-Host "Da dung Web_Stadium.exe" -ForegroundColor Green
} else {
    Write-Host "App khong chay." -ForegroundColor Yellow
}
