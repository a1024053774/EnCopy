param(
    [string]$TargetDir,
    [switch]$NoLaunch
)

$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$windowsRoot = Join-Path $repoRoot 'windows'
$buildScript = Join-Path $PSScriptRoot 'build-app.ps1'
$dailyBuildDir = Join-Path $windowsRoot 'build\EnCopy'

# Never merge a release into the folder a user unzipped an older version into.
if (!$TargetDir) {
    $version = ([xml](Get-Content "$repoRoot\windows\src\EnCopy\EnCopy.csproj" -Raw)).Project.PropertyGroup.Version
    $TargetDir = Join-Path $env:LOCALAPPDATA "Programs\EnCopy-$version"
}
$TargetDir = [IO.Path]::GetFullPath($TargetDir)
if (Test-Path -LiteralPath $TargetDir) { throw "Choose a new, unused installation folder: $TargetDir" }
if ($TargetDir.StartsWith("$windowsRoot\build\", [StringComparison]::OrdinalIgnoreCase)) { throw 'Install outside build output' }
$parent = [IO.DirectoryInfo]::new([IO.Path]::GetDirectoryName($TargetDir))
if (!$parent.Parent) { throw 'Invalid install parent' }
for ($ancestor = $parent; $ancestor; $ancestor = $ancestor.Parent) {
    if ($ancestor.Exists -and ($ancestor.Attributes -band [IO.FileAttributes]::ReparsePoint)) { throw 'Redirected install parent' }
}
$parent.Create()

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

# Stage on the target volume. Move fails if another process claimed the name.
$stage = Join-Path $parent.FullName ('.encopy-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $stage -ErrorAction Stop | Out-Null
try {
    Get-ChildItem -LiteralPath $dailyBuildDir -Force | Copy-Item -Destination $stage -Recurse
    $staged = Get-AuthenticodeSignature -LiteralPath (Join-Path $stage 'EnCopy.exe')
    if (!$staged.SignerCertificate -or !$staged.SignerCertificate.Equals($cert)) { throw 'Staged signer mismatch' }
    [IO.Directory]::Move($stage, $TargetDir)
} catch {
    if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
    throw
}
Remove-Item -LiteralPath $dailyBuildDir -Recurse -Force

$installedExe = Join-Path $TargetDir 'EnCopy.exe'
$installedSig = Get-AuthenticodeSignature -LiteralPath $installedExe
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
        $running = @(Get-Process -Name EnCopy -ErrorAction SilentlyContinue | Where-Object { $_.SessionId -eq (Get-Process -Id $PID).SessionId })
        if ($running.Count -gt 0) {
            Write-Output "Installed separately. Quit the running copy before opening $installedExe"
            return
        }
        $start = [Diagnostics.ProcessStartInfo]::new($installedExe)
        $start.UseShellExecute = $false
        $start.WorkingDirectory = $TargetDir
        $start.EnvironmentVariables.Remove('ENCOPY_INSTALL_PREVIOUS')
        $run = (Get-ItemProperty -LiteralPath 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name EnCopy -ErrorAction SilentlyContinue).EnCopy
        if ($run -is [string]) {
            $old = $run.Trim('"')
            $programs = Join-Path $env:LOCALAPPDATA 'Programs'
            if ($old -match ('^' + [regex]::Escape($programs) + '\\EnCopy(-\d+\.\d+\.\d+)?\\EnCopy\.exe$') -and
                (Test-Path -LiteralPath $old -PathType Leaf)) {
                $prior = Get-AuthenticodeSignature -LiteralPath $old
                if ($prior.Status -in @('Valid','UnknownError') -and $cert.Equals($prior.SignerCertificate)) {
                    $start.EnvironmentVariables['ENCOPY_INSTALL_PREVIOUS'] = $old
                }
            }
        }
        [Diagnostics.Process]::Start($start) | Out-Null
        Write-Output "Launched $installedExe"
    } else {
        Write-Output "Skipped launching GUI on non-interactive desktop '$desktopName'. Start manually: $installedExe"
    }
}
