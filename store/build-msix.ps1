# Makes store\ImageToTextPanda.msix from the dist folder. Microsoft signs it after upload, so no certificate is needed.
param([switch]$Test)   # -Test also makes a signed copy that can be installed on this computer for checking
$ErrorActionPreference = "Stop"; Set-Location (Join-Path $PSScriptRoot "..")
$kit = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\10.*\x64\makeappx.exe" | Sort-Object { [version]$_.Directory.Parent.Name } | Select-Object -Last 1; if (-not $kit) { throw "Install the Windows SDK first" }; $bin = $kit.DirectoryName
$id = Get-Content store\identity.json -Raw | ConvertFrom-Json; $ver = ([xml](Get-Content src\Directory.Build.props)).Project.PropertyGroup.Version + ".0"
$types = ".jpg .jpeg .png .webp .bmp .tif .tiff .gif .heic .heif .jfif .pdf .docx .doc .docm .xlsx .xls .xlsm .pptx .ppt .pptm .csv .tsv .txt .md .html .htm".Split(" ") | ForEach-Object { "<uap:FileType>$_</uap:FileType>" }
$out = "store\package"; if (Test-Path $out) { Remove-Item $out -Recurse -Force }; Copy-Item dist $out -Recurse; Copy-Item store\Images "$out\Images" -Recurse
$m = (Get-Content store\AppxManifest.xml -Raw).Replace("@NAME@", $id.Name).Replace("@PUBLISHER@", [Security.SecurityElement]::Escape($id.Publisher)).Replace("@DISPLAY@", [Security.SecurityElement]::Escape($id.PublisherDisplayName)).Replace("@VERSION@", $ver).Replace("@TYPES@", -join $types)
[IO.File]::WriteAllText((Join-Path $PWD "$out\AppxManifest.xml"), $m)
& "$bin\makepri.exe" createconfig /cf store\priconfig.xml /dq en-US /o | Out-Null; & "$bin\makepri.exe" new /pr $out /cf store\priconfig.xml /mn "$out\AppxManifest.xml" /of "$out\resources.pri" /o | Out-Null; if ($LASTEXITCODE) { throw "makepri failed" }; Remove-Item store\priconfig.xml
& "$bin\makeappx.exe" pack /d $out /p store\ImageToTextPanda.msix /o | Select-Object -Last 3; if ($LASTEXITCODE) { throw "makeappx failed" }
if ($id.Name -like "REPLACE*") { Write-Warning "store\identity.json still has placeholders, so Partner Center will not accept this package yet." }
if ($Test) {
  $c = New-SelfSignedCertificate -Type Custom -Subject $id.Publisher -KeyUsage DigitalSignature -FriendlyName "Panda test" -CertStoreLocation Cert:\CurrentUser\My -TextExtension @("2.5.29.37={text}1.3.6.1.5.5.7.3.3", "2.5.29.19={text}")
  Export-Certificate -Cert $c -FilePath store\test.cer | Out-Null; Import-Certificate -FilePath store\test.cer -CertStoreLocation Cert:\LocalMachine\TrustedPeople | Out-Null
  Copy-Item store\ImageToTextPanda.msix store\test.msix -Force; & "$bin\signtool.exe" sign /fd SHA256 /sha1 $c.Thumbprint store\test.msix; if ($LASTEXITCODE) { throw "signing failed" }
}
