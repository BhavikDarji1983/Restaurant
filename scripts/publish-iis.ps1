param(
    [string]$OutputPath = "C:\inetpub\api-restaurantv1",
    [string]$Configuration = "Release"
)

$ErrorActionPreference = "Stop"

New-Item -ItemType Directory -Force -Path $OutputPath | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $OutputPath "uploads") | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $OutputPath "logs") | Out-Null

dotnet publish "src\RestaurantOrdering.API\RestaurantOrdering.API.csproj" `
    -c $Configuration `
    -o $OutputPath

if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed with exit code $LASTEXITCODE."
}

Write-Host "Published RestaurantOrdering.API to $OutputPath"
