#Requires -Version 5.1
[CmdletBinding()]
param(
    [string]$Configuration = "Release",
    [string]$Runtime = "win-x64",
    [switch]$SkipTests
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

$RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
Push-Location $RepoRoot

try {
    $DotnetExe = Join-Path $env:USERPROFILE ".dotnet\dotnet.exe"
    if (-not (Test-Path $DotnetExe)) {
        $DotnetCmd = Get-Command dotnet -ErrorAction SilentlyContinue
        if ($null -eq $DotnetCmd) {
            throw ".NET 10 SDK not found in ~/.dotnet or PATH."
        }
        $DotnetExe = $DotnetCmd.Source
    }

    Write-Host "==> Using .NET SDK: $DotnetExe ($(& $DotnetExe --version))" -ForegroundColor Cyan

    # 1. Restore & build full Afterlight.sln in Release
    Write-Host "==> Restoring & compiling Afterlight.sln ($Configuration)..." -ForegroundColor Cyan
    & $DotnetExe build "Afterlight.sln" -c $Configuration --nologo -v minimal
    if ($LASTEXITCODE -ne 0) {
        throw "Solution Release build failed."
    }

    # 2. Run all 4 xUnit verification suites (Display, Media, Scenes, Integration)
    if (-not $SkipTests) {
        $TestProjects = @(
            "tests\Afterlight.Display.Tests\Afterlight.Display.Tests.csproj",
            "tests\Afterlight.Media.Tests\Afterlight.Media.Tests.csproj",
            "tests\Afterlight.Scenes.Tests\Afterlight.Scenes.Tests.csproj",
            "tests\Afterlight.Integration.Tests\Afterlight.Integration.Tests.csproj"
        )
        foreach ($RelProj in $TestProjects) {
            $FullProj = Join-Path $RepoRoot $RelProj
            Write-Host "==> Running xUnit suite: $RelProj" -ForegroundColor Cyan
            & $DotnetExe test $FullProj -c $Configuration -p:Platform=x64 --no-build --nologo -v minimal
            if ($LASTEXITCODE -ne 0) {
                throw "Test suite failed: $RelProj"
            }
        }
    }

    # 3. Prepare clean dist staging directories
    $DistDir = Join-Path $RepoRoot "dist"
    $StagingParent = Join-Path $DistDir "staging"
    $PortableFolder = Join-Path $StagingParent "Afterlight"
    $PortableZipPath = Join-Path $DistDir "Afterlight-Portable-$Runtime.zip"
    $SetupExePath = Join-Path $DistDir "Afterlight-Setup-$Runtime.exe"
    $DepManifestPath = Join-Path $DistDir "DEPENDENCY_HASHES.txt"
    $ChecksumsPath = Join-Path $DistDir "SHA256SUMS.txt"

    if (Test-Path $DistDir) {
        Remove-Item $DistDir -Recurse -Force
    }
    New-Item -ItemType Directory -Path $PortableFolder -Force | Out-Null

    # 4. Publish self-contained x64 Afterlight.exe + native runtime DLLs
    Write-Host "==> Publishing self-contained Afterlight.exe ($Configuration / $Runtime)..." -ForegroundColor Cyan
    & $DotnetExe publish "src\Afterlight.App\Afterlight.App.csproj" `
        -c $Configuration `
        -r $Runtime `
        --self-contained true `
        -p:PublishSingleFile=false `
        -p:DebugType=none `
        -p:DebugSymbols=false `
        -o $PortableFolder `
        --nologo -v minimal

    if ($LASTEXITCODE -ne 0) {
        throw "dotnet publish Afterlight.App failed."
    }

    # Strip any residual .pdb or .xml documentation artifacts and include README.md + THIRD_PARTY_NOTICES.md
    Get-ChildItem -Path $PortableFolder -Include *.pdb, *.xml -Recurse -ErrorAction SilentlyContinue | Remove-Item -Force
    Copy-Item (Join-Path $RepoRoot "README.md") (Join-Path $PortableFolder "README.md") -Force
    Copy-Item (Join-Path $RepoRoot "THIRD_PARTY_NOTICES.md") (Join-Path $PortableFolder "THIRD_PARTY_NOTICES.md") -Force

    $ShippedExe = Join-Path $PortableFolder "Afterlight.exe"
    if (-not (Test-Path $ShippedExe)) {
        throw "Expected shipped executable not found at $ShippedExe"
    }

    # 5. Strict Shareable Portable ZIP Hygiene Gate: zero user state, monitor layouts, caches, PDBs, or reference media!
    $ForbiddenPatterns = @("settings.json", "*.pdb", "*.bak", "*.tmp", "*.cache", "*.user", "*.mp4", "*lumn*", "*verci*", "*snapgram*")
    foreach ($Pattern in $ForbiddenPatterns) {
        $Leaked = Get-ChildItem -Path $PortableFolder -Filter $Pattern -Recurse -ErrorAction SilentlyContinue
        if ($Leaked) {
            throw "Portable hygiene check failed — forbidden file(s) found in staging folder: $($Leaked.FullName -join ', ')"
        }
    }
    if (Test-Path (Join-Path $PortableFolder "cache")) {
        throw "Portable hygiene check failed — user cache directory found inside staging folder."
    }

    # 6. Create Afterlight-Portable-win-x64.zip (wrapping clean Afterlight/ root or flat files cleanly)
    Write-Host "==> Packaging portable archive: $PortableZipPath" -ForegroundColor Cyan
    Compress-Archive -Path (Join-Path $PortableFolder "*") -DestinationPath $PortableZipPath -CompressionLevel Optimal -Force

    # 7. Publish per-user installer EXE embedding Afterlight-Portable-win-x64.zip
    Write-Host "==> Building per-user Setup EXE: $SetupExePath" -ForegroundColor Cyan
    $InstallerStage = Join-Path $StagingParent "Installer"
    & $DotnetExe publish "src\Afterlight.Installer\Afterlight.Installer.csproj" `
        -c $Configuration `
        -r $Runtime `
        --self-contained true `
        -p:PublishSingleFile=true `
        -p:IncludeNativeLibrariesForSelfExtract=true `
        -p:DebugType=none `
        -p:DebugSymbols=false `
        -p:PayloadZipPath="$PortableZipPath" `
        -o $InstallerStage `
        --nologo -v minimal

    if ($LASTEXITCODE -ne 0) {
        throw "dotnet publish Afterlight.Installer failed."
    }

    Copy-Item (Join-Path $InstallerStage "Afterlight-Setup-win-x64.exe") $SetupExePath -Force

    # 8. Extract NuGet dependency SHA-512 hashes from project.assets.json into dist/DEPENDENCY_HASHES.txt
    $AssetsPath = Join-Path $RepoRoot "src\Afterlight.App\obj\project.assets.json"
    if (Test-Path $AssetsPath) {
        $AssetsJson = Get-Content $AssetsPath -Raw | ConvertFrom-Json
        $DepLines = New-Object System.Collections.Generic.List[string]
        $DepLines.Add("# Afterlight NuGet Package Lock / SHA-512 Integrity Manifest")
        foreach ($Prop in $AssetsJson.libraries.PSObject.Properties) {
            $Lib = $Prop.Value
            if ($Lib.type -eq "package" -and $null -ne $Lib.sha512) {
                $DepLines.Add("$($Prop.Name)  sha512:$($Lib.sha512)")
            }
        }
        $DepLines | Sort-Object | Set-Content -Path $DepManifestPath -Encoding UTF8
    }

    # Remove temporary staging folder before clean-room extraction smoke check
    Remove-Item $StagingParent -Recurse -Force

    # 9. Clean-room friend-machine smoke verification: extract Afterlight-Portable-win-x64.zip into a fresh temp folder
    #    with a fresh temp LOCALAPPDATA and run both --render-frame AND --smoke-launch!
    $CleanRoomRoot = Join-Path ([System.IO.Path]::GetTempPath()) "AfterlightCleanRoom_$([Guid]::NewGuid().ToString('N'))"
    $ExtractedAppDir = Join-Path $CleanRoomRoot "ExtractedApp"
    $IsolatedLocalAppData = Join-Path $CleanRoomRoot "LocalAppData"
    $SmokeFramePng = Join-Path $CleanRoomRoot "smoke_constellation.png"
    $SmokeStudioPng = Join-Path $CleanRoomRoot "smoke_studio.png"

    New-Item -ItemType Directory -Path $ExtractedAppDir -Force | Out-Null
    New-Item -ItemType Directory -Path $IsolatedLocalAppData -Force | Out-Null

    try {
        Write-Host "==> Extracting portable ZIP into clean-room temp directory & smoke-launching Afterlight.exe..." -ForegroundColor Cyan
        Expand-Archive -Path $PortableZipPath -DestinationPath $ExtractedAppDir -Force
        $ExtractedExe = Join-Path $ExtractedAppDir "Afterlight.exe"
        if (-not (Test-Path $ExtractedExe)) {
            throw "Extracted portable ZIP did not contain Afterlight.exe at root."
        }

        $PrevLocalAppData = $env:LOCALAPPDATA
        try {
            $env:LOCALAPPDATA = $IsolatedLocalAppData

            # 9a. Deterministic GPU frame capture smoke check
            $RenderOut = & $ExtractedExe --render-frame --style constellation --demo --time 5.9 --size 1280x720 --output $SmokeFramePng | Out-String
            Write-Host "    $($RenderOut.Trim())"
            if ($LASTEXITCODE -ne 0 -or -not (Test-Path $SmokeFramePng)) {
                throw "Clean-room --render-frame failed (ExitCode=$LASTEXITCODE)."
            }

            # 9b. Full interactive WPF Studio + DirectComposition StageHost smoke launch
            $ProfileSubDir = Join-Path $IsolatedLocalAppData "Afterlight"
            $LaunchOut = & $ExtractedExe --smoke-launch --profile-dir $ProfileSubDir --duration 0.9 --screenshot $SmokeStudioPng | Out-String
            Write-Host "    $($LaunchOut.Trim())"
            if ($LASTEXITCODE -ne 0 -or -not (Test-Path $SmokeStudioPng)) {
                throw "Clean-room --smoke-launch failed (ExitCode=$LASTEXITCODE)."
            }

            if (-not (Test-Path (Join-Path $ProfileSubDir "settings.json"))) {
                throw "Expected per-user settings.json was not written under isolated LOCALAPPDATA!"
            }
        }
        finally {
            $env:LOCALAPPDATA = $PrevLocalAppData
        }

        # Verify extracted binary folder stayed 100% clean (zero settings.json or cache inside app folder!)
        if ((Test-Path (Join-Path $ExtractedAppDir "settings.json")) -or (Test-Path (Join-Path $ExtractedAppDir "cache"))) {
            throw "Afterlight.exe polluted its extracted binary directory instead of writing strictly to %LOCALAPPDATA%!"
        }
    }
    finally {
        Remove-Item $CleanRoomRoot -Recurse -Force -ErrorAction SilentlyContinue
    }

    # 10. Write SHA-256 checksums for all shipped artifacts in dist/
    $ChecksumLines = @()
    foreach ($FileItem in Get-ChildItem -Path $DistDir -File | Where-Object { $_.Name -ne "SHA256SUMS.txt" } | Sort-Object Name) {
        $Hash = (Get-FileHash -Path $FileItem.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
        $ChecksumLines += "$Hash  $($FileItem.Name)"
    }
    $ChecksumLines | Set-Content -Path $ChecksumsPath -Encoding UTF8

    Write-Host "==> Release build & clean-room verification succeeded 100%!" -ForegroundColor Green
    Write-Host "    Portable ZIP      : $PortableZipPath"
    Write-Host "    Per-User Setup EXE: $SetupExePath"
    Write-Host "    Dependency Hashes : $DepManifestPath"
    Write-Host "    SHA256SUMS        : $ChecksumsPath"
}
finally {
    Pop-Location
}
