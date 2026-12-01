# 构建日常版 EnCopy 并安装到 %LOCALAPPDATA%\Programs\EnCopy\，安装前先退出运行中的日常版（不碰开发版）。
param(
    [string]$TargetDir = (Join-Path $env:LOCALAPPDATA 'Programs\EnCopy'),
    [switch]$NoLaunch
)

$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$windowsRoot = Join-Path $repoRoot 'windows'
$buildScript = Join-Path $PSScriptRoot 'build-app.ps1'
$dailyBuildDir = Join-Path $windowsRoot 'build\EnCopy'

Write-Output '[install] Building daily EnCopy (Release)...'
& powershell -ExecutionPolicy Bypass -File $buildScript -Edition daily -Configuration Release
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$builtExe = Join-Path $dailyBuildDir 'EnCopy.exe'
if (-not (Test-Path $builtExe)) {
    Write-Error "Built EnCopy.exe not found at $dailyBuildDir"
    exit 1
}

# 日常版与发布包使用同一张本机固定自签名证书；应用内更新按公钥指纹辨认同一签名者。
& powershell -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'make-signing-identity.ps1') | Out-Host
$cert = Get-ChildItem Cert:\CurrentUser\My | Where-Object Subject -eq 'CN=EnCopy Local Update Signing' | Sort-Object NotAfter -Descending | Select-Object -First 1
if ($null -eq $cert) { Write-Error 'Signing certificate missing'; exit 1 }
$sig = Set-AuthenticodeSignature -FilePath $builtExe -Certificate $cert -HashAlgorithm SHA256
if ($sig.Status -notin @('Valid','UnknownError')) {
    Write-Error "Signing failed: $($sig.Status) $($sig.StatusMessage)"
    exit 1
}
Write-Output "[install] Signed EnCopy.exe with $($cert.Thumbprint)"

# 只退出安装目录对应日常版进程 EnCopy，不动开发版 EnCopy Dev 或其他目录测试进程
$normalizedTarget = [System.IO.Path]::GetFullPath($TargetDir).TrimEnd('\') + '\'
$procs = @(Get-Process -Name 'EnCopy' -ErrorAction SilentlyContinue | Where-Object {
    try {
        -not [string]::IsNullOrEmpty($_.Path) -and $_.Path.StartsWith($normalizedTarget, [System.StringComparison]::OrdinalIgnoreCase)
    } catch { $false }
})
if ($procs.Count -gt 0) {
    Write-Output '[install] Stopping running EnCopy...'
    foreach ($p in $procs) {
        try {
            if ($p.MainWindowHandle -ne [IntPtr]::Zero) {
                $null = $p.CloseMainWindow()
            }
        } catch {}
    }
    $deadline = (Get-Date).AddSeconds(5)
    while ((Get-Date) -lt $deadline) {
        $alive = @(Get-Process -Id ($procs | Select-Object -ExpandProperty Id) -ErrorAction SilentlyContinue)
        if ($alive.Count -eq 0) { break }
        Start-Sleep -Milliseconds 200
    }
    $remaining = @(Get-Process -Id ($procs | Select-Object -ExpandProperty Id) -ErrorAction SilentlyContinue)
    foreach ($p in $remaining) {
        Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue
    }
    Start-Sleep -Milliseconds 300
}

New-Item -ItemType Directory -Path $TargetDir -Force | Out-Null
Get-ChildItem -Path $TargetDir -Force -ErrorAction SilentlyContinue | Remove-Item -Recurse -Force
Copy-Item -Path (Join-Path $dailyBuildDir '*') -Destination $TargetDir -Recurse -Force

# 删掉构建目录里多余的一份日常版，只保留安装目标（对齐 Mac install.sh）
Remove-Item -Path $dailyBuildDir -Recurse -Force -ErrorAction SilentlyContinue

$installedExe = Join-Path $TargetDir 'EnCopy.exe'
$installedSig = Get-AuthenticodeSignature -FilePath $installedExe
if ($null -eq $installedSig.SignerCertificate -or $installedSig.SignerCertificate.Thumbprint -ne $cert.Thumbprint) {
    Write-Error "Installed signer mismatch: expected $($cert.Thumbprint), got $($installedSig.SignerCertificate.Thumbprint)"
    exit 1
}
Write-Output "Installed $installedExe"
Write-Output "[install] Verified installed signer $($installedSig.SignerCertificate.Thumbprint)"

if (-not $NoLaunch) {
    $desktopName = $null
    try {
        Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
using System.Text;
public static class EnCopyDesktopProbe {
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] static extern IntPtr GetThreadDesktop(uint dwThreadId);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool GetUserObjectInformation(IntPtr hObj, int nIndex, StringBuilder pvInfo, int nLength, out int lpnLengthNeeded);
    public static string CurrentDesktopName() {
        var h = GetThreadDesktop(GetCurrentThreadId());
        var sb = new StringBuilder(128);
        return GetUserObjectInformation(h, 2, sb, sb.Capacity * 2, out _) ? sb.ToString() : "";
    }
}
"@ -ErrorAction SilentlyContinue
        $desktopName = [EnCopyDesktopProbe]::CurrentDesktopName()
    } catch {}

    if ($desktopName -eq 'Default') {
        Start-Process -FilePath $installedExe
        Write-Output "Launched $installedExe"
    } else {
        Write-Output "Skipped launching GUI on non-interactive desktop '$desktopName'. Start manually: $installedExe"
    }
}
