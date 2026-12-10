# Local IIS Hosting Guide (`https://www.api-restaurantv1.com`)

## Quick Automated Setup (Run as Administrator)
Once the **.NET 8.0 Windows Hosting Bundle** is installed, you can run the automated setup script from an **elevated Administrator PowerShell** at the repository root:
```powershell
Set-ExecutionPolicy -Scope Process Bypass
.\scripts\setup-iis-local.ps1
```
It reads `ConnectionStrings:DefaultConnection` and `Jwt:SigningKey` from your existing `dotnet user-secrets` (or accepts `-ConnectionString` / `-JwtSigningKey` parameters), publishes to `C:\inetpub\api-restaurantv1`, sets the `hosts` entry, creates and trusts a self-signed certificate for `www.api-restaurantv1.com`, configures the IIS site + App Pool environment variables + NTFS permissions, and writes `src\RestaurantOrdering.Web\.env.local`.

## Prerequisites (Run as Administrator)
1. **Install .NET 8.0 Hosting Bundle** (provides `aspnetcorev2.dll` for IIS):
   - Download **ASP.NET Core Runtime 8.0.x — Windows Hosting Bundle** from Microsoft (`https://dotnet.microsoft.com/en-us/download/dotnet/8.0`) and install it.
   - Verify `C:\Program Files\IIS\Asp.Net Core Module\V2\aspnetcorev2.dll` exists, then run `iisreset`.
2. **Enable IIS WebSocket Protocol** (recommended for SignalR `/hubs/orders`):
   ```powershell
   Enable-WindowsOptionalFeature -Online -FeatureName IIS-WebSockets -NoRestart
   ```

## Step 1: Publish the API
From the repository root:
```powershell
.\scripts\publish-iis.ps1 -OutputPath "C:\inetpub\api-restaurantv1"
```

## Step 2: Add Local Hostname Mapping
Add this line to `C:\Windows\System32\drivers\etc\hosts` (as Administrator):
```text
127.0.0.1 www.api-restaurantv1.com
```

## Step 3: Create and Trust a Local HTTPS Certificate
Run in an **elevated PowerShell** window:
```powershell
$cert = New-SelfSignedCertificate `
  -DnsName "www.api-restaurantv1.com" `
  -CertStoreLocation "Cert:\LocalMachine\My" `
  -FriendlyName "RestaurantOrdering Local IIS"

# Trust the certificate locally so browsers/fetch do not fail with ERR_CERT_AUTHORITY_INVALID
$store = New-Object System.Security.Cryptography.X509Certificates.X509Store("Root", "LocalMachine")
$store.Open("ReadWrite")
$store.Add($cert)
$store.Close()
```

## Step 4: Create the IIS App Pool, Site & Permissions
Run in an **elevated PowerShell** window (`WebAdministration` module):
```powershell
Import-Module WebAdministration

$siteName = "api-restaurantv1"
$sitePath = "C:\inetpub\api-restaurantv1"

# 1. No Managed Code App Pool for .NET Core In-Process
New-WebAppPool -Name $siteName
Set-ItemProperty "IIS:\AppPools\$siteName" -Name managedRuntimeVersion -Value ""

# 2. Grant Modify rights on uploads and logs folders to App Pool identity
icacls "$sitePath\uploads" /grant "IIS AppPool\${siteName}:(OI)(CI)M" /T
icacls "$sitePath\logs" /grant "IIS AppPool\${siteName}:(OI)(CI)M" /T

# 3. Create Website + HTTPS binding on www.api-restaurantv1.com (SNI enabled)
New-Website -Name $siteName -PhysicalPath $sitePath -ApplicationPool $siteName -HostHeader "www.api-restaurantv1.com" -Port 443 -Ssl -SslFlags 1

$cert = Get-ChildItem Cert:\LocalMachine\My | Where-Object { $_.Subject -like "*www.api-restaurantv1.com*" } | Select-Object -First 1
(Get-WebBinding -Name $siteName -Port 443 -HostHeader "www.api-restaurantv1.com" -Protocol "https").AddSslCertificate($cert.Thumbprint, "My")
```

## Step 5: Configure Environment Secrets & CORS in IIS
IIS App Pools **cannot** read `dotnet user-secrets` from your personal user profile. Configure runtime settings on the IIS App Pool (or via `C:\inetpub\api-restaurantv1\appsettings.Production.json` outside git):

```powershell
# Example via IIS App Pool environmentVariables (run elevated):
$appCmd = "$env:SystemRoot\System32\inetsrv\appcmd.exe"
& $appCmd set config -section:system.applicationHost/applicationPools "/+[name='api-restaurantv1'].environmentVariables.[name='ASPNETCORE_ENVIRONMENT',value='Development']" /commit:apphost
& $appCmd set config -section:system.applicationHost/applicationPools "/+[name='api-restaurantv1'].environmentVariables.[name='ConnectionStrings__DefaultConnection',value='Host=127.0.0.1;Port=5432;Database=restaurant_ordering;Username=postgres;Password=<YOUR_PG_PASSWORD>']" /commit:apphost
& $appCmd set config -section:system.applicationHost/applicationPools "/+[name='api-restaurantv1'].environmentVariables.[name='Jwt__SigningKey',value='<SECURE_32_PLUS_CHAR_KEY>']" /commit:apphost
& $appCmd set config -section:system.applicationHost/applicationPools "/+[name='api-restaurantv1'].environmentVariables.[name='Cors__AllowedOrigins__0',value='http://localhost:5173']" /commit:apphost
```

> Note: Keep `ASPNETCORE_ENVIRONMENT=Production` for production-like behavior (`Swagger__Enabled=false`), or set `Cors__AllowedOrigins__0=http://localhost:5173` and `Qr__WebScanBaseUrl=http://localhost:5173` when using local Vite dev server.

## Step 6: Point Web & Mobile Clients to IIS
Create `src/RestaurantOrdering.Web/.env.local` (gitignored):
```dotenv
VITE_API_BASE_URL=https://www.api-restaurantv1.com
```
Restart `npm run dev` in `src/RestaurantOrdering.Web`, then verify:
- `https://www.api-restaurantv1.com/health/ready` returns `200 Healthy` (`postgresql`).
- `https://www.api-restaurantv1.com/swagger` loads (when `Development` or `Swagger__Enabled=true`).
