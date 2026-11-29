@echo off
cd /d "%~dp0"
where dotnet >nul 2>&1 || (echo Install the .NET 8 SDK from https://dotnet.microsoft.com/download/dotnet/8.0 & pause & exit /b 1)
dotnet publish JellyfinCollectionManager.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish
if errorlevel 1 (pause & exit /b 1)
echo Built successfully. Open publish\JellyfinCollectionManager.exe
pause
