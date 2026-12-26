# Buys nothing, but does everything else a buyer does: download by order, install the launcher, then the panda
$ErrorActionPreference = "Stop"; Copy-Item installer\PandaLauncher.msi (New-Item web\public\download -ItemType Directory -Force).FullName -Force; Remove-Item shop-code.txt -ErrorAction SilentlyContinue
$shop = Start-Process node -ArgumentList 'installer/launcher/test-shop.mjs' -PassThru -NoNewWindow; for ($i = 0; $i -lt 240 -and -not (Test-Path shop-code.txt); $i++) { Start-Sleep -Milliseconds 500 }; $code = Get-Content shop-code.txt; $order, $key = $code.Split('.')
$out = (New-Item selftest\launcher -ItemType Directory -Force).FullName; $r = Invoke-WebRequest "http://127.0.0.1:8098/launcher?order=$order&key=$key"; $name = [regex]::Match([string]$r.Headers['Content-Disposition'], 'filename="(.+)"').Groups[1].Value; $msi = "$out\$($name -replace '\.msi$', ' (1).msi')"; [IO.File]::WriteAllBytes($msi, $r.Content); "Downloaded $name, $([math]::Round($r.Content.Length / 1kb)) KB"
./installer/launcher/pictures.ps1 $msi $out   # by hand, page by page
Get-Process PandaLauncher -ErrorAction SilentlyContinue | Stop-Process -Force; Start-Sleep 1
$p = Start-Process msiexec -ArgumentList '/i', "`"$msi`"", '/qn', '/l*v', "`"$out\msi.log`"" -PassThru -Wait; "Quiet install ended with $($p.ExitCode)"
$exe = "$env:LOCALAPPDATA\Programs\ImageToTextPanda Launcher\PandaLauncher.exe"; if (-not (Test-Path $exe)) { Get-Content "$out\msi.log" -Tail 60; throw 'The launcher was not installed' }; "Desktop shortcut: $(Test-Path "$([Environment]::GetFolderPath('Desktop'))\ImageToText Panda Launcher.lnk")"
$t = Start-Process $exe -ArgumentList '--selftest', "`"$out`"", 'http://127.0.0.1:8098', $code -PassThru; if (-not $t.WaitForExit(420000)) { $t.Kill() }; Get-Content "$out\launcher.txt"; Get-Content "$env:LOCALAPPDATA\ImageToTextPanda Launcher\log.txt" -Tail 20 -ErrorAction SilentlyContinue
# an ordinary start, as a person would do it
$n = Start-Process $exe -PassThru; Start-Sleep 5; $n.Refresh(); "Opens normally: $(-not $n.HasExited), memory $([math]::Round($n.WorkingSet64 / 1mb)) MB"; $n | Stop-Process -Force; Start-Sleep 1
$u = Start-Process msiexec -ArgumentList '/x', "`"$msi`"", '/qn' -PassThru -Wait; "Removes cleanly: $($u.ExitCode -eq 0 -and -not (Test-Path $exe))"; Remove-Item $msi; $shop | Stop-Process -Force
if ($t.ExitCode -ne 0 -or -not (Test-Path "$out\launcher.txt")) { exit 1 }
exit 0
