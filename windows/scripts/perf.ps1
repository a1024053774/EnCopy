# EnCopy Windows 性能测量：造开发版数据、启动 EnCopy Dev、读进程计数器，输出 JSON 与 Markdown。
# 只做不用发按键的测量；需要键盘与画面的测量步骤记录在 T-093。脚本绝不读写日常版数据文件夹。
# 默认不测安装包大小；-IncludePackage 只复用已有签名证书，不创建或改写签名资料。
param(
    [int]$ItemCount = 10000,
    [int]$LargeItemCount = 50000,
    [int]$Repeats = 5,
    [int]$IdleSeconds = 120,
    [string]$OutputDir = '',
    [switch]$SkipBuild,
    [switch]$SkipLarge,
    [switch]$SkipRetention,
    [switch]$IncludePackage,
    [switch]$KeepDevData
)

$ErrorActionPreference = 'Stop'
if (Test-Path "$env:ProgramFiles\dotnet\dotnet.exe") {
    $env:PATH = "$env:ProgramFiles\dotnet;$env:PATH"
}

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$windowsRoot = Join-Path $repoRoot 'windows'
if ([string]::IsNullOrWhiteSpace($OutputDir)) {
    $OutputDir = Join-Path $repoRoot ('evidence\T-093\perf-' + (Get-Date -Format 'yyyyMMdd-HHmmss'))
}
New-Item -ItemType Directory -Path $OutputDir -Force | Out-Null

$dailyRunning = @(Get-Process -Name 'EnCopy' -ErrorAction SilentlyContinue)
if ($dailyRunning.Count -gt 0) {
    Write-Output 'Daily EnCopy is running. Close it before running perf.ps1; the script will not close or modify the daily installation.'
    exit 2
}

$devDataDir = Join-Path $env:LOCALAPPDATA 'EnCopy Dev'
$devExe = Join-Path $windowsRoot 'build\EnCopy Dev\EnCopy Dev.exe'
$perfProj = Join-Path $windowsRoot 'tools\EnCopy.Perf\EnCopy.Perf.csproj'
$perfDll = Join-Path $windowsRoot 'tools\EnCopy.Perf\bin\Release\net10.0-windows10.0.22621.0\EnCopy.Perf.dll'
$cleanScript = Join-Path $PSScriptRoot 'clean-dev.ps1'

function Invoke-CleanDev {
    & powershell -ExecutionPolicy Bypass -File $cleanScript | Out-Null
}

function Stop-DevProcesses {
    foreach ($p in @(Get-Process -Name 'EnCopy Dev' -ErrorAction SilentlyContinue)) {
        Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue
    }
    Start-Sleep -Milliseconds 250
}

function Invoke-PerfTool([string[]]$ToolArgs, [string]$OutFile) {
    & dotnet $perfDll @ToolArgs | Tee-Object -FilePath $OutFile | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "EnCopy.Perf failed: $($ToolArgs -join ' ')" }
    return (Get-Content $OutFile -Raw | ConvertFrom-Json)
}

function Set-ClipboardTextSafe([string]$Text) {
    Add-Type -AssemblyName System.Windows.Forms -ErrorAction SilentlyContinue
    for ($i = 0; $i -lt 8; $i++) {
        try {
            [System.Windows.Forms.Clipboard]::SetText($Text)
            return $true
        } catch {
            Start-Sleep -Milliseconds 30
        }
    }
    return $false
}

function Copy-ClipboardDataObject {
    Add-Type -AssemblyName System.Windows.Forms -ErrorAction SilentlyContinue
    try {
        $source = [System.Windows.Forms.Clipboard]::GetDataObject()
        if ($null -eq $source) { return $null }
        $copy = New-Object System.Windows.Forms.DataObject
        foreach ($format in $source.GetFormats()) {
            try {
                $data = $source.GetData($format)
                if ($null -eq $data) { continue }
                if ($data -is [System.IO.Stream]) {
                    $memory = New-Object System.IO.MemoryStream
                    if ($data.CanSeek) { $data.Position = 0 }
                    $data.CopyTo($memory)
                    $memory.Position = 0
                    $data = $memory
                }
                $copy.SetData($format, $data)
            } catch {
            }
        }
        return $copy
    } catch {
        return $null
    }
}

function Restore-ClipboardDataObject($Backup) {
    if ($null -eq $Backup) { return }
    Add-Type -AssemblyName System.Windows.Forms -ErrorAction SilentlyContinue
    for ($i = 0; $i -lt 8; $i++) {
        try {
            [System.Windows.Forms.Clipboard]::SetDataObject($Backup, $true)
            return
        } catch {
            Start-Sleep -Milliseconds 30
        }
    }
}

function Wait-ClipboardIngest([System.Diagnostics.Process]$Process, [string]$RunId, [int]$TimeoutMs) {
    $started = Get-Date
    $sw = [System.Diagnostics.Stopwatch]::StartNew()
    $notesDir = Join-Path $devDataDir 'Notes'
    $attempt = 0
    while ($sw.ElapsedMilliseconds -lt $TimeoutMs) {
        if ($Process.HasExited) { return -1.0 }
        $attempt++
        $marker = "perf-ready-$RunId-$attempt"
        [void](Set-ClipboardTextSafe $marker)
        Start-Sleep -Milliseconds 80
        if (Test-Path $notesDir) {
            $hit = Get-ChildItem $notesDir -File -Filter '*.txt' -ErrorAction SilentlyContinue |
                Where-Object { $_.LastWriteTimeUtc -ge $started.ToUniversalTime().AddSeconds(-3) } |
                Where-Object {
                    try { (Get-Content $_.FullName -Raw -Encoding UTF8).Contains($marker) } catch { $false }
                } |
                Select-Object -First 1
            if ($null -ne $hit) { return $sw.Elapsed.TotalMilliseconds }
        }
    }
    return -1.0
}

if (-not ([type]::GetType('EnCopyPerfNative'))) {
    Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class EnCopyPerfNative {
    [DllImport("kernel32.dll")] private static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr h);
    [DllImport("user32.dll")] private static extern int GetGuiResources(IntPtr hProcess, uint flags);
    public static int[] GuiCounts(int pid) {
        IntPtr h = OpenProcess(0x0400, false, pid);
        if (h == IntPtr.Zero) return new int[] { -1, -1 };
        try { return new int[] { GetGuiResources(h, 0), GetGuiResources(h, 1) }; }
        finally { CloseHandle(h); }
    }
}
'@
}

function Read-ProcessMetrics([System.Diagnostics.Process]$Process) {
    $Process.Refresh()
    $gui = [EnCopyPerfNative]::GuiCounts($Process.Id)
    return [ordered]@{
        privateBytes = $Process.PrivateMemorySize64
        workingSetBytes = $Process.WorkingSet64
        handles = $Process.HandleCount
        gdiObjects = $gui[0]
        userObjects = $gui[1]
        threads = $Process.Threads.Count
        totalProcessorMs = $Process.TotalProcessorTime.TotalMilliseconds
    }
}

function Start-DevAndMeasure([string]$RunId, [switch]$MeasureImmediately) {
    if (-not (Test-Path $devExe)) { throw "EnCopy Dev not built: $devExe" }
    $proc = Start-Process -FilePath $devExe -PassThru
    $ms = Wait-ClipboardIngest $proc $RunId 15000
    if ($ms -lt 0) {
        try { Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue } catch {}
        throw "EnCopy Dev did not ingest the readiness clipboard probe within 15 seconds ($RunId)"
    }
    if (-not $MeasureImmediately) {
        Start-Sleep -Milliseconds 250
    }
    $proc.Refresh()
    return [ordered]@{ process = $proc; startupMs = $ms; metrics = (Read-ProcessMetrics $proc) }
}

function Measure-StartupSet([string]$Label, [switch]$ResetData) {
    $firstRuns = @()
    $repeatRuns = @()
    $memoryFirst = @()
    $memoryRepeat = @()
    for ($i = 0; $i -lt $Repeats; $i++) {
        Stop-DevProcesses
        if ($ResetData) {
            if (Test-Path $devDataDir) { Remove-Item $devDataDir -Recurse -Force }
            Invoke-PerfTool @('seed', '--count', '0') (Join-Path $OutputDir "seed-empty-$Label-$i.json") | Out-Null
        }
        $first = Start-DevAndMeasure "$Label-first-$i"
        $firstRuns += $first.startupMs
        $memoryFirst += $first.metrics
        Stop-DevProcesses
        $second = Start-DevAndMeasure "$Label-repeat-$i"
        $repeatRuns += $second.startupMs
        $memoryRepeat += $second.metrics
        Stop-DevProcesses
    }
    return [ordered]@{
        label = $Label
        firstRunMs = $firstRuns
        repeatRunMs = $repeatRuns
        firstRunMedianMs = (Median $firstRuns)
        repeatRunMedianMs = (Median $repeatRuns)
        memoryAfterFirstRun = $memoryFirst[-1]
        memoryAfterRepeatRun = $memoryRepeat[-1]
    }
}

function Median([double[]]$Values) {
    if ($Values.Count -eq 0) { return 0.0 }
    $sorted = $Values | Sort-Object
    $mid = [int]($sorted.Count / 2)
    if ($sorted.Count % 2 -eq 1) { return [double]$sorted[$mid] }
    return ([double]$sorted[$mid - 1] + [double]$sorted[$mid]) / 2.0
}

function ContextSwitchRate {
    try {
        $samples = (Get-Counter '\Thread(*)\Context Switches/sec' -ErrorAction SilentlyContinue).CounterSamples |
            Where-Object { $_.Status -eq 0 -and ($_.Path -match '\\thread\(encopy dev/' -or $_.Path -match '\\thread\(encopy_dev/') }
        return [math]::Round((($samples | Measure-Object -Property CookedValue -Sum).Sum), 3)
    } catch {
        return $null
    }
}

function Wait-ProcessQuiet([System.Diagnostics.Process]$Process, [int]$MinimumSeconds, [int]$WindowSeconds, [double]$CpuMsThreshold, [int]$TimeoutSeconds) {
    $sw = [System.Diagnostics.Stopwatch]::StartNew()
    $cpuStart = (Get-Process -Id $Process.Id).TotalProcessorTime.TotalMilliseconds
    Start-Sleep -Seconds $MinimumSeconds
    while ($sw.Elapsed.TotalSeconds -lt $TimeoutSeconds) {
        $before = (Get-Process -Id $Process.Id).TotalProcessorTime.TotalMilliseconds
        Start-Sleep -Seconds $WindowSeconds
        $after = (Get-Process -Id $Process.Id).TotalProcessorTime.TotalMilliseconds
        $delta = $after - $before
        if ($delta -le $CpuMsThreshold) {
            $cpuTotal = $after - $cpuStart
            return [ordered]@{ seconds = [math]::Round($sw.Elapsed.TotalSeconds, 3); cpuMs = [math]::Round($cpuTotal, 3); quietWindowCpuMs = [math]::Round($delta, 3); timedOut = $false }
        }
    }
    $cpuTotal = (Get-Process -Id $Process.Id).TotalProcessorTime.TotalMilliseconds - $cpuStart
    return [ordered]@{ seconds = [math]::Round($sw.Elapsed.TotalSeconds, 3); cpuMs = [math]::Round($cpuTotal, 3); quietWindowCpuMs = $null; timedOut = $true }
}

function Measure-Idle {
    Stop-DevProcesses
    $start = Start-DevAndMeasure 'idle-start' -MeasureImmediately
    $settle = Wait-ProcessQuiet $start.process -MinimumSeconds 20 -WindowSeconds 5 -CpuMsThreshold 100 -TimeoutSeconds 180
    $before = Read-ProcessMetrics $start.process
    $ctxBefore = ContextSwitchRate
    Start-Sleep -Seconds $IdleSeconds
    $after = Read-ProcessMetrics $start.process
    $ctxAfter = ContextSwitchRate
    $cpuMs = $after.totalProcessorMs - $before.totalProcessorMs
    $result = [ordered]@{
        seconds = $IdleSeconds
        settle = $settle
        cpuMs = [math]::Round($cpuMs, 3)
        cpuPercentOfOneCore = [math]::Round($cpuMs / ($IdleSeconds * 10.0), 4)
        contextSwitchesPerSecBefore = $ctxBefore
        contextSwitchesPerSecAfter = $ctxAfter
        memoryBefore = $before
        memoryAfter = $after
    }
    Stop-DevProcesses
    return $result
}

Write-Output '[perf] Building app and measurement helper...'
Stop-DevProcesses
if (-not $SkipBuild) {
    & powershell -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'build-app.ps1') | Out-Host
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}
& dotnet build $perfProj -c Release --nologo -v minimal | Out-Host
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$startedUtc = (Get-Date).ToUniversalTime()
$report = [ordered]@{
    generatedUtc = $startedUtc.ToString('o')
    machine = [ordered]@{
        os = (Get-CimInstance Win32_OperatingSystem).Caption
        build = (Get-CimInstance Win32_OperatingSystem).BuildNumber
        cpu = (Get-CimInstance Win32_Processor).Name
        logicalCores = (Get-CimInstance Win32_Processor).NumberOfLogicalProcessors
        memoryGB = [math]::Round((Get-CimInstance Win32_ComputerSystem).TotalPhysicalMemory / 1GB, 2)
        dotnet = (& dotnet --version)
    }
    parameters = [ordered]@{
        itemCount = $ItemCount
        largeItemCount = $LargeItemCount
        repeats = $Repeats
        idleSeconds = $IdleSeconds
    }
    notes = @(
        'startupMs measures process start until EnCopy Dev ingests a clipboard readiness probe; firstRun is not a true operating-system cold start because this script does not purge system file caches.',
        'The script writes temporary text to the system clipboard for readiness and ingest measurements, restores the prior clipboard data object on exit, and removes only EnCopy Dev data at the end.',
        'Interactive measurements that require keys or pixels (Alt+C latency, visible-line idle, frames, quicklook memory) are documented in T-093 and measured with evidence/tools.'
    )
}

$clipboardBackup = Copy-ClipboardDataObject

try {
    Write-Output '[perf] Measuring empty-data startup...'
    Invoke-CleanDev
    $report.startupEmpty = Measure-StartupSet 'empty' -ResetData

    Write-Output "[perf] Seeding $ItemCount items..."
    Invoke-CleanDev
    $report.seed10k = Invoke-PerfTool @('seed', '--count', "$ItemCount") (Join-Path $OutputDir 'seed-10k.json')

    Write-Output '[perf] Settling OCR index before steady-state measurements...'
    $report.ocrSettle10k = Invoke-PerfTool @('ocr-settle') (Join-Path $OutputDir 'ocr-settle-10k.json')

    Write-Output '[perf] Measuring large-data startup...'
    $report.startupLarge = Measure-StartupSet 'large'

    Write-Output '[perf] Measuring idle CPU and memory...'
    Invoke-CleanDev
    Invoke-PerfTool @('seed', '--count', "$ItemCount") (Join-Path $OutputDir 'seed-idle.json') | Out-Null
    $report.ocrSettleIdle = Invoke-PerfTool @('ocr-settle') (Join-Path $OutputDir 'ocr-settle-idle.json')
    $report.idleHiddenLine = Measure-Idle

    Write-Output '[perf] Measuring core ingest cost...'
    $report.ingest = Invoke-PerfTool @('ingest') (Join-Path $OutputDir 'ingest.json')

    Write-Output "[perf] Measuring search on $ItemCount items..."
    $report.search10k = Invoke-PerfTool @('search', '--repeats', "$Repeats") (Join-Path $OutputDir 'search-10k.json')

    if (-not $SkipLarge) {
        Write-Output "[perf] Growing data to $LargeItemCount items and measuring search..."
        $beforeLarge = Invoke-PerfTool @('db-count') (Join-Path $OutputDir 'db-count-before-50k.json')
        $additional = [Math]::Max(0, $LargeItemCount - [int]$beforeLarge.count)
        $report.seed50k = Invoke-PerfTool @('seed', '--count', "$additional") (Join-Path $OutputDir 'seed-50k.json')
        $report.search50k = Invoke-PerfTool @('search', '--repeats', "$Repeats") (Join-Path $OutputDir 'search-50k.json')
    }

    Write-Output '[perf] Measuring cleanup preview...'
    $report.cleanupPreview = Invoke-PerfTool @('cleanup-preview') (Join-Path $OutputDir 'cleanup-preview.json')

    if (-not $SkipRetention) {
        Write-Output '[perf] Building 1.1 GB original-image fixture and measuring retention...'
        $report.retentionSetup = Invoke-PerfTool @('retention-setup', '--target-mb', '1100') (Join-Path $OutputDir 'retention-setup.json')
        $retentionCapBytes = 200L * 1024L * 1024L
        $report.retentionRun = Invoke-PerfTool @('retention-run', '--cap-bytes', "$retentionCapBytes") (Join-Path $OutputDir 'retention-run.json')
    }

    if ($IncludePackage) {
        $signingCert = Get-ChildItem Cert:\CurrentUser\My -ErrorAction SilentlyContinue | Where-Object { $_.Subject -eq 'CN=EnCopy Local Update Signing' -and $_.NotAfter -gt (Get-Date).AddYears(1) } | Select-Object -First 1
        if ($null -eq $signingCert) {
            Write-Output '[perf] Existing signing certificate not found; skipping package size measurement.'
        } else {
            Write-Output '[perf] Packing signed zip for package size with the existing signing certificate...'
            $zip = Join-Path $windowsRoot ("build\perf-" + [guid]::NewGuid().ToString('N') + ".zip")
            & powershell -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'make-package.ps1') -OutZip $zip -UseExistingSigningIdentity | Out-Host
            if ($LASTEXITCODE -eq 0) {
                if (Test-Path $zip) {
                    $zipItem = Get-Item $zip
                    $unpacked = 0L
                    Add-Type -AssemblyName System.IO.Compression.FileSystem -ErrorAction SilentlyContinue
                    $archive = [System.IO.Compression.ZipFile]::OpenRead($zip)
                    try { foreach ($entry in $archive.Entries) { $unpacked += $entry.Length } } finally { $archive.Dispose(); Remove-Item -LiteralPath $zip }
                    $report.package = [ordered]@{ zipBytes = $zipItem.Length; uncompressedBytes = $unpacked; zipMB = [math]::Round($zipItem.Length / 1MB, 2); uncompressedMB = [math]::Round($unpacked / 1MB, 2) }
                }
            }
        }
    }
}
finally {
    if (-not $KeepDevData) {
        Write-Output '[perf] Cleaning EnCopy Dev data...'
        Invoke-CleanDev
    } else {
        Stop-DevProcesses
    }
    Restore-ClipboardDataObject $clipboardBackup
}

$jsonPath = Join-Path $OutputDir 'perf-results.json'
$report | ConvertTo-Json -Depth 12 | Set-Content -Path $jsonPath -Encoding UTF8

function Format-MsList($Values) {
    if ($null -eq $Values -or $Values.Count -eq 0) { return '-' }
    return (($Values | ForEach-Object { [math]::Round([double]$_, 1) }) -join ', ')
}

$md = New-Object System.Collections.Generic.List[string]
$md.Add('# EnCopy Windows perf results')
$md.Add('')
$md.Add("Generated: $($report.generatedUtc)")
$md.Add("Machine: $($report.machine.os) build $($report.machine.build); $($report.machine.cpu); $($report.machine.logicalCores) cores; $($report.machine.memoryGB) GB; .NET $($report.machine.dotnet)")
$md.Add('')
$md.Add('| Measurement | Median / value | Runs |')
$md.Add('| --- | ---: | --- |')
if ($report.startupEmpty) {
    $md.Add("| Startup empty first run (ms) | $([math]::Round($report.startupEmpty.firstRunMedianMs,1)) | $(Format-MsList $report.startupEmpty.firstRunMs) |")
    $md.Add("| Startup empty repeat run (ms) | $([math]::Round($report.startupEmpty.repeatRunMedianMs,1)) | $(Format-MsList $report.startupEmpty.repeatRunMs) |")
}
if ($report.startupLarge) {
    $md.Add("| Startup large first run (ms) | $([math]::Round($report.startupLarge.firstRunMedianMs,1)) | $(Format-MsList $report.startupLarge.firstRunMs) |")
    $md.Add("| Startup large repeat run (ms) | $([math]::Round($report.startupLarge.repeatRunMedianMs,1)) | $(Format-MsList $report.startupLarge.repeatRunMs) |")
}
if ($report.idleHiddenLine) {
    $md.Add("| Post-readiness settle CPU before quiet idle (ms) | $($report.idleHiddenLine.settle.cpuMs) | settle seconds $($report.idleHiddenLine.settle.seconds) |")
    $md.Add("| Idle hidden CPU over $($report.idleHiddenLine.seconds)s (ms) | $($report.idleHiddenLine.cpuMs) | once |")
}
if ($report.search10k) {
    foreach ($r in $report.search10k.results) { $md.Add("| Search $ItemCount '$($r.query)' (ms) | $($r.medianMs) | $($r.timesMs -join ', ') |") }
}
if ($report.search50k) {
    foreach ($r in $report.search50k.results) { $md.Add("| Search $LargeItemCount '$($r.query)' (ms) | $($r.medianMs) | $($r.timesMs -join ', ') |") }
}
if ($report.ingest) {
    foreach ($r in $report.ingest.results) { $md.Add("| Ingest $($r.kind) | $($r.elapsedMs) ms | bytes/items $($r.bytes), skipped=$($r.skippedByProductLimit) |") }
}
if ($report.cleanupPreview) { $md.Add("| Cleanup preview (ms) | $($report.cleanupPreview.elapsedMs) | candidates $($report.cleanupPreview.candidates) |") }
if ($report.retentionRun) { $md.Add("| Retention run (ms) | $($report.retentionRun.elapsedMs) | shrunk $($report.retentionRun.shrunk) |") }
if ($report.package) { $md.Add("| Package zip / uncompressed (MB) | $($report.package.zipMB) / $($report.package.uncompressedMB) | - |") }
$md.Add('')
$md.Add('Notes:')
foreach ($note in $report.notes) { $md.Add("- $note") }
$mdPath = Join-Path $OutputDir 'perf-results.md'
$md | Set-Content -Path $mdPath -Encoding UTF8

Write-Output "[perf] Wrote $jsonPath"
Write-Output "[perf] Wrote $mdPath"


