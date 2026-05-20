@echo off
echo Khoi chay app voi che do watch (tu reload khi sua code)...
echo Nhan Ctrl+C de dung.
echo.
dotnet watch run --project "%~dp0Web_Stadium\Web_Stadium.csproj" %*
