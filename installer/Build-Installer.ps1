[CmdletBinding()]
param(
    [string]$IsccPath,
    [ValidatePattern('^\d+\.\d+\.\d+$')]
    [string]$Version = '1.0.1'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$publishDir = Join-Path $root 'artifacts\publish\win-x64'
$outputDir = Join-Path $root 'artifacts\installer'

if (-not $IsccPath) {
    $compiler = Get-Command ISCC.exe -ErrorAction SilentlyContinue
    if ($compiler) {
        $IsccPath = $compiler.Source
    } else {
        $candidates = @(
            "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
            "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
            "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
        )
        $IsccPath = $candidates | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
    }
}
if (-not $IsccPath -or -not (Test-Path -LiteralPath $IsccPath)) {
    throw 'Install Inno Setup 6.3 or later, or pass -IsccPath with the full path to ISCC.exe.'
}

# Publish to a fresh staging directory so removed application files cannot enter an upgrade.
$stagingDir = Join-Path $root ("artifacts\staging-" + [guid]::NewGuid().ToString('N'))
try {
    & dotnet publish (Join-Path $root 'BrowserHistoryExplorer\BrowserHistoryExplorer.csproj') `
        --configuration Release --runtime win-x64 --self-contained true `
        "-p:Version=$Version" -p:PublishSingleFile=false -p:PublishTrimmed=false `
        --output $stagingDir --nologo
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet publish failed with exit code $LASTEXITCODE."
    }

    foreach ($file in 'BrowserHistoryExplorer.exe', 'coreclr.dll', 'PresentationFramework.dll', 'e_sqlite3.dll') {
        if (-not (Test-Path -LiteralPath (Join-Path $stagingDir $file))) {
            throw "Self-contained publish is missing required file: $file"
        }
    }

    $privatePaths = @($root, [Environment]::GetFolderPath('UserProfile')) |
        Where-Object { $_ } | ForEach-Object { $_; $_.Replace('\', '/') }
    foreach ($file in 'BrowserHistoryExplorer.exe', 'BrowserHistoryExplorer.dll', 'BrowserHistoryExplorer.pdb') {
        $path = Join-Path $stagingDir $file
        if (Test-Path -LiteralPath $path) {
            $bytes = [IO.File]::ReadAllBytes($path)
            foreach ($encoding in @([Text.Encoding]::UTF8, [Text.Encoding]::Unicode)) {
                $text = $encoding.GetString($bytes).Replace('\\', '\')
                foreach ($privatePath in $privatePaths) {
                    if ($text.IndexOf($privatePath, [StringComparison]::OrdinalIgnoreCase) -ge 0) {
                        throw "Published file $file contains a local source/user-profile path. Check the PathMap build configuration."
                    }
                }
            }
        }
    }

    New-Item -ItemType Directory -Force -Path $outputDir | Out-Null
    & $IsccPath /Q "/DPublishDir=$stagingDir" "/DAppVersion=$Version" `
        "/DInstallerOutputDir=$outputDir" (Join-Path $PSScriptRoot 'BrowserHistoryExplorer.iss')
    if ($LASTEXITCODE -ne 0) {
        throw "Inno Setup failed with exit code $LASTEXITCODE."
    }

    # Keep a versioned publish folder for inspecting exactly what went into the installer.
    $publishDir = Join-Path $publishDir ("$Version-" + [guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Force -Path (Split-Path $publishDir -Parent) | Out-Null
    Move-Item -LiteralPath $stagingDir -Destination $publishDir
    Write-Output "Installer: $(Join-Path $outputDir "BrowserHistoryExplorer-Setup-$Version-win-x64.exe")"
    Write-Output "Published files: $publishDir"
} finally {
    if (Test-Path -LiteralPath $stagingDir) {
        Remove-Item -LiteralPath $stagingDir -Recurse -Force
    }
}
