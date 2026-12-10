param(
    [string]$DbHost = "127.0.0.1",
    [int]$Port = 5432,
    [string]$Database = "restaurant_ordering",
    [string]$Username = "postgres",
    [string]$OutputDir = "backups"
)

$ErrorActionPreference = "Stop"
if (-not $env:PGPASSWORD) {
    throw "Set PGPASSWORD environment variable before running backup-postgres.ps1."
}

New-Item -ItemType Directory -Force -Path $OutputDir | Out-Null
$timestamp = (Get-Date).ToUniversalTime().ToString("yyyyMMddTHHmmssZ")
$backupFile = Join-Path $OutputDir "${Database}_${timestamp}.dump"

& pg_dump -h $DbHost -p $Port -U $Username -Fc -f $backupFile $Database
if ($LASTEXITCODE -ne 0) {
    throw "pg_dump failed with exit code $LASTEXITCODE."
}

$hash = (Get-FileHash -Path $backupFile -Algorithm SHA256).Hash
Set-Content -Path "${backupFile}.sha256" -Value "$hash  $(Split-Path -Leaf $backupFile)"
Write-Host "Backup created: $backupFile (SHA256: $hash)"
