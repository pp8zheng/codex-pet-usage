param(
    [string]$Version = "0.1.1",
    [string]$Configuration = "Release"
)

$ErrorActionPreference = "Stop"
$repositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$artifactRoot = Join-Path $repositoryRoot "artifacts\release"
$publishDirectory = Join-Path $artifactRoot "publish"
$tagVersion = if ($Version.StartsWith("v")) { $Version } else { "v$Version" }
$zipName = "CodexPetUsage-$tagVersion-win-x64.zip"
$zipPath = Join-Path $artifactRoot $zipName
$checksumPath = Join-Path $artifactRoot "SHA256SUMS.txt"

if (Test-Path -LiteralPath $publishDirectory) {
    $resolvedPublish = (Resolve-Path -LiteralPath $publishDirectory).Path
    if (-not $resolvedPublish.StartsWith($artifactRoot, [StringComparison]::OrdinalIgnoreCase)) {
        throw "Refusing to clean publish directory outside the release artifact root."
    }

    Remove-Item -LiteralPath $resolvedPublish -Recurse -Force
}

New-Item -ItemType Directory -Force -Path $publishDirectory | Out-Null

dotnet publish (Join-Path $repositoryRoot "src\CodexPetUsage.App\CodexPetUsage.App.csproj") `
    -c $Configuration `
    -r win-x64 `
    --self-contained true `
    -p:NuGetAudit=false `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:DebugType=None `
    -p:DebugSymbols=false `
    -o $publishDirectory

if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed with exit code $LASTEXITCODE."
}

Copy-Item (Join-Path $repositoryRoot "README.txt") $publishDirectory -Force
Copy-Item (Join-Path $repositoryRoot "LICENSE") $publishDirectory -Force
Copy-Item (Join-Path $repositoryRoot "PRIVACY.md") $publishDirectory -Force

if (Test-Path -LiteralPath $zipPath) {
    Remove-Item -LiteralPath $zipPath -Force
}

Compress-Archive -Path (Join-Path $publishDirectory "*") -DestinationPath $zipPath
$hash = (Get-FileHash -LiteralPath $zipPath -Algorithm SHA256).Hash.ToLowerInvariant()
"$hash  $zipName" | Set-Content -LiteralPath $checksumPath -Encoding ascii

Write-Output $zipPath
Write-Output $checksumPath
