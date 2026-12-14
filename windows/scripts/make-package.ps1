# 这个脚本绝不创建 GitHub Release，也不修改 docs/index.html。
param(
    [string]$OutZip,
    [switch]$UseExistingSigningIdentity
)

$ErrorActionPreference = 'Stop'
if (-not $UseExistingSigningIdentity) {
    & powershell -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'make-signing-identity.ps1') | Out-Host
}
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$version = ([xml](Get-Content "$repoRoot\windows\src\EnCopy\EnCopy.csproj" -Raw)).Project.PropertyGroup.Version
if (!$OutZip) { $OutZip = Join-Path $repoRoot "windows\build\EnCopy-windows-x64-$version.zip" }
if ([IO.Path]::GetFileName($OutZip) -eq 'EnCopy-windows-x64.zip') { throw 'This name triggers unsafe legacy updates. Include the version.' }
$buildDir = Join-Path $repoRoot 'windows\build\EnCopy'
& powershell -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'build-app.ps1') -Edition daily -Configuration Release
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
$exe = Join-Path $buildDir 'EnCopy.exe'
if (-not (Test-Path $exe)) { Write-Error "Missing $exe"; exit 1 }
$cert = Get-ChildItem Cert:\CurrentUser\My | Where-Object Subject -eq 'CN=EnCopy Local Update Signing' | Sort-Object NotAfter -Descending | Select-Object -First 1
if ($null -eq $cert) { Write-Error 'Signing certificate missing'; exit 1 }
$sig = Set-AuthenticodeSignature -FilePath $exe -Certificate $cert -HashAlgorithm SHA256
if ($sig.Status -notin @('Valid','UnknownError')) {
    Write-Error "Signing failed: $($sig.Status) $($sig.StatusMessage)"
    exit 1
}
if (Test-Path -LiteralPath $OutZip) { throw 'Package already exists. Keep the old artifact or choose another path.' }
Compress-Archive -Path (Join-Path $buildDir '*') -DestinationPath $OutZip -CompressionLevel Optimal
Write-Output "Packed signed EnCopy -> $OutZip"
