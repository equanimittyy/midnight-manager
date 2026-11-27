# Builds the installer on Windows: runs the tests, compiles the Release app, then runs Inno Setup.
# Needs the .NET SDK and Inno Setup 6. The installer lands in installer\Output.
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

dotnet test MidnightManager.Tests
if ($LASTEXITCODE) { throw 'Tests failed.' }

dotnet build MidnightManager -c Release
if ($LASTEXITCODE) { throw 'Build failed.' }

$iscc = Get-Command iscc.exe -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Source
if (-not $iscc) {
    $iscc = @(
        "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
        "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
        "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
    ) | Where-Object { Test-Path $_ } | Select-Object -First 1
}
if (-not $iscc) { throw 'Inno Setup 6 not found. Install it, for example with: winget install JRSoftware.InnoSetup' }

& $iscc installer\MidnightManager.iss
if ($LASTEXITCODE) { throw 'Installer build failed.' }
