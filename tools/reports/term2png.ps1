# Снимок вывода команды в виде окна терминала (PNG) для отчётов: текст файла рисуется моноширинным шрифтом
# на тёмном фоне с заголовком окна. Только .NET Framework (System.Drawing), без сторонних программ.
#   powershell -File tools\reports\term2png.ps1 -In вывод.txt -Out рисунок.png -Title "PowerShell — BeerAndDragon"
#   -Highlight 'ERROR|FAIL'  -- строки, совпавшие с регулярным выражением, выделяются цветом
#   -MaxCols 150             -- длинные строки переносятся
param(
    [Parameter(Mandatory = $true)][string]$In,
    [Parameter(Mandatory = $true)][string]$Out,
    [string]$Title = 'Windows PowerShell',
    [string]$Highlight = '',
    [string]$Good = '',
    [int]$MaxCols = 150,
    [int]$FontSize = 13
)
Add-Type -AssemblyName System.Drawing
$raw = [IO.File]::ReadAllText((Resolve-Path $In), [Text.Encoding]::UTF8) -replace "`r", ''
$lines = New-Object System.Collections.Generic.List[string]
foreach ($l in $raw.TrimEnd("`n").Split("`n")) {
    $t = $l -replace "`t", '    '
    if ($t.Length -eq 0) { $lines.Add(''); continue }
    while ($t.Length -gt $MaxCols) { $lines.Add($t.Substring(0, $MaxCols)); $t = '  ' + $t.Substring($MaxCols) }
    $lines.Add($t)
}
$font = New-Object System.Drawing.Font('Consolas', $FontSize, [System.Drawing.FontStyle]::Regular, [System.Drawing.GraphicsUnit]::Pixel)
$bold = New-Object System.Drawing.Font('Segoe UI', 12, [System.Drawing.FontStyle]::Regular, [System.Drawing.GraphicsUnit]::Pixel)
$probe = New-Object System.Drawing.Bitmap 10, 10
$g0 = [System.Drawing.Graphics]::FromImage($probe)
$cw = $g0.MeasureString('MMMMMMMMMM', $font, 10000, [System.Drawing.StringFormat]::GenericTypographic).Width / 10
$g0.Dispose(); $probe.Dispose()
$maxLen = ($lines | Measure-Object -Property Length -Maximum).Maximum
if (-not $maxLen) { $maxLen = 20 }
$lh = [int]($FontSize * 1.35)
$pad = 14; $bar = 30
$w = [int]([Math]::Max(520, $maxLen * $cw + 2 * $pad))
$h = [int]($bar + 2 * $pad + $lines.Count * $lh)
$bmp = New-Object System.Drawing.Bitmap $w, $h
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::ClearTypeGridFit
$g.Clear([System.Drawing.Color]::FromArgb(12, 12, 12))
$g.FillRectangle((New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(242, 242, 242))), 0, 0, $w, $bar)
$g.DrawString($Title, $bold, [System.Drawing.Brushes]::Black, 10, 7)
$pen = New-Object System.Drawing.Pen ([System.Drawing.Color]::DimGray), 1
$x0 = $w - 26; $g.DrawLine($pen, $x0, 10, $x0 + 10, 20); $g.DrawLine($pen, $x0 + 10, 10, $x0, 20)
$x0 = $w - 66; $g.DrawRectangle($pen, $x0, 10, 10, 10)
$x0 = $w - 106; $g.DrawLine($pen, $x0, 15, $x0 + 10, 15)
$fg = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(204, 204, 204))
$cmd = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(249, 241, 165))
$red = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 110, 110))
$grn = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(120, 220, 120))
$fmt = [System.Drawing.StringFormat]::GenericTypographic
$y = $bar + $pad
foreach ($l in $lines) {
    $brush = $fg
    if ($l.StartsWith('> ') -or $l.StartsWith('PS ')) { $brush = $cmd }
    elseif ($Highlight -and $l -match $Highlight) { $brush = $red }
    elseif ($Good -and $l -match $Good) { $brush = $grn }
    $g.DrawString($l, $font, $brush, $pad, $y, $fmt)
    $y += $lh
}
$g.Dispose()
$bmp.Save($Out, [System.Drawing.Imaging.ImageFormat]::Png)
$bmp.Dispose()
Write-Host "$Out ${w}x${h}"
