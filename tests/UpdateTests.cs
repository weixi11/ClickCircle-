using System;
using System.Diagnostics;
using System.IO;
using ClickCircle;

// 在线更新：版本比较、标签解析、隔离目录中的更新脚本执行（不访问网络）。
internal static class UpdateTests
{
    private static int checkedCases;

    private static void Expect(bool condition, string description)
    {
        if (!condition)
            throw new Exception("Failed: " + description);
        ++checkedCases;
    }

    private static int RunHelper(string stage, string target, int pid, DateTime started)
    {
        string helper = UpdateService.CreateHelper(stage, target, Path.Combine(target, "missing-editor.exe"),
            pid, started);
        Expect(File.Exists(helper), "生成更新脚本");
        using (Process process = UpdateService.StartHelper(helper, 300))
        {
            if (!process.WaitForExit(10000))
                throw new TimeoutException("Update helper did not finish.");
            return process.ExitCode;
        }
    }

    private static void CheckUpdateFiles()
    {
        string root = Path.Combine(Path.GetTempPath(),
            "ClickCircle-UpdateTest-" + Guid.NewGuid().ToString("N"));
        string stage = Path.Combine(root, "下载 [stage]");
        string target = Path.Combine(root, "安装 [target]'s");
        Directory.CreateDirectory(target);
        try
        {
            foreach (string file in UpdateService.FileNames)
                File.WriteAllText(Path.Combine(target, file), "old");

            Directory.CreateDirectory(stage);
            foreach (string file in UpdateService.FileNames)
                File.WriteAllText(Path.Combine(stage, file), "new");

            using (Process current = Process.GetCurrentProcess())
            {
                DateTime started = current.StartTime.ToUniversalTime();
                Expect(RunHelper(stage, target, current.Id, started) == UpdateService.EditorStillOpen,
                    "编辑器仍开着时，更新超时退出");
                Expect(!Directory.Exists(stage), "清理未使用的下载");
                foreach (string file in UpdateService.FileNames)
                    Expect(File.ReadAllText(Path.Combine(target, file)) == "old", "等待超时不替换 " + file);

                Directory.CreateDirectory(stage);
                Expect(RunHelper(stage, target, current.Id, started.AddDays(-1)) == UpdateService.EditorStillOpen,
                    "进程 ID 被复用时取消更新");
            }

            Directory.CreateDirectory(stage);
            File.WriteAllText(Path.Combine(stage, UpdateService.FileNames[0]), "partial");
            Expect(RunHelper(stage, target, Int32.MaxValue, DateTime.MinValue) == 1,
                "编辑器退出后，下载缺文件时触发回滚");
            foreach (string file in UpdateService.FileNames)
                Expect(File.ReadAllText(Path.Combine(target, file)) == "old", "回滚还原 " + file);

            Directory.CreateDirectory(stage);
            foreach (string file in UpdateService.FileNames)
                File.WriteAllText(Path.Combine(stage, file), "new");
            Expect(RunHelper(stage, target, Int32.MaxValue, DateTime.MinValue) == 0,
                "编辑器退出后允许替换");
            foreach (string file in UpdateService.FileNames)
                Expect(File.ReadAllText(Path.Combine(target, file)) == "new", "正确替换 " + file);
        }
        finally
        {
            UpdateService.DiscardDownload(stage);
            foreach (string file in UpdateService.FileNames)
                File.Delete(Path.Combine(target, file));
            Directory.Delete(target);
            if (!Directory.Exists(stage)) Directory.Delete(root);
        }
    }

    public static int Main()
    {
        try
        {
            int major, minor, patch;
            Expect(UpdateService.TryParseVersion("v1.6.5", out major, out minor, out patch) &&
                major == 1 && minor == 6 && patch == 5, "解析 v1.6.5");
            Expect(UpdateService.TryParseVersion("1.10.0", out major, out minor, out patch) &&
                minor == 10, "解析 1.10.0");
            Expect(!UpdateService.TryParseVersion("main", out major, out minor, out patch),
                "拒绝非版本标签");
            Expect(!UpdateService.TryParseVersion("", out major, out minor, out patch),
                "拒绝空标签");

            Expect(UpdateService.CompareVersions("v1.6.6", "1.6.5") > 0, "新版本大于旧版本");
            Expect(UpdateService.CompareVersions("1.6.5", "v1.6.5") == 0, "忽略 v 前缀");
            Expect(UpdateService.CompareVersions("1.10.0", "1.9.9") > 0, "按数字而不是字符串比较");
            Expect(UpdateService.CompareVersions("1.6.5", "1.6.6") < 0, "旧版本小于新版本");
            Expect(UpdateService.CompareVersions("bad", "bad") == 0, "两个无效版本视为相等");

            const string json =
                "[{\"name\":\"v1.6.4\"},{\"name\":\"v1.6.5\"},{\"name\":\"main\"},{\"name\":\"v1.10.0\"}]";
            Expect(UpdateService.FindLatestTag(json) == "v1.10.0", "挑出版本最大的标签");
            Expect(UpdateService.FindLatestTag("[]") == null, "空标签列表");
            Expect(UpdateService.FindLatestTag(null) == null, "空 JSON");
            Expect(UpdateService.FindLatestTag("[{\"name\":\"main\"}]") == null, "只有非版本标签");

            Expect(UpdateService.ParseVersionFile("v1.6.6\n") == "v1.6.6", "解析 version.txt");
            Expect(UpdateService.ParseVersionFile("\uFEFFv1.6.6") == "v1.6.6", "忽略 BOM");
            Expect(UpdateService.ParseVersionFile("# 注释\n\n1.6.6\n") == "1.6.6", "忽略注释与空行");
            Expect(UpdateService.ParseVersionFile("not-a-version") == null, "拒绝无效版本文件");
            Expect(UpdateService.ParseVersionFile("") == null, "空版本文件");

            CheckUpdateFiles();

            Console.WriteLine("Update: " + checkedCases + " cases passed.");
            return 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine(exception);
            return 1;
        }
    }
}
