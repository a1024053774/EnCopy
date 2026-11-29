using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Threading;

namespace EnCopy;

public sealed record UpdateRelease(string Version, string Notes, string DownloadUrl, bool Prerelease);

public enum UpdateCheckState { Idle, Checking, UpToDate, Available, Installing, Failed }

/// <summary>
/// Windows 应用内更新。Release 检索遍历列表并只认 EnCopy-windows-x64.zip，
/// 因此纯 Mac 最新发布不会挡住 Windows 预发布或合并发布；安装前校验版本与同一签名公钥。
/// </summary>
public sealed class WindowsUpdater
{
    public static readonly WindowsUpdater Shared = new();
    public const string AssetName = "EnCopy-windows-x64.zip";
    public const string ReleasesFeed = "https://api.github.com/repos/a1024053774/EnCopy/releases";
    public const string ReleasesPage = "https://github.com/a1024053774/EnCopy/releases";
    public static readonly TimeSpan CheckEvery = TimeSpan.FromHours(1);

    private readonly HttpClient _http = new();
    private DispatcherTimer? _timer;
    private AppSettings? _settings;
    private Action? _saveSettings;
    private Func<bool>? _canRestartNow;

    public UpdateCheckState State { get; private set; } = UpdateCheckState.Idle;
    public UpdateRelease? Available { get; private set; }
    public string? FailureMessage { get; private set; }
    public event Action? Changed;

    public static bool IsOffered => !AppIdentity.IsDev;

    public void Configure(AppSettings settings, Action saveSettings, Func<bool> canRestartNow)
    {
        _settings = settings;
        _saveSettings = saveSettings;
        _canRestartNow = canRestartNow;
    }

    public void Start()
    {
        if (!IsOffered || _timer is not null) return;
        _timer = new DispatcherTimer { Interval = CheckEvery };
        _timer.Tick += async (_, _) => await TickAsync();
        _timer.Start();
        var startTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(8) };
        startTimer.Tick += async (_, _) =>
        {
            startTimer.Stop();
            await CheckAsync(manual: false);
        };
        startTimer.Start();
    }

    private async Task TickAsync()
    {
        if (Available is { } rel && _settings?.AutoUpdate == true && (_canRestartNow?.Invoke() != false))
        {
            await InstallAsync(rel, manual: false);
            return;
        }
        await CheckAsync(manual: false);
    }

    public async Task CheckAsync(bool manual)
    {
        if (!IsOffered || State is UpdateCheckState.Checking or UpdateCheckState.Installing) return;
        SetState(UpdateCheckState.Checking);
        try
        {
            var feed = Environment.GetEnvironmentVariable("ENCOPY_UPDATE_FEED") ?? ReleasesFeed;
            using var req = new HttpRequestMessage(HttpMethod.Get, feed);
            req.Headers.TryAddWithoutValidation("Accept", "application/vnd.github+json");
            req.Headers.TryAddWithoutValidation("User-Agent", "EnCopy-Windows-Updater");
            using var resp = await _http.SendAsync(req);
            if (!resp.IsSuccessStatusCode) throw new InvalidOperationException("feed");
            var json = await resp.Content.ReadAsStringAsync();
            var release = ParseReleaseList(json);
            if (release is not null && IsNewer(release.Version, CurrentVersion()))
            {
                Available = release;
                SetState(UpdateCheckState.Available);
                if (_settings?.AutoUpdate == true && (_canRestartNow?.Invoke() != false)) await InstallAsync(release, manual: false);
            }
            else
            {
                Available = null;
                SetState(UpdateCheckState.UpToDate);
            }
        }
        catch
        {
            SetState(UpdateCheckState.Failed, manual ? Localization.L("Couldn't reach GitHub") : null);
        }
    }

    public async Task ConfirmAndInstallAsync()
    {
        if (Available is not { } release) return;
        var notes = WhatsNew(release.Notes);
        if (notes.Length > 800) notes = notes[..800] + "…";
        var text = string.Join("\n\n", new[] { notes, Localization.L("EnCopy will quit and open again.") }.Where(s => !string.IsNullOrWhiteSpace(s)));
        var result = MessageBox.Show(
            text,
            Localization.Format("Update EnCopy to {0}?", release.Version),
            MessageBoxButton.OKCancel,
            MessageBoxImage.Information);
        if (result == MessageBoxResult.OK) await InstallAsync(release, manual: true);
    }

    public async Task InstallAsync(UpdateRelease release, bool manual)
    {
        if (State == UpdateCheckState.Installing) return;
        SetState(UpdateCheckState.Installing);
        try
        {
            var currentExe = Environment.ProcessPath ?? throw new InvalidOperationException("process path");
            var installDir = Path.GetDirectoryName(currentExe)!;
            var work = Path.Combine(Path.GetTempPath(), "encopy-update-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(work);
            var zip = Path.Combine(work, AssetName);
            using var resp = await _http.GetAsync(release.DownloadUrl);
            if (!resp.IsSuccessStatusCode) throw new InvalidOperationException("download");
            await using (var input = await resp.Content.ReadAsStreamAsync())
            await using (var output = File.Create(zip)) await input.CopyToAsync(output);
            var staged = Path.Combine(work, "staged");
            ExtractPackage(zip, staged);
            VerifyPackage(staged, currentExe, CurrentVersion());
            try
            {
                var probe = Path.Combine(installDir, ".update-write-test");
                File.WriteAllText(probe, "probe");
                File.Delete(probe);
            }
            catch
            {
                throw new InvalidOperationException("EnCopy couldn't replace itself where it is");
            }
            var script = Path.Combine(work, "replace.ps1");
            WriteReplacementScript(script, staged, installDir, Environment.ProcessId);
            Process.Start(new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{script}\"",
                UseShellExecute = false,
                CreateNoWindow = true
            });
            Application.Current?.Dispatcher.BeginInvoke(new Action(() => Application.Current?.Shutdown()));
        }
        catch (Exception ex)
        {
            SetState(UpdateCheckState.Failed, ex.Message);
            if (manual)
            {
                var answer = MessageBox.Show(
                    ex.Message + "\n\n" + Localization.L("This copy is unchanged. You can download the new version from the releases page."),
                    Localization.L("EnCopy wasn't updated"),
                    MessageBoxButton.OKCancel,
                    MessageBoxImage.Error);
                if (answer == MessageBoxResult.OK) Process.Start(new ProcessStartInfo { FileName = ReleasesPage, UseShellExecute = true });
            }
        }
    }

    private void SetState(UpdateCheckState state, string? failure = null)
    {
        State = state;
        FailureMessage = failure;
        if (state is not UpdateCheckState.Available and not UpdateCheckState.Installing) Available = null;
        Changed?.Invoke();
    }

    public static string CurrentVersion()
    {
        var path = Environment.ProcessPath;
        if (!string.IsNullOrEmpty(path) && File.Exists(path))
        {
            var info = FileVersionInfo.GetVersionInfo(path);
            var raw = !string.IsNullOrWhiteSpace(info.ProductVersion) ? info.ProductVersion : info.FileVersion;
            return NormalizeVersion(raw ?? "0");
        }
        return "0";
    }

    public static UpdateRelease? ParseReleaseList(string json)
    {
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Array) return null;
        foreach (var rel in doc.RootElement.EnumerateArray())
        {
            if (rel.TryGetProperty("draft", out var draft) && draft.GetBoolean()) continue;
            string? tag = rel.TryGetProperty("tag_name", out var tagEl) ? tagEl.GetString() : null;
            if (string.IsNullOrWhiteSpace(tag)) continue;
            string? url = null;
            if (rel.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
            {
                foreach (var asset in assets.EnumerateArray())
                {
                    if (asset.TryGetProperty("name", out var name) && name.GetString() == AssetName &&
                        asset.TryGetProperty("browser_download_url", out var urlEl))
                    {
                        url = urlEl.GetString();
                        break;
                    }
                }
            }
            if (url is null) continue;
            var notes = rel.TryGetProperty("body", out var body) ? body.GetString() ?? "" : "";
            bool prerelease = rel.TryGetProperty("prerelease", out var pre) && pre.GetBoolean();
            return new UpdateRelease(NormalizeVersion(tag), notes, url, prerelease);
        }
        return null;
    }

    public static bool IsNewer(string version, string other)
    {
        var a = VersionParts(version); var b = VersionParts(other);
        for (int i = 0; i < Math.Max(a.Count, b.Count); i++)
        {
            int x = i < a.Count ? a[i] : 0, y = i < b.Count ? b[i] : 0;
            if (x != y) return x > y;
        }
        return false;
    }

    public static string NormalizeVersion(string version)
    {
        var parts = VersionParts(version);
        while (parts.Count > 3) parts.RemoveAt(parts.Count - 1);
        return string.Join('.', parts);
    }

    private static List<int> VersionParts(string version)
    {
        var v = version.Trim().TrimStart('v', 'V').Split('+')[0].Split('-')[0];
        return v.Split('.', StringSplitOptions.RemoveEmptyEntries).Select(p =>
        {
            var digits = new string(p.TakeWhile(char.IsDigit).ToArray());
            return int.TryParse(digits, out var n) ? n : 0;
        }).ToList();
    }

    public static string WhatsNew(string notes)
    {
        var lines = new List<string>();
        int headings = 0;
        foreach (var raw in notes.Replace("\r\n", "\n").Split('\n'))
        {
            var trimmed = raw.Trim();
            if (trimmed == "---") break;
            if (trimmed.StartsWith('#'))
            {
                headings++;
                if (headings > 1) break;
                continue;
            }
            lines.Add(raw.Replace("**", ""));
        }
        return string.Join('\n', lines).Trim();
    }

    public static void ExtractPackage(string zipPath, string targetDir)
    {
        if (Directory.Exists(targetDir)) Directory.Delete(targetDir, recursive: true);
        ZipFile.ExtractToDirectory(zipPath, targetDir);
        if (!File.Exists(Path.Combine(targetDir, "EnCopy.exe"))) throw new InvalidOperationException("The download has no EnCopy in it");
    }

    public static void VerifyPackage(string stagedDir, string currentExe, string currentVersion)
    {
        var newExe = Path.Combine(stagedDir, "EnCopy.exe");
        if (!File.Exists(newExe)) throw new InvalidOperationException("The download has no EnCopy in it");
        var info = FileVersionInfo.GetVersionInfo(newExe);
        var version = NormalizeVersion(!string.IsNullOrWhiteSpace(info.ProductVersion) ? info.ProductVersion! : info.FileVersion ?? "0");
        if (!IsNewer(version, currentVersion)) throw new InvalidOperationException("The download is not newer than this copy");
        var currentSig = Authenticode.Inspect(currentExe);
        var newSig = Authenticode.Inspect(newExe);
        if (!currentSig.IsCryptographicallyValid || !newSig.IsCryptographicallyValid ||
            !string.Equals(currentSig.PublicKeyFingerprint, newSig.PublicKeyFingerprint, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("The download's signature doesn't match this copy");
        }
    }

    public static void WriteReplacementScript(string scriptPath, string stagedDir, string installDir, int pid)
    {
        var exe = Path.Combine(installDir, "EnCopy.exe");
        var workDir = Path.GetDirectoryName(stagedDir) ?? stagedDir;
        var script = "$ErrorActionPreference = 'Stop'\n" +
            $"while (Get-Process -Id {pid} -ErrorAction SilentlyContinue) {{ Start-Sleep -Milliseconds 250 }}\n" +
            $"robocopy '{stagedDir}' '{installDir}' /MIR /NFL /NDL /NJH /NJS /NP | Out-Null\n" +
            $"Start-Process -FilePath '{exe}'\n" +
            "Start-Sleep -Seconds 2\n" +
            $"Remove-Item -Recurse -Force -ErrorAction SilentlyContinue '{workDir}'\n";
        File.WriteAllText(scriptPath, script, Encoding.UTF8);
    }
}

public sealed record AuthenticodeInfo(bool IsCryptographicallyValid, string PublicKeyFingerprint, int TrustStatus);

public static class Authenticode
{
    private static readonly Guid GenericVerifyV2 = new("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");

    public static AuthenticodeInfo Inspect(string path)
    {
        int status = VerifyTrust(path);
        bool digestValid = status == 0 || unchecked((uint)status) == 0x800B0109u; // 有效或仅自签名根不受信任；坏摘要是别的错误。
        try
        {
#pragma warning disable SYSLIB0057 // 目前没有不从签名文件重建证书加载器的等价 API；这里只提取嵌入证书。
            var cert = new X509Certificate2(X509Certificate.CreateFromSignedFile(path));
#pragma warning restore SYSLIB0057
            var hash = Convert.ToHexString(SHA256.HashData(cert.GetPublicKey()));
            return new AuthenticodeInfo(digestValid, hash, status);
        }
        catch
        {
            return new AuthenticodeInfo(false, "", status);
        }
    }

    private static int VerifyTrust(string path)
    {
        var fileInfo = new WINTRUST_FILE_INFO
        {
            cbStruct = Marshal.SizeOf<WINTRUST_FILE_INFO>(),
            pcwszFilePath = Path.GetFullPath(path),
            hFile = IntPtr.Zero,
            pgKnownSubject = IntPtr.Zero
        };
        IntPtr filePtr = Marshal.AllocHGlobal(Marshal.SizeOf<WINTRUST_FILE_INFO>());
        try
        {
            Marshal.StructureToPtr(fileInfo, filePtr, false);
            var data = new WINTRUST_DATA
            {
                cbStruct = Marshal.SizeOf<WINTRUST_DATA>(),
                pPolicyCallbackData = IntPtr.Zero,
                pSIPClientData = IntPtr.Zero,
                dwUIChoice = 2,
                fdwRevocationChecks = 0,
                dwUnionChoice = 1,
                dwStateAction = 0,
                hWVTStateData = IntPtr.Zero,
                pwszURLReference = null,
                dwProvFlags = 0,
                dwUIContext = 0,
                pSignatureSettings = IntPtr.Zero,
                pFile = filePtr
            };
            var action = GenericVerifyV2;
            return WinVerifyTrust(new IntPtr(-1), ref action, ref data);
        }
        finally
        {
            Marshal.FreeHGlobal(filePtr);
        }
    }

    [DllImport("wintrust.dll", ExactSpelling = true, SetLastError = false, CharSet = CharSet.Unicode)]
    private static extern int WinVerifyTrust(IntPtr hwnd, ref Guid pgActionID, ref WINTRUST_DATA pWVTData);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WINTRUST_FILE_INFO
    {
        public int cbStruct;
        public string pcwszFilePath;
        public IntPtr hFile;
        public IntPtr pgKnownSubject;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WINTRUST_DATA
    {
        public int cbStruct;
        public IntPtr pPolicyCallbackData;
        public IntPtr pSIPClientData;
        public uint dwUIChoice;
        public uint fdwRevocationChecks;
        public uint dwUnionChoice;
        public IntPtr pFile;
        public uint dwStateAction;
        public IntPtr hWVTStateData;
        public string? pwszURLReference;
        public uint dwProvFlags;
        public uint dwUIContext;
        public IntPtr pSignatureSettings;
    }
}
