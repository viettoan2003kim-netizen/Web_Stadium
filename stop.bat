@echo off
echo Dang dung Web_Stadium...
taskkill /F /IM Web_Stadium.exe >nul 2>&1
if errorlevel 1 (
    echo App khong chay.
) else (
    echo Da dung app thanh cong.
)
