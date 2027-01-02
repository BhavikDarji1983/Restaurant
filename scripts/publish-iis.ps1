param(
    [string]$OutputPath = "C:\inetpub\api-restaurantv1",
    [string]$Configuration = "Release",
    [switch]$NoBuild
)

$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
$projectPath = Join-Path $repoRoot "src\RestaurantOrdering.API\RestaurantOrdering.API.csproj"

New-Item -ItemType Directory -Force -Path $OutputPath | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $OutputPath "uploads") | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $OutputPath "logs") | Out-Null

$appOfflinePath = Join-Path $OutputPath "app_offline.htm"
$createdOffline = $false

try {
    # Signal IIS AspNetCoreModuleV2 to unload the app gracefully so DLLs are not locked.
    if (Test-Path (Join-Path $OutputPath "RestaurantOrdering.API.dll")) {
        Set-Content -Path $appOfflinePath -Value "<html><body>Updating API...</body></html>" -Encoding UTF8
        $createdOffline = $true
        Start-Sleep -Seconds 2
    }

    $publishArgs = @(
        "publish",
        $projectPath,
        "-c", $Configuration,
        "-o", $OutputPath,
        "-p:PublishToIisOnBuild=false"
    )
    if ($NoBuild) {
        $publishArgs += "--no-build"
    }

    & dotnet @publishArgs
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet publish failed with exit code $LASTEXITCODE."
    }

    Write-Host "Published RestaurantOrdering.API ($Configuration) to $OutputPath"
}
finally {
    if ($createdOffline -and (Test-Path $appOfflinePath)) {
        Remove-Item -Force $appOfflinePath -ErrorAction SilentlyContinue
    }
}
