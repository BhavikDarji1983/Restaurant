param(
    [Parameter(Mandatory = $true)]
    [string]$BackupFile,
    [string]$DbHost = "127.0.0.1",
    [int]$Port = 5432,
    [string]$Database = "restaurant_ordering",
    [string]$Username = "postgres"
)

$ErrorActionPreference = "Stop"
if (-not $env:PGPASSWORD) {
    throw "Set PGPASSWORD environment variable before running restore-postgres.ps1."
}
if (-not (Test-Path $BackupFile)) {
    throw "Backup file not found: $BackupFile"
}

$checksumFile = "${BackupFile}.sha256"
if (Test-Path $checksumFile) {
    $expected = (Get-Content $checksumFile -TotalCount 1).Split(" ")[0].Trim()
    $actual = (Get-FileHash -Path $BackupFile -Algorithm SHA256).Hash
    if ($expected.ToLowerInvariant() -ne $actual.ToLowerInvariant()) {
        throw "SHA-256 checksum mismatch for $BackupFile."
    }
}

& pg_restore -h $DbHost -p $Port -U $Username -d $Database --clean --if-exists --no-owner $BackupFile
if ($LASTEXITCODE -ne 0) {
    throw "pg_restore failed with exit code $LASTEXITCODE."
}

Write-Host "Database '$Database' restored cleanly from $BackupFile"
