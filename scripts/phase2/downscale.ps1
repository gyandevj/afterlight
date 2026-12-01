param(
  [Parameter(Mandatory = $true)][string]$In,
  [Parameter(Mandatory = $true)][string]$Out,
  [int]$Width = 1280
)
Add-Type -AssemblyName System.Drawing
$inFull  = if ([IO.Path]::IsPathRooted($In))  { $In }  else { Join-Path $PWD.Path $In }
$outFull = if ([IO.Path]::IsPathRooted($Out)) { $Out } else { Join-Path $PWD.Path $Out }
$img = [System.Drawing.Image]::FromFile($inFull)
try {
  $h = [int][Math]::Round($img.Height * $Width / $img.Width)
  $bmp = New-Object System.Drawing.Bitmap $Width, $h
  $g = [System.Drawing.Graphics]::FromImage($bmp)
  $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
  $g.DrawImage($img, 0, 0, $Width, $h)
  $g.Dispose()
  $dir = Split-Path -Parent $outFull
  if ($dir -and -not (Test-Path -LiteralPath $dir)) { New-Item -ItemType Directory -Force -Path $dir | Out-Null }
  $bmp.Save($outFull, [System.Drawing.Imaging.ImageFormat]::Png)
  $bmp.Dispose()
  Write-Host ("wrote {0} ({1}x{2})" -f $Out, $Width, $h)
}
finally { $img.Dispose() }