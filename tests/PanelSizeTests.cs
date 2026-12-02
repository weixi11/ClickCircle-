using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using ClickCircle;

// 面板可缩放的回归：边框可拖、客户区有下限、大小能存进设置并在重开后恢复。
internal static class PanelSizeTests
{
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    private static int checkedCases;

    [DllImport("user32.dll")]
    private static extern bool SetProcessDPIAware();

    private static void Expect(bool condition, string description)
    {
        if (!condition)
            throw new Exception("Failed: " + description);
        ++checkedCases;
    }

    private static void CheckDefaults()
    {
        Expect(StampPanel.MinimumPanelWidth < StampPanel.DefaultPanelWidth,
            "最小宽度小于默认宽度");
        Expect(StampPanel.MinimumPanelHeight < StampPanel.DefaultPanelHeight,
            "最小高度小于默认高度");
        using (StampPanel panel = new StampPanel())
        {
            Expect(panel.FormBorderStyle == FormBorderStyle.SizableToolWindow,
                "面板边框可拖动缩放且保持工具窗口样式");
            Expect(panel.MaximizeBox == false && panel.MinimizeBox == false,
                "不显示最大化与最小化按钮");
            Expect(panel.ShowInTaskbar == false, "不进入任务栏");
            Expect(panel.ClientSize.Width == StampPanel.DefaultPanelWidth &&
                panel.ClientSize.Height == StampPanel.CompactPanelHeight,
                "默认（历史关）客户区为 480 x 190，实际 " + panel.ClientSize);
            Expect(panel.MinimumSize.Width >= StampPanel.MinimumPanelWidth,
                "窗口最小宽度不小于客户区下限，实际 " + panel.MinimumSize);
            Expect(panel.Text == "取字连续圈注", "默认标题不带版本号");
            panel.SetVersion("9.8.7");
            Expect(panel.Text == "取字连续圈注 v9.8.7", "标题显示版本号，实际 " + panel.Text);
            panel.SetVersion("  ");
            Expect(panel.Text == "取字连续圈注 v9.8.7", "空版本号保持原标题");
        }
        using (StampPanel panel = new StampPanel(new PluginSettings { ShowHistory = true }))
        {
            Expect(panel.ClientSize.Width == StampPanel.DefaultPanelWidth &&
                panel.ClientSize.Height == StampPanel.DefaultPanelHeight,
                "打开历史时客户区为 480 x 566，实际 " + panel.ClientSize);
            Expect(panel.MinimumSize.Height >= StampPanel.MinimumPanelHeight,
                "打开历史时最小高度不小于 380，实际 " + panel.MinimumSize);
        }
        Expect(ClickCircle.Plugin.VersionText.Split('.').Length == 3,
            "插件版本文本为三段点分十进制，实际 " + ClickCircle.Plugin.VersionText);
    }

    private static void CheckApplySettings()
    {
        using (StampPanel panel = new StampPanel())
        {
            panel.ApplySettings(new PluginSettings { PanelWidth = 900, PanelHeight = 800, ShowHistory = true });
            Expect(panel.ClientSize.Width == 900 && panel.ClientSize.Height == 800,
                "按设置恢复客户区大小，实际 " + panel.ClientSize);

            panel.ApplySettings(new PluginSettings { PanelWidth = 100, PanelHeight = 100, ShowHistory = true });
            Expect(panel.ClientSize.Width >= StampPanel.MinimumPanelWidth &&
                panel.ClientSize.Height >= StampPanel.MinimumPanelHeight,
                "过小的设置被撑到客户区下限，实际 " + panel.ClientSize);

            panel.ClientSize = new Size(720, 640);
            Expect(panel.GetSettings().PanelWidth == 720 &&
                panel.GetSettings().PanelHeight == 640,
                "GetSettings 反映当前窗口大小");

            panel.ApplySettings(new PluginSettings { PanelWidth = 900, PanelHeight = 800 });
            Expect(panel.ClientSize.Width == 900 &&
                panel.ClientSize.Height == StampPanel.CompactPanelHeight,
                "历史关时按设置宽度打开但高度收成紧凑，实际 " + panel.ClientSize);
        }
    }

    private static void CheckSettingsRoundTrip()
    {
        string directory = Path.Combine(Path.GetTempPath(), "ClickCirclePanelSize-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, "settings.xml");
        try
        {
            PluginSettings saved = new PluginSettings { PanelWidth = 720, PanelHeight = 640, Separator = "-" };
            Expect(saved.Save(path), "保存含窗口大小的设置");
            PluginSettings restored = PluginSettings.Load(path);
            Expect(restored.PanelWidth == 720 && restored.PanelHeight == 640,
                "往返保留窗口大小，实际 " + restored.PanelWidth + " x " + restored.PanelHeight);
            Expect(restored.Separator == "-", "往返不影响其它设置");

            File.WriteAllText(path, "<CircleStampSettings><WidthMm>2</WidthMm>" +
                "<HeightMm>3</HeightMm><PickHotkey>F9</PickHotkey><Separator>/</Separator>" +
                "</CircleStampSettings>");
            PluginSettings legacy = PluginSettings.Load(path);
            Expect(legacy.PanelWidth == StampPanel.DefaultPanelWidth &&
                legacy.PanelHeight == StampPanel.DefaultPanelHeight,
                "旧设置没有窗口大小则用默认值");

            File.WriteAllText(path, "<CircleStampSettings><PanelWidth>99999</PanelWidth>" +
                "<PanelHeight>1</PanelHeight></CircleStampSettings>");
            PluginSettings clamped = PluginSettings.Load(path);
            Expect(clamped.PanelWidth == 4000, "过大的宽度被夹到 4000，实际 " + clamped.PanelWidth);
            Expect(clamped.PanelHeight == StampPanel.MinimumPanelHeight,
                "过小的高度被夹到下限，实际 " + clamped.PanelHeight);

            File.WriteAllText(path, "<CircleStampSettings><PanelWidth>0</PanelWidth>" +
                "<PanelHeight>-40</PanelHeight></CircleStampSettings>");
            PluginSettings invalid = PluginSettings.Load(path);
            Expect(invalid.PanelWidth == StampPanel.DefaultPanelWidth &&
                invalid.PanelHeight == StampPanel.DefaultPanelHeight,
                "非正数回落默认值");
        }
        finally
        {
            if (File.Exists(path))
                File.Delete(path);
            Directory.Delete(directory);
        }
    }

    private static void CheckLayout()
    {
        using (StampPanel panel = new StampPanel(new PluginSettings { ShowHistory = true }))
        {
            TextBox subject = (TextBox)panel.Controls.Find("Subject", true)[0];
            DataGridView grid = (DataGridView)panel.Controls.Find("SubjectHistory", true)[0];

            NumericUpDown[] numbers = new NumericUpDown[4];
            int found = 0;
            Collect<NumericUpDown>(panel, ref numbers, ref found);
            Expect(found == 3, "尺寸两个输入框加锁定段数输入框都在，实际 " + found);
            NumericUpDown width = null;
            NumericUpDown height = null;
            foreach (NumericUpDown input in numbers)
            {
                if (input == null) continue;
                if (input.AccessibleName == "椭圆宽度，毫米") width = input;
                if (input.AccessibleName == "椭圆高度，毫米") height = input;
            }
            Expect(width != null && height != null, "两个尺寸输入框都能找到");
            Expect(width.Width == height.Width, "宽高输入框等宽，实际 " +
                width.Width + " / " + height.Width);
            Expect(width.Width <= 140, "尺寸输入框不再拉满整行，实际 " + width.Width);
            Expect(subject.Width > width.Width * 2, "主题输入框明显宽于尺寸框，实际 " +
                subject.Width + " vs " + width.Width);
            Expect(panel.Controls.Count > 0 && panel.Width >= StampPanel.MinimumPanelWidth,
                "面板整体不小于下限");
            NumericUpDown lockInput = (NumericUpDown)panel.Controls.Find("LockedSegments", true)[0];
            Expect(lockInput != null && lockInput.Minimum == 0 && lockInput.Maximum >= 10,
                "锁定段数输入框在主页且范围合理");
            Expect(lockInput.Width <= 90, "锁定段数输入框不拉满整行，实际 " + lockInput.Width);

            panel.CreateControl();
            panel.Show();
            Application.DoEvents();
            Expect(grid.Height >= 100, "历史表格在默认尺寸下有可用高度，实际 " + grid.Height);
            Expect(grid.RowTemplate.Height >= panel.Font.Height + 10,
                "表格行高跟随字号，实际 " + grid.RowTemplate.Height +
                " 字体高 " + panel.Font.Height);
            panel.Hide();
        }
    }

    private static void CheckAutoCopyControl(bool skipClipboardWrite)
    {
        using (StampPanel panel = new StampPanel())
        {
            CheckBox autoCopy = (CheckBox)panel.Controls.Find("AutoCopyPicked", true)[0];
            Expect(autoCopy != null && !autoCopy.Checked && !panel.AutoCopyPicked,
                "自动复制默认关闭");
            autoCopy.Checked = true;
            Expect(panel.AutoCopyPicked, "勾选后 AutoCopyPicked 为真");
            if (!skipClipboardWrite)
            {
                panel.Subject = "V2K-12/0-10V";
                Expect(panel.CopySubjectToClipboard() && Clipboard.GetText() == "V2K-12/0-10V",
                    "主题复制到剪贴板，实际 " + Clipboard.GetText());
            }
            panel.Subject = String.Empty;
            Expect(!panel.CopySubjectToClipboard(), "空主题不写剪贴板");
        }
    }

    private static T Field<T>(StampPanel panel, string name)
    {
        return (T)typeof(StampPanel).GetField(name, PrivateInstance).GetValue(panel);
    }

    private static void CheckSettingsLayout()
    {
        using (StampPanel panel = new StampPanel())
        {
            panel.StartPosition = FormStartPosition.Manual;
            panel.Location = new Point(-4000, -4000);
            panel.Show();
            Button settings = Field<Button>(panel, "settingsButton");
            settings.PerformClick();
            Application.DoEvents();
            Expect(panel.ClientSize.Height >= StampPanel.MinimumPanelHeight, "紧凑主页打开设置会展开");

            Label status = Field<Label>(panel, "updateStatusLabel");
            TableLayoutPanel table = (TableLayoutPanel)status.Parent;
            Panel scrollArea = (Panel)table.Parent;
            Button update = Field<Button>(panel, "updateButton");
            Button hotkey = Field<Button>(panel, "hotkeyButton");
            NumericUpDown width = Field<NumericUpDown>(panel, "widthInput");
            NumericUpDown height = Field<NumericUpDown>(panel, "heightInput");
            ComboBox separator = Field<ComboBox>(panel, "separatorInput");
            Expect(separator.Width >= 100 && separator.Width <= 220,
                "分隔符下拉框宽度收敛，实际 " + separator.Width);
            CheckSettingsTextFit(table, scrollArea);
            Expect(!scrollArea.VerticalScroll.Visible && !scrollArea.HorizontalScroll.Visible,
                "默认尺寸下设置项和版本行全部可见");

            panel.ClientSize = new Size(StampPanel.MinimumPanelWidth, StampPanel.MinimumPanelHeight);
            Application.DoEvents();
            CheckSettingsTextFit(table, scrollArea);
            Expect(scrollArea.VerticalScroll.Visible && !scrollArea.HorizontalScroll.Visible,
                "最小尺寸下只需要垂直滚动");
            Expect(width.PointToScreen(Point.Empty).X == height.PointToScreen(Point.Empty).X ||
                width.PointToScreen(Point.Empty).Y == height.PointToScreen(Point.Empty).Y,
                "两组尺寸同行或垂直对齐");

            int updateWidth = update.Width;
            foreach (string state in new[] { "检查中…", "下载中…", "等待退出…", "检查更新" })
            {
                panel.SetUpdateState(state, state == "检查更新");
                Expect(update.Width == updateWidth && update.Width >= update.PreferredSize.Width,
                    "更新按钮切换状态时仍完整显示且宽度不变：" + state);
            }
            hotkey.PerformClick();
            Expect(hotkey.Width >= hotkey.PreferredSize.Width, "窄窗可完整显示录入快捷键提示");
            Expect(panel.HandleHotkeyKey(Keys.Escape), "可取消快捷键录入");
            panel.SetUpdateStatus("检查更新失败。请检查网络连接，或稍后重试。需要更多详情时可以打开插件日志查看具体错误。", true);
            scrollArea.ScrollControlIntoView(status);
            Application.DoEvents();
            Expect(status.Visible && status.Height > status.Font.Height * 2,
                "窄窗的更新提示能换行");
            Expect(status.Bottom <= -scrollArea.AutoScrollPosition.Y + scrollArea.ClientSize.Height,
                "滚动可到达完整的更新提示");
            panel.SetUpdateStatus(String.Empty);
            Expect(!status.Visible, "无更新消息时隐藏提示行");

            CheckBox history = Field<CheckBox>(panel, "historyCheckBox");
            history.Checked = true;
            history.Checked = false;
            Expect(panel.ClientSize.Height >= StampPanel.MinimumPanelHeight, "在设置页关闭历史仍保持可用高度");
            typeof(StampPanel).GetMethod("ShowSettings", PrivateInstance)
                .Invoke(panel, new object[] { false });
            Expect(panel.ClientSize.Height == StampPanel.CompactPanelHeight && settings.Visible,
                "返回无历史的主页后恢复紧凑高度及设置入口");
        }
    }

    private static void CheckSettingsTextFit(Control parent, Panel viewport)
    {
        int right = viewport.PointToScreen(Point.Empty).X + viewport.ClientSize.Width;
        foreach (Control control in parent.Controls)
        {
            if (!control.Visible) continue;
            if ((control is Label && ((Label)control).AutoSize) ||
                (control is Button && ((Button)control).AutoSize) || control is CheckBox)
            {
                Expect(control.Width >= control.PreferredSize.Width &&
                    control.PointToScreen(new Point(control.Width, 0)).X <= right,
                    "设置文字完整显示：" + control.Text);
            }
            CheckSettingsTextFit(control, viewport);
        }
    }
    private static void CheckPickHintPlacement()
    {
        Size hint = new Size(130, 24);
        Point placed = PickHintPlacement.NearCursor(new Point(960, 540),
            hint, new Rectangle(0, 0, 1920, 1040));
        Expect(placed.X == 960 + PickHintPlacement.OffsetX &&
            placed.Y == 540 + PickHintPlacement.OffsetY,
            "取字提示显示在鼠标右下，实际 " + placed);

        Point flipped = PickHintPlacement.NearCursor(new Point(1850, 1030),
            hint, new Rectangle(0, 0, 1920, 1040));
        Expect(flipped.X == 1850 - 130 - PickHintPlacement.OffsetX &&
            flipped.Y == 1030 - 24 - PickHintPlacement.OffsetY,
            "靠近右/下边缘时翻到鼠标左上，实际 " + flipped);

        Point clamped = PickHintPlacement.NearCursor(new Point(-50, -60),
            hint, new Rectangle(0, 0, 1920, 1040));
        Expect(clamped.X == 0 && clamped.Y == 0,
            "鼠标贴左上边缘时夹到工作区内，实际 " + clamped);

        Point offset = PickHintPlacement.NearCursor(new Point(300, 200),
            hint, new Rectangle(100, 50, 800, 600));
        Expect(offset.X == 300 + PickHintPlacement.OffsetX &&
            offset.Y == 200 + PickHintPlacement.OffsetY,
            "副屏工作区按自身坐标落点，实际 " + offset);
    }

    private static void Collect<T>(Control root, ref T[] slots, ref int count) where T : Control
    {
        foreach (Control child in root.Controls)
        {
            T match = child as T;
            if (match != null && count < slots.Length)
                slots[count++] = match;
            Collect<T>(child, ref slots, ref count);
        }
    }

    private static void CheckPickHintText()
    {
        Expect(PickHintText.ForPick("LI-282", 2) == "已取 2 段 · LI-282",
            "取字提示带段数与内容，实际 " + PickHintText.ForPick("LI-282", 2));
        Expect(PickHintText.ForPick("  LI-282  ", 0) == "LI-282",
            "只有一段时只显示内容");
        Expect(PickHintText.ForPick("", 0) == null, "空取字不弹提示");
        string longBody = new string('字', 60);
        string truncated = PickHintText.ForPick(longBody, 1);
        Expect(truncated == "已取 1 段 · " + new string('字', PickHintText.MaxBodyLength) + "…",
            "超长内容截断到 44 字，实际长度 " + truncated.Length);
        Expect(PickHintText.ForStamp("V2J-08/0-10V/V-FU32a", 3) == "已圈注 3 个 · V2J-08/0-10V/V-FU32a",
            "放置提示带个数与主题，实际 " + PickHintText.ForStamp("V2J-08/0-10V/V-FU32a", 3));
        Expect(PickHintText.ForStamp("  ", 1) == "已圈注 1 个", "空主题只显示个数");
        Expect(PickHintText.ForStamp("", 0) == "已圈注", "没有主题和个数时也有提示");
    }
    [STAThread]
    public static int Main(string[] args)
    {
        try
        {
            SetProcessDPIAware();
            CheckDefaults();
            CheckApplySettings();
            CheckSettingsRoundTrip();
            CheckLayout();
            CheckSettingsLayout();
            CheckPickHintPlacement();
            CheckPickHintText();
            CheckAutoCopyControl(Array.IndexOf(args, "--skip-clipboard-write") >= 0);
            Console.WriteLine("PanelSize: " + checkedCases + " cases passed.");
            return 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine(exception);
            return 1;
        }
    }
}
