@echo off
rem publish.cmd – baut die Helix-Toolchain als selbstständige Distribution.
rem
rem Ergebnis: publish\%RID%\ mit
rem   - helix.exe           (eine Datei, .NET-Runtime ist eingebettet)
rem   - libs\core.lib.hxa   (Basisklassenbibliothek, mit dem frischen helix gebaut)
rem
rem Verwendung: publish.cmd [rid]
rem   rid = z. B. win-x64 (Standard) oder win-arm64
rem   (Linux-Nutzer verwenden bitte publish.sh)

setlocal
set RID=%1
if "%RID%"=="" set RID=win-x64
set SCRIPT_DIR=%~dp0
set PUBLISH_DIR=%SCRIPT_DIR%publish\%RID%

echo ==^> Veroffentliche Helix nach publish\%RID% ...

rem 1) CLI als selbstständige Einzel-Datei bauen (Runtime ist enthalten).
dotnet publish "%SCRIPT_DIR%src\Helix.Cli\Helix.Cli.csproj" ^
    -c Release ^
    -r %RID% ^
    --self-contained true ^
    -p:PublishSingleFile=true ^
    -p:IncludeNativeLibrariesForSelfExtract=true ^
    -p:DebugSymbols=false ^
    -o "%PUBLISH_DIR%"
if errorlevel 1 goto :error

rem 2) Die Basisklassenbibliothek mit dem frisch gebauten helix ubersetzen –
rem    Bootstrapping: Das Werkzeug baut seine eigene Standardbibliothek.
rem    Sie liegt im libs\-Unterordner, wo die Runtime sie findet.
"%PUBLISH_DIR%\helix.exe" build --lib "%SCRIPT_DIR%bcl" ^
    --name core ^
    --out "%PUBLISH_DIR%\libs\core.lib.hxa" ^
    --no-src ^
    --no-bcl
if errorlevel 1 goto :error

echo.
echo ==^> Fertig: %PUBLISH_DIR%
echo     helix.exe            (Toolchain)
echo     libs\core.lib.hxa    (Basisklassenbibliothek inkl. Testklassen)
echo.
echo Schnelltest:
echo   cd /d "%PUBLISH_DIR%" && helix.exe version
goto :eof

:error
echo.
echo FEHLER: Publish fehlgeschlagen.
exit /b 1
