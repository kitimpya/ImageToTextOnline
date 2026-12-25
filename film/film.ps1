$ErrorActionPreference = 'Continue'
Add-Type -Path film/Screen.cs; "size $([Screen2]::Set(1920,1080))"; Start-Sleep 2; [Screen2]::Scale(1); Start-Sleep 2
# a tidy desktop
$a = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced'; Set-ItemProperty $a HideFileExt 0; Set-ItemProperty $a HideIcons 1; Set-ItemProperty $a ShowTaskViewButton 0; New-Item 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Search' -Force | Out-Null; Set-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Search' SearchboxTaskbarMode 1
Add-Type 'using System.Runtime.InteropServices; public class Spi { [DllImport("user32", CharSet=CharSet.Unicode)] public static extern bool SystemParametersInfoW(uint a, uint b, string c, uint d); [DllImport("user32")] public static extern bool SystemParametersInfoW(uint a, uint b, System.IntPtr c, uint d); }'
[Spi]::SystemParametersInfoW(20, 0, "$PWD\film\wallpaper.png", 3); "cursor $([Spi]::SystemParametersInfoW(0x2029, 0, [IntPtr]48, 1))"
$docs = [Environment]::GetFolderPath('MyDocuments'); Get-ChildItem $docs | Remove-Item -Recurse -Force -ErrorAction SilentlyContinue; Copy-Item film\docs\* $docs
Stop-Process -Name explorer -Force; Start-Sleep 4; if (-not (Get-Process explorer -ErrorAction SilentlyContinue)) { Start-Process explorer }
# programs that open the results
choco install libreoffice-fresh -y --no-progress | Select-Object -Last 3; $env:Path += ';C:\ProgramData\chocolatey\bin'; if (-not (Get-Command ffmpeg -ErrorAction SilentlyContinue)) { choco install ffmpeg -y --no-progress | Select-Object -Last 2 }
$lo = "$env:ProgramFiles\LibreOffice\program\soffice.exe"; "LibreOffice: $(Test-Path $lo)"
$x = "$env:APPDATA\LibreOffice\4\user"; New-Item $x -ItemType Directory -Force | Out-Null
@'
<?xml version="1.0" encoding="UTF-8"?><oor:items xmlns:oor="http://openoffice.org/2001/registry" xmlns:xs="http://www.w3.org/2001/XMLSchema" xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">
<item oor:path="/org.openoffice.Office.Common/Misc"><prop oor:name="ShowTipOfTheDay" oor:op="fuse"><value>false</value></prop></item><item oor:path="/org.openoffice.Office.Common/Misc"><prop oor:name="FirstRun" oor:op="fuse"><value>false</value></prop></item><item oor:path="/org.openoffice.Office.Common/Misc"><prop oor:name="ShowDonation" oor:op="fuse"><value>false</value></prop></item><item oor:path="/org.openoffice.Office.Common/Misc"><prop oor:name="PerformFileExtCheck" oor:op="fuse"><value>false</value></prop></item><item oor:path="/org.openoffice.Setup/Office"><prop oor:name="ooSetupInstCompleted" oor:op="fuse"><value>true</value></prop></item><item oor:path="/org.openoffice.Setup/Product"><prop oor:name="ooSetupLastVersion" oor:op="fuse"><value>99.9</value></prop></item><item oor:path="/org.openoffice.Setup/Product"><prop oor:name="WhatsNew" oor:op="fuse"><value>false</value></prop></item></oor:items>
'@ | Set-Content "$x\registrymodifications.xcu" -Encoding utf8
$w = Start-Process $lo -ArgumentList '--norestore', '--calc' -PassThru; Start-Sleep 22; Get-Process soffice* | ForEach-Object { $_.CloseMainWindow() } | Out-Null; Start-Sleep 4; Get-Process soffice* | Stop-Process -Force; Start-Sleep 1; Start-Process $lo -ArgumentList '--quickstart', '--norestore'
# Chrome without questions, and the website under its own address
foreach ($k in 'BrowserSignin', 'DefaultBrowserSettingEnabled', 'MetricsReportingEnabled', 'PromotionalTabsEnabled', 'PrivacySandboxPromptEnabled', 'SearchSuggestEnabled') { New-Item 'HKLM:\Software\Policies\Google\Chrome' -Force -ErrorAction SilentlyContinue | Out-Null }; foreach ($k in 'BrowserSignin', 'DefaultBrowserSettingEnabled', 'MetricsReportingEnabled', 'PromotionalTabsEnabled', 'PrivacySandboxPromptEnabled') { Set-ItemProperty 'HKLM:\Software\Policies\Google\Chrome' $k 0 -Type DWord }
$c = New-SelfSignedCertificate -DnsName imagetotextonline.co.ke -CertStoreLocation Cert:\LocalMachine\My; Export-PfxCertificate $c -FilePath film.pfx -Password (ConvertTo-SecureString film -AsPlainText -Force) | Out-Null; $s = New-Object System.Security.Cryptography.X509Certificates.X509Store 'Root', 'LocalMachine'; $s.Open('ReadWrite'); $s.Add($c); $s.Close(); Add-Content $env:windir\System32\drivers\etc\hosts "`n127.0.0.1 imagetotextonline.co.ke"; Start-Process node -ArgumentList 'film/serve.mjs' -WindowStyle Hidden
# the panda, installed the normal way
Start-Process app\PandaSetup.exe -ArgumentList '/S' -Wait; $d = "$env:LOCALAPPDATA\ImageToTextPanda"; New-Item $d -ItemType Directory -Force | Out-Null; '{"Welcomed":true,"Parked":true,"X":1420,"Y":540,"Size":84,"Theme":"light"}' | Set-Content "$d\settings.json"
Get-Process ImageToTextPanda -ErrorAction SilentlyContinue | Stop-Process -Force; $exe = "$env:LOCALAPPDATA\Programs\ImageToTextPanda\ImageToTextPanda.exe"; "Panda: $(Test-Path $exe)"
dotnet build film/Director -c Release -o director -v q; Start-Process $exe; Start-Sleep 8
./director/Director.exe; "director $LASTEXITCODE"; Copy-Item "$docs\Prices.xlsx", "$docs\Rental agreement - signed.pdf" . -ErrorAction SilentlyContinue; Copy-Item "$docs\Panda Converter\*" . -ErrorAction SilentlyContinue; Copy-Item "$d\log.txt" panda-log.txt -ErrorAction SilentlyContinue
if (Test-Path film.mkv) { ffprobe -v error -show_entries format=start_time,duration,size film.mkv }
exit 0
