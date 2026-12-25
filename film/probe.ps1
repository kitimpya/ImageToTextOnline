Add-Type -Path film/Screen.cs
"modes: " + [Screen2]::Modes(); "set 1920x1080: " + [Screen2]::Set(1920,1080); Start-Sleep 2; "scale: " + [Screen2]::Scale(1); Start-Sleep 4
Add-Type -AssemblyName System.Windows.Forms; "bounds " + [Windows.Forms.Screen]::PrimaryScreen.Bounds
Start-Process explorer.exe "$HOME\Documents"; Start-Sleep 5
"cores $((Get-CimInstance Win32_ComputerSystem).NumberOfLogicalProcessors)"; Get-Command ffmpeg -ErrorAction SilentlyContinue | % Source; if (-not (Get-Command ffmpeg -ErrorAction SilentlyContinue)) { choco install ffmpeg -y --no-progress | Select -Last 2; $env:Path += ";C:\ProgramData\chocolatey\bin" }
ffmpeg -hide_banner -y -f gdigrab -framerate 30 -i desktop -t 8 -c:v libx264 -preset ultrafast -crf 14 probe.mkv 2>&1 | Select -Last 6
ffmpeg -hide_banner -y -i probe.mkv -frames:v 1 probe.png 2>&1 | Out-Null
Get-Process | ? MainWindowTitle | Select ProcessName, MainWindowTitle | ft | Out-String
