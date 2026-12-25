# Runs the installer like a person would and saves a picture of every page
param($Out = "selftest")
Add-Type -AssemblyName System.Drawing, System.Windows.Forms
Add-Type @"
using System; using System.Runtime.InteropServices;
public static class W { [StructLayout(LayoutKind.Sequential)] public struct R { public int L, T, Ri, B; }
[DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h); [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f); [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out R r); [DllImport("user32.dll")] public static extern IntPtr FindWindowEx(IntPtr p, IntPtr a, string c, string t); [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr h, uint m, IntPtr w, IntPtr l); [DllImport("user32.dll")] public static extern IntPtr GetDlgItem(IntPtr h, int id); [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l); }
"@
$p = Start-Process installer\PandaSetup.exe -PassThru; $h = [IntPtr]::Zero
for ($i = 0; $i -lt 60 -and $h -eq 0; $i++) { Start-Sleep -Milliseconds 500; $p.Refresh(); $h = $p.MainWindowHandle }
function Shot($n) { $r = New-Object W+R; [void][W]::GetWindowRect($h, [ref]$r); $b = New-Object Drawing.Bitmap ($r.Ri - $r.L), ($r.B - $r.T); $g = [Drawing.Graphics]::FromImage($b); $dc = $g.GetHdc(); [void][W]::PrintWindow($h, $dc, 2); $g.ReleaseHdc($dc); $b.Save("$PWD\$Out\$n.png"); "$n $($b.Width)x$($b.Height)" }
function Next { [void][W]::PostMessage([W]::GetDlgItem($h, 1), 0xF5, 0, 0) }
Start-Sleep 1; Shot v-setup-1; Next; Start-Sleep 1; Shot v-setup-2; Next; Start-Sleep -Milliseconds 1500; Shot v-setup-3
for ($i = 0; $i -lt 60; $i++) { Start-Sleep 1; if (Get-ChildItem "$env:LOCALAPPDATA\Programs\ImageToTextPanda\Uninstall.exe" -ErrorAction SilentlyContinue) { break } }
Start-Sleep 5; Next; Start-Sleep 1; Shot v-setup-4; Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue
