<#
.SYNOPSIS
  Installs a new ReservationPro build on the bank IIS server (no internet needed).

.DESCRIPTION
  - stops only this site's application pool,
  - renames the current folder to <folder>_backup_<date> (nothing is deleted),
  - copies the new build into a fresh folder with the same name and the same permissions,
  - brings back from the backup: appsettings.json and appsettings.Production.json (copied) and the SKB_IO folder (moved),
  - optionally sets the Darsoft super admin password for the first start,
  - starts the application pool again.
  Rollback: stop the pool, rename the new folder away and rename the backup folder back.

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File .\Deploy-ReservationPro.ps1
  powershell -ExecutionPolicy Bypass -File .\Deploy-ReservationPro.ps1 -SitePath 'C:\inetpub\wwwroot\skb'
  powershell -ExecutionPolicy Bypass -File .\Deploy-ReservationPro.ps1 -SuperAdminPassword 'A-Strong-Passw0rd!'
#>
param(
    # empty = find the IIS site/application whose folder contains ReservationPro.dll
    # (on the bank server: C:\inetpub\wwwroot\skb)
    [string]$SitePath = '',
    [string]$PackageApp = (Join-Path $PSScriptRoot 'app'),
    [string]$AppPool,
    [string]$SuperAdminPassword
)
$ErrorActionPreference = 'Stop'

$principal = New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) { throw 'Run PowerShell as Administrator.' }
if (-not (Test-Path (Join-Path $PackageApp 'ReservationPro.exe'))) { throw "New build not found in $PackageApp" }
Import-Module WebAdministration

if (-not $SitePath) {
    $found = @()
    foreach ($site in Get-Website) {
        $paths = @([Environment]::ExpandEnvironmentVariables($site.physicalPath))
        foreach ($app in Get-WebApplication -Site $site.name) { $paths += [Environment]::ExpandEnvironmentVariables($app.PhysicalPath) }
        foreach ($p in $paths) { if ($p -and (Test-Path (Join-Path $p 'ReservationPro.dll'))) { $found += $p.TrimEnd('\') } }
    }
    $found = @($found | Sort-Object -Unique)
    if ($found.Count -eq 1) { $SitePath = $found[0] }
    elseif ($found.Count -gt 1) { throw "Several IIS folders contain ReservationPro.dll: $($found -join ', '). Pass -SitePath." }
    else {
        foreach ($c in 'C:\inetpub\wwwroot\skb', 'C:\inetpub\root\skb', 'C:\inetpub\wwwroot\SKBCustomerChecker') {
            if (Test-Path (Join-Path $c 'ReservationPro.dll')) { $SitePath = $c; break }
        }
    }
    if (-not $SitePath) { throw 'ReservationPro site folder not found. Pass -SitePath, e.g. -SitePath C:\inetpub\wwwroot\skb' }
}
if (-not (Test-Path $SitePath)) { throw "Site folder not found: $SitePath (use -SitePath)" }
$SitePath = (Resolve-Path $SitePath).Path.TrimEnd('\')
Write-Host "Site folder: $SitePath"

# find the application pool that serves this folder
if (-not $AppPool) {
    foreach ($site in Get-Website) {
        if ([Environment]::ExpandEnvironmentVariables($site.physicalPath).TrimEnd('\') -ieq $SitePath) { $AppPool = $site.applicationPool }
        foreach ($app in Get-WebApplication -Site $site.name) {
            if ([Environment]::ExpandEnvironmentVariables($app.PhysicalPath).TrimEnd('\') -ieq $SitePath) { $AppPool = $app.applicationPool }
        }
    }
}
if (-not $AppPool) { throw "No IIS site or application uses $SitePath. Pass -AppPool <name>." }
Write-Host "Application pool: $AppPool"

$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$backup = "$($SitePath)_backup_$stamp"
$offline = Join-Path $SitePath 'app_offline.htm'

Set-Content -Path $offline -Value '<html dir="rtl"><body><h2>يتم تحديث النظام، يرجى المحاولة بعد دقائق</h2></body></html>' -Encoding UTF8
Start-Sleep -Seconds 3
if ((Get-WebAppPoolState -Name $AppPool).Value -ne 'Stopped') { Stop-WebAppPool -Name $AppPool }
for ($i = 0; $i -lt 60 -and (Get-WebAppPoolState -Name $AppPool).Value -ne 'Stopped'; $i++) { Start-Sleep -Seconds 1 }
Start-Sleep -Seconds 3

$moved = $false
$skbMoved = $false
try {
    Rename-Item -Path $SitePath -NewName (Split-Path $backup -Leaf)
    $moved = $true
    Write-Host "Backup: $backup"
    # the backup must be ready to run again as it is (rollback = rename it back)
    Remove-Item (Join-Path $backup 'app_offline.htm') -ErrorAction SilentlyContinue

    New-Item -ItemType Directory -Path $SitePath | Out-Null
    (Get-Acl $backup) | Set-Acl $SitePath

    robocopy $PackageApp $SitePath /E /NFL /NDL /NJH /NP | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "Copy of the new build failed (robocopy $LASTEXITCODE)" }

    foreach ($f in 'appsettings.json', 'appsettings.Production.json') {
        $old = Join-Path $backup $f
        if (Test-Path $old) { Copy-Item $old (Join-Path $SitePath $f) -Force; Write-Host "Kept $f" }
    }
    if (-not (Test-Path (Join-Path $SitePath 'appsettings.json'))) {
        Copy-Item (Join-Path $SitePath 'appsettings.TEMPLATE.json') (Join-Path $SitePath 'appsettings.json')
        Write-Warning 'No appsettings.json in the old folder: copied the template. Fill in the connection strings and the API user before using the site.'
    }
    # SKB_IO can be many GB: MOVE it (same disk, instant, no extra space) instead of copying it
    $skb = Join-Path $backup 'SKB_IO'
    if (Test-Path $skb) {
        Move-Item -Path $skb -Destination (Join-Path $SitePath 'SKB_IO')
        $skbMoved = $true
        Write-Host 'Moved SKB_IO into the new folder'
    }

    if ($SuperAdminPassword) {
        $webConfig = Join-Path $SitePath 'web.config'
        [xml]$xml = Get-Content $webConfig -Encoding UTF8
        $aspNetCore = $xml.SelectSingleNode('//aspNetCore')
        $vars = $aspNetCore.SelectSingleNode('environmentVariables')
        if (-not $vars) { $vars = $xml.CreateElement('environmentVariables'); $aspNetCore.AppendChild($vars) | Out-Null }
        $var = $xml.CreateElement('environmentVariable')
        $var.SetAttribute('name', 'SuperAdmin__Password')
        $var.SetAttribute('value', $SuperAdminPassword)
        $vars.AppendChild($var) | Out-Null
        $xml.Save($webConfig)
        Write-Host 'Super admin password set in web.config. Remove it after the first login (see the steps).'
    }
}
catch {
    Write-Warning "Deployment failed: $($_.Exception.Message)"
    if ($moved) {
        Write-Warning 'Restoring the previous version...'
        if ($skbMoved) { Move-Item (Join-Path $SitePath 'SKB_IO') (Join-Path $backup 'SKB_IO') }
        if (Test-Path $SitePath) { Rename-Item $SitePath "$(Split-Path $SitePath -Leaf)_failed_$stamp" }
        Rename-Item $backup (Split-Path $SitePath -Leaf)
    }
    Remove-Item (Join-Path $SitePath 'app_offline.htm') -ErrorAction SilentlyContinue
    Start-WebAppPool -Name $AppPool
    throw
}

Remove-Item (Join-Path $SitePath 'app_offline.htm') -ErrorAction SilentlyContinue
Start-WebAppPool -Name $AppPool
Write-Host ''
Write-Host "Done. New version in $SitePath, previous version in $backup"
Write-Host "Rollback: Stop-WebAppPool '$AppPool'; Move-Item '$SitePath\SKB_IO' '$backup\SKB_IO'; Rename-Item '$SitePath' '$(Split-Path $SitePath -Leaf)_new'; Rename-Item '$backup' '$(Split-Path $SitePath -Leaf)'; Start-WebAppPool '$AppPool'"
