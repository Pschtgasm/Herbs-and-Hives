# Baut die Bilder der Mod-Seite (docs\images) und icon.png aus den Renderbildern (render_page.py), den Icons und Screenshots.
# Aufruf: powershell -File tools\make_page_images.ps1 -Raw <ordner mit hives.png, herbs.png, mill.png, garden.png> [-Shots <ordner mit Screenshots>]
param([string]$Raw, [string]$Shots)
Add-Type -AssemblyName System.Drawing
$root = Split-Path $PSScriptRoot
$out = Join-Path $root 'docs\images'
$icons = Join-Path $root 'assets\icons'
$gold = [Drawing.Color]::FromArgb(255, 214, 120); $cream = [Drawing.Color]::FromArgb(240, 228, 205); $dim = [Drawing.Color]::FromArgb(190, 172, 142)

function Save-Jpg($bmp, $name, $quality = 88) {
  $enc = [Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object MimeType -eq 'image/jpeg'
  $p = New-Object Drawing.Imaging.EncoderParameters 1
  $p.Param[0] = New-Object Drawing.Imaging.EncoderParameter ([Drawing.Imaging.Encoder]::Quality), ([long]$quality)
  $bmp.Save((Join-Path $out $name), $enc, $p); "$name $($bmp.Width)x$($bmp.Height)"
}
function New-Canvas($w, $h) {
  $script:bmp = New-Object Drawing.Bitmap $w, $h
  $script:g = [Drawing.Graphics]::FromImage($bmp)
  $g.SmoothingMode = 'AntiAlias'; $g.InterpolationMode = 'HighQualityBicubic'; $g.PixelOffsetMode = 'HighQuality'; $g.TextRenderingHint = 'AntiAliasGridFit'
}
function Get-Font($size, $bold = $true) { New-Object Drawing.Font 'Palatino Linotype', $size, $(if ($bold) { 'Bold' } else { 'Regular' }), 'Pixel' }
function Write-Text($text, $font, $color, $x, $y, $align = 'Near', $shadow = $true) {
  $sf = New-Object Drawing.StringFormat; $sf.Alignment = $align
  if ($shadow) { foreach ($o in @(@(-2,0),@(2,0),@(0,-2),@(0,2),@(2,3),@(3,4))) { $b = New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(150, 10, 6, 3)); $g.DrawString($text, $font, $b, [single]($x + $o[0]), [single]($y + $o[1]), $sf) } }
  $g.DrawString($text, $font, (New-Object Drawing.SolidBrush $color), [single]$x, [single]$y, $sf)
}
function Draw-Image($path, $x, $y, $w, $h) { $i = [Drawing.Image]::FromFile($path); $g.DrawImage($i, $x, $y, $w, $h); $i.Dispose() }
# Renderbild aufhellen (Gamma, etwas mehr Saettigung)
function Draw-Render($path, $w, $h) {
  $i = [Drawing.Image]::FromFile($path); $s = 1.18; $r = 0.3 * (1 - $s); $gr = 0.59 * (1 - $s); $b = 0.11 * (1 - $s); $k = 1.06
  $m = New-Object Drawing.Imaging.ColorMatrix
  $m.Matrix00 = ($r + $s) * $k; $m.Matrix01 = $r * $k; $m.Matrix02 = $r * $k
  $m.Matrix10 = $gr * $k; $m.Matrix11 = ($gr + $s) * $k; $m.Matrix12 = $gr * $k
  $m.Matrix20 = $b * $k; $m.Matrix21 = $b * $k; $m.Matrix22 = ($b + $s) * $k
  $a = New-Object Drawing.Imaging.ImageAttributes; $a.SetColorMatrix($m); $a.SetGamma(0.72)
  $g.DrawImage($i, (New-Object Drawing.Rectangle 0, 0, $w, $h), 0, 0, $i.Width, $i.Height, [Drawing.GraphicsUnit]::Pixel, $a); $i.Dispose()
}
# Einfarbigen Hintergrund des Logos (Farbe der Ecke) vom Rand her durchsichtig machen (Innenflaechen bleiben)
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System; using System.Collections.Generic; using System.Drawing; using System.Drawing.Imaging; using System.Runtime.InteropServices;
public static class LogoCut {
  static int D(byte[] p, int i) { return Math.Max(Math.Abs(p[i * 4] - p[0]), Math.Max(Math.Abs(p[i * 4 + 1] - p[1]), Math.Abs(p[i * 4 + 2] - p[2]))); }
  public static void Run(string src, string dst) {
    using (var a = new Bitmap(src)) using (var b = new Bitmap(a.Width, a.Height, PixelFormat.Format32bppArgb)) {
      using (var g = Graphics.FromImage(b)) g.DrawImage(a, 0, 0, a.Width, a.Height);
      int w = b.Width, h = b.Height; var d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
      var p = new byte[w * h * 4]; Marshal.Copy(d.Scan0, p, 0, p.Length);
      var seen = new bool[w * h]; var q = new Queue<int>();
      for (int x = 0; x < w; x++) { q.Enqueue(x); q.Enqueue((h - 1) * w + x); }
      for (int y = 0; y < h; y++) { q.Enqueue(y * w); q.Enqueue(y * w + w - 1); }
      while (q.Count > 0) {
        int i = q.Dequeue(); if (seen[i]) continue; seen[i] = true;
        int m = Math.Max(Math.Abs(p[i * 4] - p[0]), Math.Max(Math.Abs(p[i * 4 + 1] - p[1]), Math.Abs(p[i * 4 + 2] - p[2])));
        if (m > 40) continue;
        p[i * 4 + 3] = (byte)(m <= 10 ? 0 : (m - 10) * 255 / 30);
        if (m > 22) continue;
        int cx = i % w, cy = i / w;
        if (cx > 0) q.Enqueue(i - 1); if (cx < w - 1) q.Enqueue(i + 1); if (cy > 0) q.Enqueue(i - w); if (cy < h - 1) q.Enqueue(i + w);
      }
      // eingeschlossene grosse Flaechen in Hintergrundfarbe (z. B. zwischen Fluegeln und Banner)
      var comp = new List<int>(); var vis = new bool[w * h];
      for (int s = 0; s < w * h; s++) {
        if (vis[s] || seen[s] || D(p, s) > 6) continue;
        comp.Clear(); var st = new Stack<int>(); st.Push(s); vis[s] = true;
        while (st.Count > 0) { int i = st.Pop(); comp.Add(i); int cx = i % w, cy = i / w;
          foreach (int n in new[] { cx > 0 ? i - 1 : -1, cx < w - 1 ? i + 1 : -1, cy > 0 ? i - w : -1, cy < h - 1 ? i + w : -1 })
            if (n >= 0 && !vis[n] && !seen[n] && D(p, n) <= 6) { vis[n] = true; st.Push(n); } }
        if (comp.Count >= w * h / 2500) foreach (int i in comp) { p[i * 4 + 3] = 0; for (int dy = -2; dy <= 2; dy++) for (int dx = -2; dx <= 2; dx++) { int x = i % w + dx, y = i / w + dy; if (x < 0 || y < 0 || x >= w || y >= h) continue; int k = y * w + x; int m = D(p, k); if (m > 6 && m <= 40 && p[k * 4 + 3] == 255) p[k * 4 + 3] = (byte)(m <= 10 ? 0 : (m - 10) * 255 / 30); } }
      }
      Marshal.Copy(p, 0, d.Scan0, p.Length); b.UnlockBits(d); b.Save(dst, ImageFormat.Png);
    }
  }
}
'@
[LogoCut]::Run("$Raw\logo.png", "$Raw\logo_cut.png")

function Draw-Panel($x, $y, $w, $h) {
  $r = New-Object Drawing.Rectangle $x, $y, $w, $h
  $g.FillRectangle((New-Object Drawing.Drawing2D.LinearGradientBrush $r, ([Drawing.Color]::FromArgb(62, 44, 30)), ([Drawing.Color]::FromArgb(38, 27, 19)), 90), $r)
  $g.DrawRectangle((New-Object Drawing.Pen ([Drawing.Color]::FromArgb(132, 96, 52)), 2), $r)
}

$L = @{
  en = @{ suf = ''
    hives = @(@('Log hive','Black Forest'),@('Moss nest','Swamp'),@('Stone mound','Mountains'),@('Straw skep','Plains'),@('Nesting wall','Mistlands'),@('Charred log','Ashlands'),@('Peat mound','Deep North'))
    herbs = @(@('Wild garlic','Meadows'),@('Juniper','Black Forest'),@('Bog myrtle','Swamp'),@('Samphire','Coast'),@('Angelica','Mountains'),@('Mustard','Plains'),@('Iceland moss','Mistlands'),@('Fireweed','Ashlands'),@('Scurvy grass','Deep North'))
    spices = @(@('Wild garlic salt','Health regeneration +25%'),@('Ground juniper','Stamina regeneration +25%'),@('Bog myrtle spice','Light poison resistance'),@('Sea salt','Swimming costs 25% less stamina'),@('Ground angelica','Light frost resistance'),@('Mustard powder','Melee damage +5%'),@('Moss powder','Eitr regeneration +25%'),@('Fireweed spice','Light fire resistance'),@('Scurvy grass spice','No "Cold" during the day'))
    head = @('Hive','Bee','Queen','Honey and its glaze','Growth of plants')
    bees = @(@('Dark forest bee','Fir honey','Stamina regeneration +10%'),@('Moss carder bee','Bog honey',('Poison damage taken '+[char]0x2212+'10%')),@('Stone bumblebee','Mountain blossom honey',('Frost damage taken '+[char]0x2212+'10%')),@('Heath bee','Heather honey','Melee attacks cost 5% less stamina'),@('Mason bee','Mistbloom honey','Eitr regeneration +10%'),@('Violet carpenter bee','Fireweed honey',('Fire damage taken '+[char]0x2212+'10%')),@('Arctic bumblebee','Arctic willow honey','Cold sets in 60 seconds later')); pct = '%' }
  de = @{ suf = '_de'
    hives = @(@('Klotzbeute','Schwarzwald'),@('Moosnest','Sumpf'),@('Steinhügel','Gebirge'),@('Strohkorb','Ebene'),@('Nistwand','Nebelland'),@('Brandholz-Stamm','Aschland'),@('Torfhügel','Hoher Norden'))
    herbs = @(@('Bärlauch','Wiese'),@('Wacholder','Schwarzwald'),@('Gagel','Sumpf'),@('Queller','Küste'),@('Engelwurz','Gebirge'),@('Senf','Ebene'),@('Isländisch Moos','Nebelland'),@('Weidenröschen','Aschland'),@('Löffelkraut','Hoher Norden'))
    spices = @(@('Bärlauchsalz','Gesundheits-Regeneration +25 %'),@('Wacholderpulver','Ausdauer-Regeneration +25 %'),@('Gagelwürze','Leichter Giftschutz'),@('Meersalz','Schwimmen kostet 25 % weniger Ausdauer'),@('Engelwurzpulver','Leichter Frostschutz'),@('Senfmehl','Nahkampfschaden +5 %'),@('Moospulver','Eitr-Regeneration +25 %'),@('Feuerkrautwürze','Leichter Feuerschutz'),@('Löffelkrautwürze','Kein „Kalt“ am Tag'))
    head = @('Unterkunft','Biene','Königin','Honig und seine Glasur','Pflanzenwachstum')
    bees = @(@('Dunkle Waldbiene','Tannenhonig','Ausdauer-Regeneration +10 %'),@('Mooshummel','Moorhonig',('Giftschaden '+[char]0x2212+'10 %')),@('Steinhummel','Bergblütenhonig',('Frostschaden '+[char]0x2212+'10 %')),@('Heidebiene','Heidehonig','Nahkampf kostet 5 % weniger Ausdauer'),@('Mauerbiene','Nebelblütenhonig','Eitr-Regeneration +10 %'),@('Blaue Holzbiene','Weidenröschenhonig',('Feuerschaden '+[char]0x2212+'10 %')),@('Polarhummel','Polarweidenhonig','Kälte setzt 60 Sekunden später ein')); pct = ' %' }
}
$herbIds = 'WildGarlic','Juniper','BogMyrtle','Samphire','Angelica','Mustard','IcelandMoss','Fireweed','ScurvyGrass'
$hiveIds = 'Log','Moss','Stone','Skep','Wall','Charred','Peat'
$queenIds = 'ForestBee','MossCarder','StoneBumble','HeathBee','MasonBee','CarpenterBee','ArcticBumble'
$honeyIds = 'Fir','Bog','Mountain','Heather','Mist','Fireweed','Arctic'
$growth = 20,40,40,20,60,60,40

function New-Row($file, $labels, $px, $name, $size = 34) {
  $src = [Drawing.Image]::FromFile((Join-Path $Raw $file)); $w = 2000; $h = [int]($src.Height * $w / $src.Width)
  New-Canvas $w $h; $k = $w / $src.Width; $src.Dispose(); Draw-Render (Join-Path $Raw $file) $w $h
  $r = New-Object Drawing.Rectangle 0, ($h - 210), $w, 211
  $g.FillRectangle((New-Object Drawing.Drawing2D.LinearGradientBrush $r, ([Drawing.Color]::FromArgb(0, 12, 9, 5)), ([Drawing.Color]::FromArgb(225, 12, 9, 5)), 90), $r)
  $f1 = Get-Font $size; $f2 = Get-Font ([math]::Min(25, $size - 4)) $false
  for ($i = 0; $i -lt $labels.Count; $i++) { $x = $px[$i] * $k; Write-Text $labels[$i][0] $f1 $gold $x ($h - 100) 'Center'; Write-Text $labels[$i][1] $f2 $cream $x ($h - 57) 'Center' }
  Save-Jpg $bmp $name; $g.Dispose(); $bmp.Dispose()
}

foreach ($lang in 'en','de') {
  $t = $L[$lang]
  New-Row 'hives.png' $t.hives @(191,492,784,1110,1484,1819,2159) "hives$($t.suf).jpg"
  New-Row 'herbs.png' $t.herbs @(200,479,766,999,1252,1508,1730,1985,2228) "herbs$($t.suf).jpg" 28

  # Gewuerze: 3 x 3 Karten, Kraut -> Gewuerz und Wirkung
  $cw = 540; $ch = 178; $gap = 14
  New-Canvas (3 * $cw + 4 * $gap) (3 * $ch + 4 * $gap); $g.Clear([Drawing.Color]::FromArgb(24, 17, 12))
  for ($i = 0; $i -lt 9; $i++) {
    $x = $gap + ($i % 3) * ($cw + $gap); $y = $gap + [math]::Floor($i / 3) * ($ch + $gap); Draw-Panel $x $y $cw $ch
    Draw-Image "$icons\herbs\HH_Herb$($herbIds[$i]).png" ($x + 16) ($y + 12) 92 92
    $pen = New-Object Drawing.Pen $gold, 5; $pen.EndCap = 'ArrowAnchor'; $pen.CustomEndCap = New-Object Drawing.Drawing2D.AdjustableArrowCap 3, 3; $g.DrawLine($pen, $x + 116, $y + 58, $x + 146, $y + 58)
    Draw-Image "$icons\spices\HH_Spice$($herbIds[$i]).png" ($x + 154) ($y + 12) 92 92
    Write-Text $t.spices[$i][0] (Get-Font 30) $gold ($x + 258) ($y + 20)
    Write-Text "$($t.herbs[$i][0])" (Get-Font 23 $false) $cream ($x + 260) ($y + 58)
    $fs = 26; while ($g.MeasureString($t.spices[$i][1], (Get-Font $fs)).Width -gt ($cw - 30)) { $fs-- }
    Write-Text $t.spices[$i][1] (Get-Font $fs) $cream ($x + 18) ($y + 122)
    Write-Text $t.herbs[$i][1] (Get-Font 20 $false) $dim ($x + 260) ($y + 88)
  }
  Save-Jpg $bmp "spices$($t.suf).jpg" 90; $g.Dispose(); $bmp.Dispose()

  # Bienen: eine Zeile je Art
  $w = 1680; $rh = 124; $top = 62
  New-Canvas $w ($top + 7 * ($rh + 10) + 6); $g.Clear([Drawing.Color]::FromArgb(24, 17, 12))
  $cx = 30, 425, 712, 890, 1470
  for ($c = 0; $c -lt 5; $c++) { Write-Text $t.head[$c] (Get-Font 25) $dim $(if ($c -eq 4) { 1545 } else { $cx[$c] }) 16 $(if ($c -eq 4) { 'Center' } else { 'Near' }) }
  for ($i = 0; $i -lt 7; $i++) {
    $y = $top + $i * ($rh + 10); Draw-Panel 12 $y ($w - 24) $rh
    Draw-Image "$icons\hives\HH_Hive$($hiveIds[$i]).png" 24 ($y + 8) 108 108
    Write-Text $t.hives[$i][0] (Get-Font 30) $gold 142 ($y + 24); Write-Text $t.hives[$i][1] (Get-Font 23 $false) $cream 143 ($y + 64)
    Write-Text $t.bees[$i][0] (Get-Font 27) $cream 425 ($y + 42)
    Draw-Image "$icons\bees\HH_Queen$($queenIds[$i]).png" 712 ($y + 12) 100 100
    Draw-Image "$icons\bees\HH_Honey$($honeyIds[$i]).png" 876 ($y + 12) 100 100
    Write-Text $t.bees[$i][1] (Get-Font 30) $gold 990 ($y + 24); Write-Text $t.bees[$i][2] (Get-Font 24 $false) $cream 991 ($y + 64)
    Write-Text "+$($growth[$i])$($t.pct)" (Get-Font 40) ([Drawing.Color]::FromArgb(160, 220, 120)) 1560 ($y + 34) 'Center'
  }
  Save-Jpg $bmp "bees$($t.suf).jpg" 90; $g.Dispose(); $bmp.Dispose()
}

# Muehle und Titelbild
New-Canvas 1400 788; Draw-Render "$Raw\mill.png" 1400 788; Save-Jpg $bmp "mill.jpg"
if (Test-Path "$Raw\garden.png") {
  $src = [Drawing.Image]::FromFile("$Raw\garden.png"); New-Canvas 2000 ([int](2000 * $src.Height / $src.Width)); $src.Dispose(); Draw-Render "$Raw\garden.png" $bmp.Width $bmp.Height
  Draw-Image "$Raw\logo_cut.png" 30 ([int](($bmp.Height - 690) / 2)) 690 690
  Save-Jpg $bmp 'banner.jpg'
}
# icon.png fuer Thunderstore (256 x 256)
New-Canvas 256 256; Draw-Image "$Raw\logo_cut.png" 0 0 256 256; $bmp.Save("$root\icon.png", [Drawing.Imaging.ImageFormat]::Png); 'icon.png 256x256'
# Ausschnitte aus Screenshots
if ($Shots -and (Test-Path "$Shots\20261216200548_1.jpg")) {
  $src = [Drawing.Image]::FromFile("$Shots\20261216200548_1.jpg"); New-Canvas 660 520; $g.DrawImage($src, (New-Object Drawing.Rectangle 0, 0, 660, 520), 30, 440, 660, 520, 'Pixel'); Save-Jpg $bmp 'tooltip.jpg' 92; $src.Dispose()
  $src = [Drawing.Image]::FromFile("$Shots\20261216145725_1.jpg"); New-Canvas 1200 750; $g.DrawImage($src, (New-Object Drawing.Rectangle 0, 0, 1200, 750), 560, 430, 960, 600, 'Pixel'); Save-Jpg $bmp 'pollination.jpg' 90; $src.Dispose()
}
