#Requires -RunAsAdministrator
param(
    [string]$HostName = "www.api-restaurantv1.com",
    [string]$SiteName = "api-restaurantv1",
    [string]$SitePath = "C:\inetpub\api-restaurantv1",
    [string]$WebOrigin = "http://localhost:5173",
    [string]$EnvironmentName = "Development",
    [string]$ConnectionString = "",
    [string]$JwtSigningKey = ""
)

$ErrorActionPreference = "Stop"

$ancm64 = "C:\Program Files\IIS\Asp.Net Core Module\V2\aspnetcorev2.dll"
if (-not (Test-Path $ancm64)) {
    throw "Missing ASP.NET Core Module V2 ($ancm64). Install the .NET 8.0 Windows Hosting Bundle first."
}

# Resolve secrets from dotnet user-secrets when not passed explicitly
if ([string]::IsNullOrWhiteSpace($ConnectionString) -or [string]::IsNullOrWhiteSpace($JwtSigningKey)) {
    $secretsLines = & dotnet user-secrets --project "src\RestaurantOrdering.API" list
    foreach ($line in $secretsLines) {
        if ($line -match "^ConnectionStrings:DefaultConnection\s*=\s*(.+)$" -and [string]::IsNullOrWhiteSpace($ConnectionString)) {
            $ConnectionString = $Matches[1].Trim()
        }
        elseif ($line -match "^Jwt:SigningKey\s*=\s*(.+)$" -and [string]::IsNullOrWhiteSpace($JwtSigningKey)) {
            $JwtSigningKey = $Matches[1].Trim()
        }
    }
}

if ([string]::IsNullOrWhiteSpace($ConnectionString) -or [string]::IsNullOrWhiteSpace($JwtSigningKey)) {
    throw "Pass -ConnectionString and -JwtSigningKey, or set them via dotnet user-secrets first."
}

Write-Host "1. Enabling IIS WebSocket Protocol..."
Enable-WindowsOptionalFeature -Online -FeatureName IIS-WebSockets -NoRestart | Out-Null

Write-Host "2. Publishing API to $SitePath..."
& "$PSScriptRoot\publish-iis.ps1" -OutputPath $SitePath

Write-Host "3. Ensuring hosts entry for $HostName..."
$hostsPath = "$env:SystemRoot\System32\drivers\etc\hosts"
$hostsContent = Get-Content $hostsPath -Raw
if ($hostsContent -notmatch "(?m)^\s*127\.0\.0\.1\s+$([regex]::Escape($HostName))\s*$") {
    Add-Content -Path $hostsPath -Value "`r`n127.0.0.1 $HostName"
}

Write-Host "4. Creating & trusting local HTTPS certificate for $HostName..."
$cert = Get-ChildItem Cert:\LocalMachine\My |
    Where-Object { $_.Subject -eq "CN=$HostName" } |
    Sort-Object NotAfter -Descending |
    Select-Object -First 1

if (-not $cert) {
    $cert = New-SelfSignedCertificate `
        -DnsName $HostName `
        -CertStoreLocation "Cert:\LocalMachine\My" `
        -FriendlyName "RestaurantOrdering Local IIS ($HostName)"
}

$rootStore = New-Object System.Security.Cryptography.X509Certificates.X509Store("Root", "LocalMachine")
$rootStore.Open("ReadWrite")
$alreadyTrusted = $rootStore.Certificates | Where-Object { $_.Thumbprint -eq $cert.Thumbprint }
if (-not $alreadyTrusted) {
    $rootStore.Add($cert)
}
$rootStore.Close()

Write-Host "5. Configuring IIS App Pool & Website ($SiteName)..."
Import-Module WebAdministration

if (-not (Test-Path "IIS:\AppPools\$SiteName")) {
    New-WebAppPool -Name $SiteName | Out-Null
}
Set-ItemProperty "IIS:\AppPools\$SiteName" -Name managedRuntimeVersion -Value ""

icacls (Join-Path $SitePath "uploads") /grant "IIS AppPool\${SiteName}:(OI)(CI)M" /T | Out-Null
icacls (Join-Path $SitePath "logs") /grant "IIS AppPool\${SiteName}:(OI)(CI)M" /T | Out-Null

if (Test-Path "IIS:\Sites\$SiteName") {
    Remove-Website -Name $SiteName
}

New-Website -Name $SiteName `
    -PhysicalPath $SitePath `
    -ApplicationPool $SiteName `
    -HostHeader $HostName `
    -Port 443 `
    -Ssl `
    -SslFlags 1 | Out-Null

$binding = Get-WebBinding -Name $SiteName -Port 443 -HostHeader $HostName -Protocol "https"
$binding.AddSslCertificate($cert.Thumbprint, "My")

Write-Host "6. Writing IIS App Pool environment variables..."
$appCmd = "$env:SystemRoot\System32\inetsrv\appcmd.exe"
& $appCmd clear config -section:system.applicationHost/applicationPools "/[name='$SiteName'].environmentVariables" /commit:apphost | Out-Null

$envVars = @{
    "ASPNETCORE_ENVIRONMENT"              = $EnvironmentName
    "ConnectionStrings__DefaultConnection" = $ConnectionString
    "Jwt__SigningKey"                      = $JwtSigningKey
    "Cors__AllowedOrigins__0"              = $WebOrigin
    "Qr__WebScanBaseUrl"                   = $WebOrigin
}

foreach ($kvp in $envVars.GetEnumerator()) {
    & $appCmd set config -section:system.applicationHost/applicationPools `
        "/+[name='$SiteName'].environmentVariables.[name='$($kvp.Key)',value='$($kvp.Value)']" `
        /commit:apphost | Out-Null
}

Write-Host "7. Writing Web .env.local -> https://$HostName"
$webEnvLocal = Join-Path (Resolve-Path "$PSScriptRoot\..\src\RestaurantOrdering.Web") ".env.local"
Set-Content -Path $webEnvLocal -Value "VITE_API_BASE_URL=https://$HostName"

Start-WebAppPool -Name $SiteName -ErrorAction SilentlyContinue
Restart-WebAppPool -Name $SiteName -ErrorAction SilentlyContinue
Start-Website -Name $SiteName

Write-Host "Done! Verify: https://$HostName/health/ready"
