param($Msi, $Out)
Add-Type -AssemblyName System.Drawing
Add-Type @"
using System; using System.Text; using System.Runtime.InteropServices;
public static class Q { [StructLayout(LayoutKind.Sequential)] public struct R { public int L, T, Ri, B; } public delegate bool E(IntPtr h, IntPtr l);
[DllImport("user32.dll")] static extern bool EnumWindows(E e, IntPtr l); [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr p, E e, IntPtr l); [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h); [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n); [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
[DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f); [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out R r); [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
static string Text(IntPtr h) { var s = new StringBuilder(300); GetWindowText(h, s, 300); return s.ToString(); }
public static IntPtr Find(string t) { IntPtr r = IntPtr.Zero; EnumWindows((h, l) => { var c = new StringBuilder(100); GetClassName(h, c, 100); if (IsWindowVisible(h) && c.ToString() == "MsiDialogCloseClass" && Text(h).Contains(t)) { r = h; return false; } return true; }, IntPtr.Zero); return r; }
public static bool Click(IntPtr w, string t) { bool ok = false; EnumChildWindows(w, (h, l) => { if (Text(h).Replace("&", "") == t) { PostMessage(h, 0xF5, IntPtr.Zero, IntPtr.Zero); ok = true; return false; } return true; }, IntPtr.Zero); return ok; } }
"@
function Shot($n) { $h = [Q]::Find('ImageToText Panda Launcher'); if ($h -eq 0) { "no window for $n"; return }; $r = New-Object Q+R; [void][Q]::GetWindowRect($h, [ref]$r); $b = New-Object Drawing.Bitmap ($r.Ri - $r.L), ($r.B - $r.T); $g = [Drawing.Graphics]::FromImage($b); $dc = $g.GetHdc(); [void][Q]::PrintWindow($h, $dc, 2); $g.ReleaseHdc($dc); $b.Save("$Out\$n.png"); "$n $($b.Width)x$($b.Height)" }
function Click($t) { "click ${t}: $([Q]::Click([Q]::Find('ImageToText Panda Launcher'), $t))" }
[void](Start-Process msiexec -ArgumentList '/i', "`"$Msi`"" -PassThru); for ($i = 0; $i -lt 40 -and [Q]::Find('ImageToText Panda Launcher') -eq 0; $i++) { Start-Sleep -Milliseconds 500 }
Start-Sleep 2; Shot m-1-welcome; Click "Install"; Start-Sleep -Milliseconds 150; Shot m-2-progress; Start-Sleep 8; Shot m-3-finish; Click 'Finish'; Start-Sleep 6; "Launcher opened by itself: $([bool](Get-Process PandaLauncher -ErrorAction SilentlyContinue))"
