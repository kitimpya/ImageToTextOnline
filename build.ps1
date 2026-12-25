# Builds PandaSetup.exe on a Windows PC. Needs the .NET 10 SDK and NSIS (winget install Microsoft.DotNet.SDK.10 NSIS.NSIS)
$ErrorActionPreference = "Stop"; Set-Location $PSScriptRoot
dotnet run --project src/Panda.Tests -c Release; if ($LASTEXITCODE) { throw "Tests failed" }
if (Test-Path dist) { Remove-Item dist -Recurse -Force }
dotnet publish src/Panda.App -c Release -o dist; if ($LASTEXITCODE) { throw "Build failed" }
# To sign the app, run signtool here on dist\ImageToTextPanda.exe, and again on installer\PandaSetup.exe at the end
$nsis = (Get-Command makensis -ErrorAction SilentlyContinue).Source; if (-not $nsis) { $nsis = "${env:ProgramFiles(x86)}\NSIS\makensis.exe" }
& $nsis installer\panda.nsi; if ($LASTEXITCODE) { throw "Installer failed" }
dotnet build src/Panda.Launcher -c Release; if ($LASTEXITCODE) { throw "Launcher failed" }
dotnet tool restore; $v = ([xml](Get-Content src/Panda.Launcher/Panda.Launcher.csproj)).Project.PropertyGroup.Version
dotnet wix extension add -g WixToolset.UI.wixext/5.0.2; dotnet wix build installer/launcher/launcher.wxs -d "Version=$v" -loc installer/launcher/words.wxl -ext WixToolset.UI.wixext -arch x86 -pdbtype none -o installer/PandaLauncher.msi; if ($LASTEXITCODE) { throw "Launcher package failed" }
Write-Host "Done: installer\PandaSetup.exe and installer\PandaLauncher.msi"
