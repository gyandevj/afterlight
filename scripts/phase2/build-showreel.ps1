#Requires -Version 5.1
[CmdletBinding()]
param(
    [string]$ExePath = "",
    [string]$FfmpegPath = "",
    [switch]$ReuseRaw
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

$RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
Push-Location $RepoRoot

try {
    if ([string]::IsNullOrWhiteSpace($ExePath)) {
        $ExePath = Join-Path $RepoRoot "src\Afterlight.App\bin\x64\Release\net10.0-windows10.0.22621.0\Afterlight.exe"
    }
    if (-not (Test-Path $ExePath)) {
        throw "Afterlight.exe not found at $ExePath. Build Release first."
    }

    if ([string]::IsNullOrWhiteSpace($FfmpegPath)) {
        $cmd = Get-Command ffmpeg -ErrorAction SilentlyContinue
        if ($null -ne $cmd) {
            $FfmpegPath = $cmd.Source
        } else {
            $found = Get-ChildItem -Path "$env:LOCALAPPDATA\Microsoft\WinGet\Packages" -Filter "ffmpeg.exe" -Recurse -ErrorAction SilentlyContinue | Select-Object -First 1
            if ($null -eq $found) { throw "ffmpeg.exe not found." }
            $FfmpegPath = $found.FullName
        }
    }
    $FfprobePath = Join-Path (Split-Path $FfmpegPath -Parent) "ffprobe.exe"

    $ShowreelDir = Join-Path $RepoRoot "docs\showreel"
    $ScreenshotsDir = Join-Path $RepoRoot "docs\screenshots"
    New-Item -ItemType Directory -Path $ShowreelDir -Force | Out-Null
    New-Item -ItemType Directory -Path $ScreenshotsDir -Force | Out-Null

    $StageDir = Join-Path ([System.IO.Path]::GetTempPath()) "AfterlightShowreelStage"
    if (-not $ReuseRaw -and (Test-Path $StageDir)) { Remove-Item $StageDir -Recurse -Force }
    New-Item -ItemType Directory -Path $StageDir -Force | Out-Null

    function Invoke-Afterlight {
        param([string[]]$Arguments)
        $p = Start-Process -FilePath $ExePath -ArgumentList $Arguments -Wait -PassThru -NoNewWindow
        if ($p.ExitCode -ne 0) {
            throw "Afterlight.exe exited with $($p.ExitCode) for args: $($Arguments -join ' ')"
        }
    }

    function Invoke-Ffmpeg {
        param([string[]]$Arguments)
        & $FfmpegPath -y -hide_banner -loglevel error @Arguments
        if ($LASTEXITCODE -ne 0) {
            throw "ffmpeg exited with $LASTEXITCODE for args: $($Arguments -join ' ')"
        }
    }

    Add-Type -AssemblyName System.Drawing

    $FontDisplaySrc = Join-Path $RepoRoot "src\Afterlight.Rendering\Assets\Fonts\BebasNeue-Regular.ttf"
    $FontSansSrc = Join-Path $RepoRoot "src\Afterlight.Rendering\Assets\Fonts\SpaceGrotesk[wght].ttf"
    $pfc = New-Object System.Drawing.Text.PrivateFontCollection
    $pfc.AddFontFile($FontDisplaySrc)
    $pfc.AddFontFile($FontSansSrc)
    $dispFam = $pfc.Families | Where-Object { $_.Name -like "*Bebas*" } | Select-Object -First 1
    $sansFam = $pfc.Families | Where-Object { $_.Name -like "*Space*" } | Select-Object -First 1
    if ($null -eq $dispFam) { $dispFam = New-Object System.Drawing.FontFamily("Segoe UI") }
    if ($null -eq $sansFam) { $sansFam = New-Object System.Drawing.FontFamily("Segoe UI") }

    function New-RoundedRectPath([float]$x, [float]$y, [float]$w, [float]$h, [float]$r) {
        $path = New-Object System.Drawing.Drawing2D.GraphicsPath
        $d = $r * 2
        $path.AddArc($x, $y, $d, $d, 180, 90)
        $path.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
        $path.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
        $path.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
        $path.CloseFigure()
        return $path
    }

    function New-PillOverlayPng([string]$OutPath, [string]$Tag, [string]$Subtitle, [int]$px = 48, [int]$py = 972) {
        $bmp = New-Object System.Drawing.Bitmap(1920, 1080, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
        $g = [System.Drawing.Graphics]::FromImage($bmp)
        $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
        $g.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAliasGridFit
        $g.Clear([System.Drawing.Color]::Transparent)

        $fTag = New-Object System.Drawing.Font($sansFam, 20, [System.Drawing.FontStyle]::Bold, [System.Drawing.GraphicsUnit]::Pixel)
        $fSub = New-Object System.Drawing.Font($sansFam, 14, [System.Drawing.FontStyle]::Regular, [System.Drawing.GraphicsUnit]::Pixel)
        $szTag = $g.MeasureString($Tag, $fTag)
        $szSub = $g.MeasureString($Subtitle, $fSub)
        $pillW = [Math]::Max($szTag.Width, $szSub.Width) + 52
        $pillH = 62

        $path = New-RoundedRectPath $px $py $pillW $pillH 14
        $bg = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(205, 8, 10, 16))
        $pen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(80, 255, 255, 255), 1.5)
        $accent = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(245, 245, 158, 11))
        $g.FillPath($bg, $path)
        $g.DrawPath($pen, $path)
        $g.FillEllipse($accent, $px + 18, $py + 24, 10, 10)

        $fg = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(245, 248, 250, 252))
        $muted = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(205, 165, 180, 200))
        $g.DrawString($Tag, $fTag, $fg, $px + 38, $py + 10)
        $g.DrawString($Subtitle, $fSub, $muted, $px + 39, $py + 35)

        $bmp.Save($OutPath, [System.Drawing.Imaging.ImageFormat]::Png)
        $g.Dispose(); $bmp.Dispose()
    }

    function New-IntroWordmarkPng([string]$OutPath) {
        $bmp = New-Object System.Drawing.Bitmap(1920, 1080, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
        $g = [System.Drawing.Graphics]::FromImage($bmp)
        $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
        $g.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAliasGridFit
        $g.Clear([System.Drawing.Color]::Transparent)

        $fTitle = New-Object System.Drawing.Font($dispFam, 164, [System.Drawing.FontStyle]::Regular, [System.Drawing.GraphicsUnit]::Pixel)
        $fSub = New-Object System.Drawing.Font($sansFam, 24, [System.Drawing.FontStyle]::Regular, [System.Drawing.GraphicsUnit]::Pixel)
        $fMeta = New-Object System.Drawing.Font($sansFam, 16, [System.Drawing.FontStyle]::Bold, [System.Drawing.GraphicsUnit]::Pixel)

        $sf = New-Object System.Drawing.StringFormat
        $sf.Alignment = [System.Drawing.StringAlignment]::Center

        # Truly feathered radial glow behind title (fades cleanly to 0% alpha at outer edge)
        $glowPath = New-Object System.Drawing.Drawing2D.GraphicsPath
        $glowPath.AddEllipse(460, 290, 1000, 440)
        $pgb = New-Object System.Drawing.Drawing2D.PathGradientBrush($glowPath)
        $pgb.CenterColor = [System.Drawing.Color]::FromArgb(52, 245, 158, 11)
        $pgb.SurroundColors = @([System.Drawing.Color]::FromArgb(0, 245, 158, 11))
        $g.FillPath($pgb, $glowPath)
        $pgb.Dispose(); $glowPath.Dispose()

        $fg = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(250, 248, 250, 252))
        $muted = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(220, 203, 213, 225))
        $accent = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(240, 245, 158, 11))

        $g.DrawString("AFTERLIGHT", $fTitle, $fg, (New-Object System.Drawing.RectangleF(0, 410, 1920, 180)), $sf)
        $g.DrawString("AMBIENT PERIMETER LIGHT  &  KINETIC LYRICS", $fSub, $muted, (New-Object System.Drawing.RectangleF(0, 588, 1920, 50)), $sf)
        $g.DrawString("WINDOWS  ·  DIRECT2D / D3D11  ·  v0.2.0", $fMeta, $accent, (New-Object System.Drawing.RectangleF(0, 642, 1920, 40)), $sf)

        $bmp.Save($OutPath, [System.Drawing.Imaging.ImageFormat]::Png)
        $g.Dispose(); $bmp.Dispose()
    }

    function New-OutroOverlayPng([string]$OutPath) {
        $bmp = New-Object System.Drawing.Bitmap(1920, 1080, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
        $g = [System.Drawing.Graphics]::FromImage($bmp)
        $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
        $g.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAliasGridFit
        $g.Clear([System.Drawing.Color]::Transparent)

        $path = New-RoundedRectPath 44 36 470 62 14
        $bg = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(195, 9, 12, 18))
        $pen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(75, 255, 255, 255), 1.5)
        $accent = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(245, 245, 158, 11))
        $g.FillPath($bg, $path)
        $g.DrawPath($pen, $path)
        $g.FillEllipse($accent, 62, 60, 10, 10)

        $fTag = New-Object System.Drawing.Font($sansFam, 20, [System.Drawing.FontStyle]::Bold, [System.Drawing.GraphicsUnit]::Pixel)
        $fSub = New-Object System.Drawing.Font($sansFam, 14, [System.Drawing.FontStyle]::Regular, [System.Drawing.GraphicsUnit]::Pixel)
        $fg = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(245, 248, 250, 252))
        $muted = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(200, 148, 163, 184))
        $g.DrawString("ONE-CLICK FULLSCREEN  ·  AUTO-HIDE HUD", $fTag, $fg, 82, 46)
        $g.DrawString("F11 / Esc · 2.5s auto-hide · Zero-clutter Tray (~40 MB RAM)", $fSub, $muted, 83, 71)

        # Top-right v0.2.0 wordmark badge
        $rPath = New-RoundedRectPath 1590 36 286 62 14
        $g.FillPath($bg, $rPath)
        $g.DrawPath($pen, $rPath)
        $fEnd = New-Object System.Drawing.Font($dispFam, 32, [System.Drawing.FontStyle]::Regular, [System.Drawing.GraphicsUnit]::Pixel)
        $g.DrawString("AFTERLIGHT  v0.2.0", $fEnd, $fg, 1618, 49)

        $bmp.Save($OutPath, [System.Drawing.Imaging.ImageFormat]::Png)
        $g.Dispose(); $bmp.Dispose()
    }

    Write-Host "==> [1/5] Rendering 8 live 1080p60 showreel segments from Afterlight.exe..." -ForegroundColor Cyan

    $Segments = @(
        @{ Name = "seg0_light";         Args = @("--render-video", "--light-only", "--demo-v2", "--start", "42.5", "--duration", "5.0", "--fps", "60", "--size", "1920x1080"); Label = ""; Sub = ""; Duration = 5.0 },
        @{ Name = "seg1_constellation"; Args = @("--render-video", "--style", "constellation", "--demo-v2", "--start", "12.0", "--duration", "4.0", "--fps", "60", "--size", "1920x1080"); Label = "CONSTELLATION"; Sub = "S09 · Luminous Star Arcs & Multi-Tier Lyrics"; Duration = 4.0 },
        @{ Name = "seg2_thriller";      Args = @("--render-video", "--style", "action-crime-thriller", "--demo-v2", "--start", "43.5", "--duration", "5.0", "--fps", "60", "--size", "1920x1080"); Label = "ACTION CRIME THRILLER"; Sub = "S10 · Flagship Multi-Layer & Drop 1 Impact"; Duration = 5.0 },
        @{ Name = "seg3_fisheye";       Args = @("--render-video", "--style", "fisheye", "--demo-v2", "--start", "50.0", "--duration", "4.0", "--fps", "60", "--size", "1920x1080"); Label = "FISHEYE"; Sub = "S02 · Deep Cylindrical Perspective & Chromatic Rim"; Duration = 4.0 },
        @{ Name = "seg4_native";        Args = @("--render-video", "--style", "native-design", "--demo-v2", "--start", "24.0", "--duration", "4.0", "--fps", "60", "--size", "1920x1080"); Label = "NATIVE DESIGN"; Sub = "S11 · Depth-Layered Glass Cards & Map Pins"; Duration = 4.0 },
        @{ Name = "seg5_branches";      Args = @("--render-video", "--style", "branches", "--demo-v2", "--start", "64.0", "--duration", "4.0", "--fps", "60", "--size", "1920x1080"); Label = "BRANCHES · SAKURA"; Sub = "S07 · 6 Mystical Themes & Drifting Petals"; Duration = 4.0 },
        @{ Name = "seg6_visual";        Args = @("--render-video", "--style", "visual", "--demo-v2", "--start", "78.0", "--duration", "4.0", "--fps", "60", "--size", "1920x1080"); Label = "VISUAL"; Sub = "S03 · Expressive Typography & Fluent Emoji 3D"; Duration = 4.0 },
        @{ Name = "seg7_mixed";         Args = @("--render-video", "--style", "mixed", "--demo-v2", "--start", "99.0", "--duration", "5.0", "--fps", "60", "--size", "1920x1080"); Label = "MIXED · ADAPTIVE CHOREOGRAPHER"; Sub = "S13 · Dynamic 13-Style Switching & Drop 2 Override"; Duration = 5.0 }
    )

    foreach ($seg in $Segments) {
        $rawPath = Join-Path $StageDir "$($seg.Name)_raw.mp4"
        if ($ReuseRaw -and (Test-Path $rawPath)) {
            Write-Host "    Reusing existing $($seg.Name)..." -ForegroundColor DarkGray
            continue
        }
        Write-Host "    Rendering $($seg.Name)..." -ForegroundColor Gray
        Invoke-Afterlight ($seg.Args + @("--output", $rawPath))
    }

    Write-Host "==> [2/5] Compositing wordmark, glass badges, and Studio + Fullscreen walkthrough (35-45s)..." -ForegroundColor Cyan

    $OverlaysDir = Join-Path $StageDir "overlays"
    New-Item -ItemType Directory -Path $OverlaysDir -Force | Out-Null

    # 0-5s Intro: perimeter light orbit over pure black + crisp AFTERLIGHT wordmark fade
    $introPng = Join-Path $OverlaysDir "intro.png"
    New-IntroWordmarkPng $introPng
    $seg0Styled = Join-Path $StageDir "00_intro.mp4"
    $introFilter = "[0:v]fps=60,format=rgba[bg];" +
                   "[1:v]format=rgba,fade=t=in:st=0.25:d=0.6:alpha=1,fade=t=out:st=4.2:d=0.6:alpha=1[ov];" +
                   "[bg][ov]overlay=0:0,fade=t=in:st=0:d=0.35,fade=t=out:st=4.65:d=0.35,format=yuv420p[v]"
    Invoke-Ffmpeg @("-i", (Join-Path $StageDir "seg0_light_raw.mp4"), "-loop", "1", "-framerate", "60", "-i", $introPng, "-t", "5.0", "-filter_complex", $introFilter, "-map", "[v]", "-c:v", "libx264", "-preset", "medium", "-crf", "16", "-pix_fmt", "yuv420p", "-an", $seg0Styled)

    # 5-35s: 7 style cuts with crisp glass top-left pill
    $styledList = New-Object System.Collections.Generic.List[string]
    $styledList.Add($seg0Styled)

    for ($i = 1; $i -lt $Segments.Count; $i++) {
        $seg = $Segments[$i]
        $rawPath = Join-Path $StageDir "$($seg.Name)_raw.mp4"
        $outPath = Join-Path $StageDir ("{0:00}_{1}.mp4" -f $i, $seg.Name)
        $ovPng = Join-Path $OverlaysDir ("pill_{0:00}.png" -f $i)
        New-PillOverlayPng $ovPng $seg.Label $seg.Sub

        $dur = $seg.Duration
        $fadeOutStart = [Math]::Round($dur - 0.18, 2)
        $fc = "[0:v]fps=60,format=rgba[bg];" +
              "[1:v]format=rgba,fade=t=in:st=0.05:d=0.22:alpha=1,fade=t=out:st=${fadeOutStart}:d=0.18:alpha=1[ov];" +
              "[bg][ov]overlay=0:0,fade=t=in:st=0:d=0.16,fade=t=out:st=${fadeOutStart}:d=0.18,format=yuv420p[v]"
        Invoke-Ffmpeg @("-i", $rawPath, "-loop", "1", "-framerate", "60", "-i", $ovPng, "-t", "$dur", "-filter_complex", $fc, "-map", "[v]", "-c:v", "libx264", "-preset", "medium", "-crf", "16", "-pix_fmt", "yuv420p", "-an", $outPath)
        $styledList.Add($outPath)
    }

    # 35-45s (10.0s): Studio walkthrough (Style Rail 3.2s, Light Tab 3.2s, Fullscreen HUD entry 3.6s)
    $studioHero = Join-Path $ScreenshotsDir "studio-hero.png"
    $studioLight = Join-Path $ScreenshotsDir "studio-light-tab.png"
    $fullscreenHud = Join-Path $ScreenshotsDir "fullscreen-hud.png"

    $ovStudio1 = Join-Path $OverlaysDir "pill_studio1.png"
    New-PillOverlayPng $ovStudio1 "AFTERLIGHT STUDIO  ·  13 STYLES" "Lumn / Verci Dark Glass · 12 fps Round-Robin Previews" 96 14
    $seg8 = Join-Path $StageDir "08_studio_rail.mp4"
    $fc8 = "[0:v]scale=1728:972:force_original_aspect_ratio=decrease,pad=1920:1080:(ow-iw)/2:88:color=0x07080B,format=rgba[bg];" +
           "[1:v]format=rgba[ov];[bg][ov]overlay=0:0,fade=t=in:st=0:d=0.22,fade=t=out:st=2.95:d=0.25,format=yuv420p[v]"
    Invoke-Ffmpeg @("-loop", "1", "-framerate", "60", "-i", $studioHero, "-loop", "1", "-framerate", "60", "-i", $ovStudio1, "-t", "3.2", "-filter_complex", $fc8, "-map", "[v]", "-c:v", "libx264", "-preset", "medium", "-crf", "16", "-pix_fmt", "yuv420p", "-an", $seg8)
    $styledList.Add($seg8)

    $ovStudio2 = Join-Path $OverlaysDir "pill_studio2.png"
    New-PillOverlayPng $ovStudio2 "STUDIO INSPECTOR  ·  SDF PERIMETER LIGHT" "6 Tabs · Saved Looks JSON · Real-Time Drop Sensitivity" 96 14
    $seg9 = Join-Path $StageDir "09_studio_light.mp4"
    $fc9 = "[0:v]scale=1728:972:force_original_aspect_ratio=decrease,pad=1920:1080:(ow-iw)/2:88:color=0x07080B,format=rgba[bg];" +
           "[1:v]format=rgba[ov];[bg][ov]overlay=0:0,fade=t=in:st=0:d=0.22,fade=t=out:st=2.95:d=0.25,format=yuv420p[v]"
    Invoke-Ffmpeg @("-loop", "1", "-framerate", "60", "-i", $studioLight, "-loop", "1", "-framerate", "60", "-i", $ovStudio2, "-t", "3.2", "-filter_complex", $fc9, "-map", "[v]", "-c:v", "libx264", "-preset", "medium", "-crf", "16", "-pix_fmt", "yuv420p", "-an", $seg9)
    $styledList.Add($seg9)

    $ovOutro = Join-Path $OverlaysDir "pill_outro.png"
    New-OutroOverlayPng $ovOutro
    $seg10 = Join-Path $StageDir "10_fullscreen_outro.mp4"
    $fc10 = "[0:v]scale=1920:1080:force_original_aspect_ratio=decrease,pad=1920:1080:(ow-iw)/2:(oh-ih)/2:color=0x050608,format=rgba[bg];" +
            "[1:v]format=rgba[ov];[bg][ov]overlay=0:0,fade=t=in:st=0:d=0.22,fade=t=out:st=3.1:d=0.5,format=yuv420p[v]"
    Invoke-Ffmpeg @("-loop", "1", "-framerate", "60", "-i", $fullscreenHud, "-loop", "1", "-framerate", "60", "-i", $ovOutro, "-t", "3.6", "-filter_complex", $fc10, "-map", "[v]", "-c:v", "libx264", "-preset", "medium", "-crf", "16", "-pix_fmt", "yuv420p", "-an", $seg10)
    $styledList.Add($seg10)

    # Concatenate into final 45.0s 1080p60 showreel
    $concatTxt = Join-Path $StageDir "concat.txt"
    $concatLines = $styledList | ForEach-Object { "file '$($_ -replace '\\', '/')'" }
    $concatLines | Set-Content -Path $concatTxt -Encoding ASCII

    $ShowreelPath = Join-Path $ShowreelDir "afterlight-showreel.mp4"
    Write-Host "==> [3/5] Assembling 45s 1080p60 showreel: $ShowreelPath" -ForegroundColor Cyan
    Invoke-Ffmpeg @("-f", "concat", "-safe", "0", "-i", $concatTxt, "-c:v", "libx264", "-preset", "slow", "-crf", "18", "-pix_fmt", "yuv420p", "-movflags", "+faststart", "-an", $ShowreelPath)

    # Extract 6 verification frames from the showreel for visual inspection
    $VerifyDir = Join-Path $StageDir "verify"
    New-Item -ItemType Directory -Path $VerifyDir -Force | Out-Null
    foreach ($ts in @("2.5", "7.0", "11.5", "23.0", "33.0", "40.0")) {
        $vPng = Join-Path $VerifyDir "showreel_${ts}s.png"
        Invoke-Ffmpeg @("-ss", $ts, "-i", $ShowreelPath, "-frames:v", "1", "-vf", "scale=1280:-1", $vPng)
    }

    Write-Host "==> [4/5] Building 3 compact 720p60 README Release clips..." -ForegroundColor Cyan
    $clip1 = Join-Path $ShowreelDir "clip-action-crime-thriller-drop.mp4"
    Invoke-Ffmpeg @("-i", (Join-Path $StageDir "seg2_thriller_raw.mp4"), "-vf", "scale=1280:720:flags=lanczos,fps=60", "-c:v", "libx264", "-preset", "slow", "-crf", "22", "-pix_fmt", "yuv420p", "-movflags", "+faststart", "-an", $clip1)

    $clip2 = Join-Path $ShowreelDir "clip-mixed-choreographer.mp4"
    Invoke-Ffmpeg @("-i", (Join-Path $StageDir "seg7_mixed_raw.mp4"), "-vf", "scale=1280:720:flags=lanczos,fps=60", "-c:v", "libx264", "-preset", "slow", "-crf", "22", "-pix_fmt", "yuv420p", "-movflags", "+faststart", "-an", $clip2)

    $clip3Concat = Join-Path $StageDir "clip3_concat.txt"
    $c3a = Join-Path $StageDir "c3a.mp4"
    $c3b = Join-Path $StageDir "c3b.mp4"
    $c3c = Join-Path $StageDir "c3c.mp4"
    Invoke-Ffmpeg @("-i", $seg0Styled, "-ss", "1.5", "-t", "2.0", "-vf", "scale=1280:720:flags=lanczos,fps=60", "-c:v", "libx264", "-preset", "medium", "-crf", "21", "-pix_fmt", "yuv420p", "-an", $c3a)
    Invoke-Ffmpeg @("-i", $seg8, "-t", "2.0", "-vf", "scale=1280:720:flags=lanczos,fps=60", "-c:v", "libx264", "-preset", "medium", "-crf", "21", "-pix_fmt", "yuv420p", "-an", $c3b)
    Invoke-Ffmpeg @("-i", $seg9, "-t", "2.0", "-vf", "scale=1280:720:flags=lanczos,fps=60", "-c:v", "libx264", "-preset", "medium", "-crf", "21", "-pix_fmt", "yuv420p", "-an", $c3c)
    @("file '$($c3a -replace '\\','/')'", "file '$($c3b -replace '\\','/')'", "file '$($c3c -replace '\\','/')'") | Set-Content -Path $clip3Concat -Encoding ASCII
    $clip3 = Join-Path $ShowreelDir "clip-perimeter-light-and-studio.mp4"
    Invoke-Ffmpeg @("-f", "concat", "-safe", "0", "-i", $clip3Concat, "-c:v", "libx264", "-preset", "slow", "-crf", "22", "-pix_fmt", "yuv420p", "-movflags", "+faststart", "-an", $clip3)

    Write-Host "==> [5/5] Rendering 13-style gallery grid & 1280x640 GitHub Social Preview..." -ForegroundColor Cyan

    $GalleryStyles = @(
        @{ Id = "ship";                  Name = "S01  Ship";                  Time = "45.2" },
        @{ Id = "fisheye";               Name = "S02  Fisheye";               Time = "52.0" },
        @{ Id = "visual";                Name = "S03  Visual";                Time = "66.0" },
        @{ Id = "fisheye-visual";        Name = "S04  Fisheye Visual";        Time = "52.0" },
        @{ Id = "codestyle";             Name = "S05  Codestyle";             Time = "26.0" },
        @{ Id = "codestyle-visual";      Name = "S06  Codestyle Visual";      Time = "66.0" },
        @{ Id = "branches";              Name = "S07  Branches (Sakura)";     Time = "66.0" },
        @{ Id = "web";                   Name = "S08  Web";                   Time = "38.0" },
        @{ Id = "constellation";         Name = "S09  Constellation";         Time = "14.0" },
        @{ Id = "action-crime-thriller"; Name = "S10  Action Crime Thriller"; Time = "45.2" },
        @{ Id = "native-design";         Name = "S11  Native Design";         Time = "26.0" },
        @{ Id = "native-design-money";   Name = "S12  Native Design Money";   Time = "45.2" },
        @{ Id = "mixed";                 Name = "S13  Mixed (Adaptive)";      Time = "101.2" }
    )

    $TilesDir = Join-Path $StageDir "tiles"
    New-Item -ItemType Directory -Path $TilesDir -Force | Out-Null

    foreach ($st in $GalleryStyles) {
        $tileOut = Join-Path $TilesDir "$($st.Id).png"
        Invoke-Afterlight @("--render-frame", "--style", $st.Id, "--demo-v2", "--time", $st.Time, "--size", "640x360", "--output", $tileOut)
    }

    # --- 13-Style Gallery Grid (1920 x 1340) ---
    $gridW = 1920
    $gridH = 1340
    $gridBmp = New-Object System.Drawing.Bitmap($gridW, $gridH)
    $g = [System.Drawing.Graphics]::FromImage($gridBmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAliasGridFit

    $bgRect = New-Object System.Drawing.Rectangle(0, 0, $gridW, $gridH)
    $bgBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush($bgRect, [System.Drawing.Color]::FromArgb(255, 8, 10, 15), [System.Drawing.Color]::FromArgb(255, 13, 16, 24), 90.0)
    $g.FillRectangle($bgBrush, $bgRect)

    $titleFont = New-Object System.Drawing.Font($dispFam, 44, [System.Drawing.FontStyle]::Regular, [System.Drawing.GraphicsUnit]::Pixel)
    $subFont = New-Object System.Drawing.Font($sansFam, 16, [System.Drawing.FontStyle]::Regular, [System.Drawing.GraphicsUnit]::Pixel)
    $labelFont = New-Object System.Drawing.Font($sansFam, 15, [System.Drawing.FontStyle]::Bold, [System.Drawing.GraphicsUnit]::Pixel)

    $whiteBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(245, 248, 250, 252))
    $mutedBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(190, 148, 163, 184))
    $badgeBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(195, 8, 10, 16))
    $borderPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(60, 255, 255, 255), 1.5)

    $g.DrawString("AFTERLIGHT  ·  13 CANONICAL LYRIC STYLES", $titleFont, $whiteBrush, 44, 24)
    $g.DrawString("Direct2D / DirectWrite / D3D11 HLSL SDF Perimeter Light  ·  Demo Fixture v2 Live CLI Renders  ·  v0.2.0", $subFont, $mutedBrush, 46, 76)

    $padX = 44
    $gap = 18
    $tileW = [int](($gridW - 2 * $padX - 3 * $gap) / 4)
    $tileH = [int]([Math]::Round($tileW * 9.0 / 16.0))
    $startY = 114

    for ($idx = 0; $idx -lt 12; $idx++) {
        $col = $idx % 4
        $row = [int][Math]::Floor($idx / 4)
        $x = $padX + $col * ($tileW + $gap)
        $y = $startY + $row * ($tileH + $gap)

        $tilePath = Join-Path $TilesDir "$($GalleryStyles[$idx].Id).png"
        $img = [System.Drawing.Image]::FromFile($tilePath)
        $g.DrawImage($img, $x, $y, $tileW, $tileH)
        $img.Dispose()

        $g.DrawRectangle($borderPen, $x, $y, $tileW, $tileH)
        $g.FillRectangle($badgeBrush, $x + 1, $y + $tileH - 32, $tileW - 2, 31)
        $g.DrawString($GalleryStyles[$idx].Name, $labelFont, $whiteBrush, $x + 12, $y + $tileH - 25)
    }

    $s13H = 380
    $s13W = [int]([Math]::Round($s13H * 16.0 / 9.0)) # exact 16:9 (676x380) — zero horizontal stretch
    $s13X = [int](($gridW - $s13W) / 2)
    $s13Y = $startY + 3 * ($tileH + $gap) + 8
    $s13HeroPath = Join-Path $ScreenshotsDir "hero-mixed-drop.png"
    $s13Img = [System.Drawing.Image]::FromFile($s13HeroPath)
    $g.DrawImage($s13Img, $s13X, $s13Y, $s13W, $s13H)
    $s13Img.Dispose()
    $accentPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(170, 245, 158, 11), 2.0)
    $g.DrawRectangle($accentPen, $s13X, $s13Y, $s13W, $s13H)
    $g.FillRectangle($badgeBrush, $s13X + 1, $s13Y + $s13H - 38, $s13W - 2, 37)
    $g.DrawString("S13  Mixed  —  Adaptive Multi-Style Choreographer (All 13 Styles + Drop Overrides)", $labelFont, $whiteBrush, $s13X + 14, $s13Y + $s13H - 29)

    $galleryOut = Join-Path $ScreenshotsDir "style-gallery-grid.png"
    $gridBmp.Save($galleryOut, [System.Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose(); $gridBmp.Dispose()

    # --- 1280 x 640 GitHub Social Preview PNG ---
    $socW = 1280
    $socH = 640
    $socBmp = New-Object System.Drawing.Bitmap($socW, $socH)
    $sg = [System.Drawing.Graphics]::FromImage($socBmp)
    $sg.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
    $sg.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $sg.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAliasGridFit

    $thrillerHero = [System.Drawing.Image]::FromFile((Join-Path $ScreenshotsDir "hero-action-crime-thriller.png"))
    $sg.DrawImage($thrillerHero, 140, -40, 1280, 720)
    $thrillerHero.Dispose()

    # Deep dark scrim over left text column (0..760px) fading gently into the dramatic right K5 backdrop
    $scrimRect = New-Object System.Drawing.Rectangle(0, 0, $socW, $socH)
    $scrimBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        (New-Object System.Drawing.Point(0, 0)),
        (New-Object System.Drawing.Point(1280, 0)),
        [System.Drawing.Color]::FromArgb(255, 7, 9, 14),
        [System.Drawing.Color]::FromArgb(85, 7, 9, 14))
    $cb = New-Object System.Drawing.Drawing2D.ColorBlend
    $cb.Positions = @(0.0, 0.50, 0.72, 1.0)
    $cb.Colors = @(
        [System.Drawing.Color]::FromArgb(252, 7, 9, 14),
        [System.Drawing.Color]::FromArgb(238, 7, 9, 14),
        [System.Drawing.Color]::FromArgb(145, 7, 9, 14),
        [System.Drawing.Color]::FromArgb(70, 7, 9, 14)
    )
    $scrimBrush.InterpolationColors = $cb
    $sg.FillRectangle($scrimBrush, $scrimRect)

    $studioImg = [System.Drawing.Image]::FromFile($studioHero)
    $insetW = 540
    $insetH = 304
    $insetX = 690
    $insetY = 168
    $shadowBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(165, 0, 0, 0))
    $sg.FillRectangle($shadowBrush, $insetX + 10, $insetY + 14, $insetW, $insetH)
    $sg.DrawImage($studioImg, $insetX, $insetY, $insetW, $insetH)
    $studioImg.Dispose()
    $glassBorder = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(130, 255, 255, 255), 2.0)
    $sg.DrawRectangle($glassBorder, $insetX, $insetY, $insetW, $insetH)

    $socTitleFont = New-Object System.Drawing.Font($dispFam, 96, [System.Drawing.FontStyle]::Regular, [System.Drawing.GraphicsUnit]::Pixel)
    $socSubFont = New-Object System.Drawing.Font($sansFam, 22, [System.Drawing.FontStyle]::Bold, [System.Drawing.GraphicsUnit]::Pixel)
    $socBodyFont = New-Object System.Drawing.Font($sansFam, 17, [System.Drawing.FontStyle]::Regular, [System.Drawing.GraphicsUnit]::Pixel)
    $socPillFont = New-Object System.Drawing.Font($sansFam, 14, [System.Drawing.FontStyle]::Bold, [System.Drawing.GraphicsUnit]::Pixel)

    $pillBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(235, 245, 158, 11))
    $darkBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 10, 12, 18))
    $socBodyBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(235, 226, 232, 240))
    $sg.FillRectangle($pillBrush, 68, 126, 224, 32)
    $sg.DrawString("WINDOWS  ·  RELEASE v0.2.0", $socPillFont, $darkBrush, 80, 133)

    $sg.DrawString("AFTERLIGHT", $socTitleFont, $whiteBrush, 62, 170)
    $sg.DrawString("Ambient Perimeter Light & Kinetic Lyrics", $socSubFont, $whiteBrush, 68, 286)
    $sg.DrawString("13 curated Direct2D/D3D11 lyric styles  ·  HLSL SDF orbiting glow`nReal-time WASAPI drop detection  ·  Lumn/Verci dark-glass Studio`nZero-clutter tray mode (~40 MB RAM)  ·  One-click Fullscreen HUD", $socBodyFont, $socBodyBrush, 68, 336)

    $topGlow = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        (New-Object System.Drawing.Point(0, 0)),
        (New-Object System.Drawing.Point($socW, 0)),
        [System.Drawing.Color]::FromArgb(220, 245, 158, 11),
        [System.Drawing.Color]::FromArgb(220, 56, 189, 248))
    $sg.FillRectangle($topGlow, 0, 0, $socW, 4)
    $sg.FillRectangle($topGlow, 0, $socH - 4, $socW, 4)

    $socialOut = Join-Path $ScreenshotsDir "social-preview.png"
    $socBmp.Save($socialOut, [System.Drawing.Imaging.ImageFormat]::Png)
    $sg.Dispose(); $socBmp.Dispose()

    Write-Host "==> Showcase Asset Summary:" -ForegroundColor Green
    & $FfprobePath -v error -select_streams v:0 -show_entries stream=width,height,r_frame_rate,nb_frames,duration -of default=noprint_wrappers=1 $ShowreelPath
    Get-ChildItem $ShowreelDir -Filter "*.mp4" | Select-Object Name, @{N="SizeMB";E={[Math]::Round($_.Length/1MB,2)}} | Format-Table -AutoSize
    Get-Item $galleryOut, $socialOut | Select-Object Name, @{N="SizeKB";E={[Math]::Round($_.Length/1KB,1)}} | Format-Table -AutoSize
}
finally {
    Pop-Location
}
