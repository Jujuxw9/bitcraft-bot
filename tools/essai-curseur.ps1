# Essai du curseur (v0.4.43, 02/12) : note pendant N secondes la forme du curseur de la souris, telle que Windows la
# donne (GetCursorInfo). Lecture seule : rien n'est envoyé au jeu, aucune mémoire du jeu n'est lue.
# Chaque nouvelle forme est enregistrée en image dans images\analyse\curseur\.
param([int]$Secondes = 120)

Add-Type -AssemblyName System.Drawing
Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class CursorProbe {
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X; public int Y; }
    [StructLayout(LayoutKind.Sequential)] public struct CURSORINFO { public int cbSize; public int flags; public IntPtr hCursor; public POINT pt; }
    [DllImport("user32.dll")] public static extern bool GetCursorInfo(ref CURSORINFO pci);
    [DllImport("user32.dll")] public static extern bool DrawIconEx(IntPtr hdc, int x, int y, IntPtr hIcon, int cx, int cy, int step, IntPtr brush, int flags);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern int GetWindowThreadProcessId(IntPtr h, out int pid);
    public static CURSORINFO Read() { var c = new CURSORINFO(); c.cbSize = Marshal.SizeOf(c); GetCursorInfo(ref c); return c; }
}
"@

$racine = Split-Path -Parent $PSScriptRoot
$dossier = Join-Path $racine "images\analyse\curseur"
New-Item -ItemType Directory -Force $dossier | Out-Null
$vus = @{}
$fin = (Get-Date).AddSeconds($Secondes)
Write-Output "Écoute du curseur pendant $Secondes s. Passe la souris sur : un arbre, une cuisine, le chariot, un rocher, le sol."
$precedent = [IntPtr]::new(-1)
while ((Get-Date) -lt $fin) {
    $c = [CursorProbe]::Read()
    if ($c.hCursor -ne $precedent) {
        $precedent = $c.hCursor
        $procId = 0
        [void][CursorProbe]::GetWindowThreadProcessId([CursorProbe]::GetForegroundWindow(), [ref]$procId)
        $prog = (Get-Process -Id $procId -ErrorAction SilentlyContinue).ProcessName
        $cle = $c.hCursor.ToInt64()
        $nouveau = -not $vus.ContainsKey($cle)
        if ($nouveau) {
            $bmp = New-Object System.Drawing.Bitmap 48, 48
            $g = [System.Drawing.Graphics]::FromImage($bmp)
            $g.Clear([System.Drawing.Color]::Magenta)
            $hdc = $g.GetHdc()
            [void][CursorProbe]::DrawIconEx($hdc, 0, 0, $c.hCursor, 48, 48, 0, [IntPtr]::Zero, 3)
            $g.ReleaseHdc($hdc)
            $fichier = Join-Path $dossier ("{0:yyyyMMdd_HHmmss}_curseur_{1}.png" -f (Get-Date), $cle)
            $bmp.Save($fichier, [System.Drawing.Imaging.ImageFormat]::Png)
            $g.Dispose(); $bmp.Dispose()
            $vus[$cle] = $fichier
        }
        Write-Output ("{0:HH:mm:ss.fff}  curseur {1}  visible={2}  souris=({3},{4})  fenêtre={5}{6}" -f (Get-Date), $cle, ($c.flags -band 1), $c.pt.X, $c.pt.Y, $prog, $(if ($nouveau) { "  NOUVEAU" } else { "" }))
    }
    Start-Sleep -Milliseconds 50
}
Write-Output "Fin : $($vus.Count) forme(s) de curseur vue(s)."
