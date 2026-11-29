using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace ClickCircle
{
    /// <summary>
    /// 基于 GitHub 公共仓库的版本检查与更新包下载。
    /// 只读公开数据，不携带任何凭据；下载完成后由独立进程等待编辑器退出再替换文件。
    /// </summary>
    public static class UpdateService
    {
        public const string Repository = "weixi11/ClickCircle-";
        private const string ApiUrl = "https://api.github.com/repos/" + Repository;
        private const string RawUrl = "https://raw.githubusercontent.com/" + Repository + "/";
        private const string VersionFileUrl = RawUrl + "main/version.txt";

        public static readonly string[] FileNames =
            { "ClickCircle.pvp", "ClickCircle.Core.dll", "PDFXEdit.dll" };
        public const int EditorStillOpen = 2;
        private const string HelperName = "apply-update.ps1";

        private static readonly Regex TagNamePattern =
            new Regex("\"name\"\\s*:\\s*\"([^\"]+)\"", RegexOptions.Compiled);
        private static readonly Regex VersionPattern =
            new Regex("^[vV]?(\\d+)\\.(\\d+)\\.(\\d+)$", RegexOptions.Compiled);

        /// <summary>把 "v1.6.6" 解析成三段数字；失败返回 false。</summary>
        public static bool TryParseVersion(string text, out int major, out int minor, out int patch)
        {
            major = 0; minor = 0; patch = 0;
            if (String.IsNullOrWhiteSpace(text))
                return false;
            Match match = VersionPattern.Match(text.Trim());
            if (!match.Success)
                return false;
            major = Int32.Parse(match.Groups[1].Value);
            minor = Int32.Parse(match.Groups[2].Value);
            patch = Int32.Parse(match.Groups[3].Value);
            return true;
        }

        /// <summary>比较两个版本；left 大于 right 返回正数，相等返回 0。</summary>
        public static int CompareVersions(string left, string right)
        {
            int a, b, c, d, e, f;
            bool hasLeft = TryParseVersion(left, out a, out b, out c);
            bool hasRight = TryParseVersion(right, out d, out e, out f);
            if (!hasLeft && !hasRight) return 0;
            if (!hasLeft) return -1;
            if (!hasRight) return 1;
            if (a != d) return a < d ? -1 : 1;
            if (b != e) return b < e ? -1 : 1;
            if (c != f) return c < f ? -1 : 1;
            return 0;
        }

        /// <summary>从 tags API 的 JSON 中挑出版本号最大的标签；没有可用标签返回 null。</summary>
        public static string FindLatestTag(string json)
        {
            if (String.IsNullOrEmpty(json))
                return null;
            string best = null;
            foreach (Match match in TagNamePattern.Matches(json))
            {
                string name = match.Groups[1].Value;
                if (!VersionPattern.IsMatch(name))
                    continue;
                if (best == null || CompareVersions(name, best) > 0)
                    best = name;
            }
            return best;
        }

        /// <summary>从 version.txt 里取出版本标签；忽略空行、注释和 BOM。</summary>
        public static string ParseVersionFile(string text)
        {
            if (String.IsNullOrEmpty(text))
                return null;
            foreach (string rawLine in text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string line = rawLine.Trim().TrimStart('\uFEFF');
                if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
                    continue;
                return VersionPattern.IsMatch(line) ? line : null;
            }
            return null;
        }

        /// <summary>
        /// 查询最新版本：优先读 raw 上的 version.txt（不受 API 限流），失败再回退到 tags API。
        /// </summary>
        public static string GetLatestTag(out string error)
        {
            string text = GetText(VersionFileUrl, out error);
            if (text != null)
            {
                string tag = ParseVersionFile(text);
                if (tag != null)
                    return tag;
                error = "version.txt 内容不是有效版本号";
                return null;
            }
            string json = GetText(ApiUrl + "/tags?per_page=100", out error);
            if (json == null)
                return null;
            string latest = FindLatestTag(json);
            if (latest == null)
                error = "没有可用的版本标签";
            return latest;
        }

        /// <summary>把指定标签下的三个发行文件下载到 directory。</summary>
        public static bool Download(string tag, string directory, out string error)
        {
            error = null;
            if (String.IsNullOrWhiteSpace(tag))
            {
                error = "版本号为空";
                return false;
            }
            Directory.CreateDirectory(directory);
            foreach (string name in FileNames)
            {
                string url = RawUrl + Uri.EscapeDataString(tag) + "/dist/" + Uri.EscapeDataString(name);
                byte[] data = GetBytes(url, out error);
                if (data == null)
                    return false;
                if (data.Length < 1024)
                {
                    error = name + " 下载内容不完整";
                    return false;
                }
                File.WriteAllBytes(Path.Combine(directory, name), data);
            }
            return true;
        }

        /// <summary>生成等待编辑器正常退出、备份并替换文件的脚本。</summary>
        public static string CreateHelper(string stageDirectory, string pluginDirectory,
            string editorPath, int processId, DateTime processStartedUtc)
        {
            string helperPath = Path.Combine(stageDirectory, HelperName);
            StringBuilder text = new StringBuilder();
            text.AppendLine("param([ValidateRange(1,30000)][int] $WaitMilliseconds = 30000)");
            text.AppendLine("$ErrorActionPreference = 'Stop'");
            text.AppendLine("$target = " + PowerShellPath(pluginDirectory));
            text.AppendLine("$exe = " + PowerShellPath(editorPath));
            text.AppendLine("$editorId = " + processId);
            text.AppendLine("$expectedStart = [long]" + processStartedUtc.Ticks);
            text.AppendLine("$files = @('" + String.Join("','", FileNames) + "')");
            text.AppendLine("$stillOpen = " + EditorStillOpen);
            text.AppendLine(@"
$stage = $PSScriptRoot
$backup = [IO.Path]::Combine($stage, 'backup')
$log = [IO.Path]::Combine([IO.Path]::GetTempPath(), 'ClickCircle-update.log')
$keepBackup = $false
function Write-UpdateLog($message) {
    try { [IO.File]::AppendAllText($log, (Get-Date -Format o) + ' ' + $message + [Environment]::NewLine) }
    catch { }
}
function Copy-UpdateSet($from, $to) {
    foreach ($file in $files) {
        [IO.File]::Copy([IO.Path]::Combine($from, $file), [IO.Path]::Combine($to, $file), $true)
    }
}
try {
    $editor = $null
    try { $editor = [Diagnostics.Process]::GetProcessById($editorId) }
    catch [ArgumentException] { }
    if ($null -ne $editor) {
        try {
            if (!$editor.HasExited) {
                if ($editor.StartTime.ToUniversalTime().Ticks -ne $expectedStart -or
                    !$editor.WaitForExit($WaitMilliseconds)) {
                    Write-UpdateLog ('Update canceled: editor did not exit or PID changed: ' + $editorId)
                    exit $stillOpen
                }
            }
        } finally { $editor.Dispose() }
    }

    [IO.Directory]::CreateDirectory($backup) | Out-Null
    Copy-UpdateSet $target $backup
    try {
        Copy-UpdateSet $stage $target
    } catch {
        Write-UpdateLog ('Replacing files failed: ' + $_.Exception.Message)
        $keepBackup = $true
        Copy-UpdateSet $backup $target
        $keepBackup = $false
        if ([IO.File]::Exists($exe)) { Start-Process -FilePath $exe -WorkingDirectory ([IO.Path]::GetDirectoryName($exe)) }
        exit 1
    }
    if ([IO.File]::Exists($exe)) { Start-Process -FilePath $exe -WorkingDirectory ([IO.Path]::GetDirectoryName($exe)) }
    Write-UpdateLog 'Replaced plugin files'
    exit 0
} catch {
    Write-UpdateLog ('Update failed: ' + $_.Exception.Message + '; backup: ' + $backup)
    exit 1
} finally {
    foreach ($file in $files) {
        try { [IO.File]::Delete([IO.Path]::Combine($stage, $file)) } catch { }
        if (!$keepBackup) {
            try { [IO.File]::Delete([IO.Path]::Combine($backup, $file)) } catch { }
        }
    }
    if (!$keepBackup) { try { [IO.Directory]::Delete($backup, $false) } catch { } }
    try { [IO.File]::Delete($PSCommandPath) } catch { }
    try { [IO.Directory]::Delete($stage, $false) } catch { }
}");
            File.WriteAllText(helperPath, text.ToString(), new UTF8Encoding(true));
            return helperPath;
        }

        private static string PowerShellPath(string path)
        {
            var encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes(path));
            return "[Text.Encoding]::UTF8.GetString([Convert]::FromBase64String('" + encoded + "'))";
        }

        public static void DiscardDownload(string stageDirectory)
        {
            foreach (string file in FileNames)
            {
                try { File.Delete(Path.Combine(stageDirectory, file)); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            try { File.Delete(Path.Combine(stageDirectory, HelperName)); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            try { Directory.Delete(stageDirectory, false); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        /// <summary>以隐藏窗口启动更新脚本，调用方负责等待和释放进程。</summary>
        public static Process StartHelper(string helperPath, int waitMilliseconds = 30000)
        {
            string powershell = Path.Combine(Environment.SystemDirectory,
                @"WindowsPowerShell\v1.0\powershell.exe");
            var info = new ProcessStartInfo(powershell,
                "-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"" +
                helperPath + "\" -WaitMilliseconds " + waitMilliseconds);
            info.UseShellExecute = false;
            info.CreateNoWindow = true;
            info.WindowStyle = ProcessWindowStyle.Hidden;
            return Process.Start(info);
        }

        private static string GetText(string url, out string error)
        {
            byte[] data = GetBytes(url, out error);
            return data == null ? null : Encoding.UTF8.GetString(data);
        }

        private static byte[] GetBytes(string url, out string error)
        {
            error = null;
            try
            {
                try { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; }
                catch (NotSupportedException) { }
                HttpWebRequest request = (HttpWebRequest)WebRequest.Create(url);
                request.UserAgent = "ClickCircle/" + Plugin.VersionText;
                request.Timeout = 15000;
                request.ReadWriteTimeout = 30000;
                request.AutomaticDecompression = DecompressionMethods.GZip;
                using (HttpWebResponse response = (HttpWebResponse)request.GetResponse())
                using (Stream stream = response.GetResponseStream())
                {
                    if (stream == null)
                    {
                        error = "服务器返回空内容";
                        return null;
                    }
                    using (MemoryStream buffer = new MemoryStream())
                    {
                        stream.CopyTo(buffer);
                        return buffer.ToArray();
                    }
                }
            }
            catch (WebException exception)
            {
                HttpWebResponse response = exception.Response as HttpWebResponse;
                if (response == null)
                    error = exception.Message;
                else if (response.StatusCode == HttpStatusCode.Forbidden &&
                    response.Headers["X-RateLimit-Remaining"] == "0")
                    error = "GitHub 访问次数已用完，请稍后再试";
                else
                    error = "HTTP " + (int)response.StatusCode + " " + response.StatusDescription;
                return null;
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return null;
            }
        }
    }
}
