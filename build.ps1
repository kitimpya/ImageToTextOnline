# Builds PandaSetup.exe on a Windows PC. Needs the .NET 10 SDK and NSIS (winget install Microsoft.DotNet.SDK.10 NSIS.NSIS)
$ErrorActionPreference = "Stop"; Set-Location $PSScriptRoot
dotnet run --project src/Panda.Tests -c Release; if ($LASTEXITCODE) { throw "Tests failed" }
if (Test-Path dist) { Remove-Item dist -Recurse -Force }
dotnet publish src/Panda.App -c Release -o dist; if ($LASTEXITCODE) { throw "Build failed" }
# To sign the app, run signtool here on dist\ImageToTextPanda.exe, and again on installer\PandaSetup.exe at the end
$nsis = (Get-Command makensis -ErrorAction SilentlyContinue).Source; if (-not $nsis) { $nsis = "${env:ProgramFiles(x86)}\NSIS\makensis.exe" }
& $nsis installer\panda.nsi; if ($LASTEXITCODE) { throw "Installer failed" }
Write-Host "Done: installer\PandaSetup.exe"
