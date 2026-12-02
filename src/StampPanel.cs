using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Xml;
using System.Xml.Serialization;

namespace ClickCircle
{
    public sealed class StampPanel : Form
    {
        private TextBox subjectBox;
        private ComboBox separatorInput;
        private NumericUpDown widthInput;
        private NumericUpDown heightInput;
        private Button pickButton;
        private Button ocrButton;
        private Button resumeButton;
        private Button pauseButton;
        private Button hotkeyButton;
        private Button clearHotkeyButton;
        private Button updateButton;
        private Label statusLabel;
        private TextBox historySearch;
        private DataGridView historyGrid;
        private Label historyStatus;
        private SubjectHistory history = new SubjectHistory();
        private bool updatingHistory;
        private string ocrLanguage = String.Empty;
        private HotkeyBinding hotkey = HotkeyBinding.Default;
        private bool capturingHotkey;
        private string currentMode = "paused";
        private bool applyingSettings;
        private bool updatingSeparator;
        private bool composingSubject;
        private bool pickingSubjectReady;
        private string separator = "/";
        private string[] pickedFragments;
        private Panel mainPage;
        private Panel settingsPage;
        private LinkLabel backLink;
        private Button settingsButton;
        private Label hotkeySummary;
        private Label summaryLabel;
        private Label statusDot;
        private Label versionLabel;
        private Label styleStatusLabel;
        private Button styleEditorButton;
        private Label updateStatusLabel;
        private CheckBox ocrReviewCheckBox;
        private CheckBox historyCheckBox;
        private CheckBox autoCopyCheckBox;
        private NumericUpDown lockInput;
        private List<string> lockedFragments = new List<string>();
        private TableLayoutPanel mainLayout;
        private TableLayoutPanel historyLayout;
        private bool showHistory = true;
        private int historyHiddenHeight = -1;
        private PickHintForm pickHint;
        private string versionText = String.Empty;

        private static readonly Color Accent = Color.FromArgb(47, 107, 255);
        private static readonly Color PageBack = Color.FromArgb(245, 247, 250);
        private static readonly Color TextColor = Color.FromArgb(43, 47, 54);
        private static readonly Color Muted = Color.FromArgb(138, 147, 163);
        private static readonly Color BorderColor = Color.FromArgb(221, 227, 236);
        private static readonly Color PausedDot = Color.FromArgb(245, 166, 35);

        public event Action PickRequested;
        public event Action OcrRequested;
        public event Action ResumeRequested;
        public event Action PauseRequested;
        public event Action DimensionsChanged;
        public event Action SeparatorChanged;
        public event Action HotkeyChanged;
        public event Action HotkeyCaptureStarted;
        public event Action HotkeyCaptureStopped;
        public event Action HistoryChanged;
        public event Action OcrLanguageChanged;
        public event Action OcrReviewChanged;
        public event Action HistoryVisibilityChanged;
        public event Action LockedSegmentsChanged;
        public event Action AutoCopyChanged;
        public event Action CheckUpdateRequested;
        public event Action StyleEditRequested;

        /// <summary>用户拖动窗口边缘改尺寸后触发，用于记住面板大小。</summary>
        public event Action PanelSizeChanged;

        /// <summary>默认窗口客户区尺寸。</summary>
        public const int DefaultPanelWidth = 480;
        public const int DefaultPanelHeight = 566;

        /// <summary>最小客户区尺寸：标题、取字行、分隔符、尺寸、按钮、快捷键、状态行与历史表格都要露出来。</summary>
        public const int MinimumPanelWidth = 440;
        public const int MinimumPanelHeight = 380;

        /// <summary>关掉主题历史后的紧凑客户区高度（只留主题、按钮、锁定段数、状态行）。</summary>
        public const int CompactPanelHeight = 230;

        public StampPanel() : this(new PluginSettings())
        {
        }

        public StampPanel(PluginSettings settings)
        {
            Text = "取字连续圈注";
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(DefaultPanelWidth, DefaultPanelHeight);
            FormBorderStyle = FormBorderStyle.SizableToolWindow;
            MinimumSize = new Size(MinimumPanelWidth + 32, MinimumPanelHeight + 48);
            MaximumSize = new Size(4000, 4000);
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            TopMost = false;
            KeyPreview = true;
            Font = new Font("Microsoft YaHei UI", 10F, FontStyle.Regular);
            BackColor = PageBack;
            Padding = new Padding(14);
            ResizeEnd += delegate { if (!applyingSettings) Raise(PanelSizeChanged); };

            BuildMainPage();
            BuildSettingsPage();
            Deactivate += delegate { CancelHotkeyCapture(); };

            ApplySettings(settings ?? new PluginSettings());
            UpdateHotkeyButton();
            UpdateSummary();
            SetMode("paused", "待取字");
        }

        private void BuildMainPage()
        {
            mainPage = new Panel { Dock = DockStyle.Fill, BackColor = PageBack };
            Controls.Add(mainPage);

            TableLayoutPanel layout = new TableLayoutPanel {
                Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Margin = Padding.Empty,
                BackColor = PageBack
            };
            mainLayout = layout;
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 56F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 56F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44F));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            mainPage.Controls.Add(layout);

            TableLayoutPanel subjectRow = new TableLayoutPanel {
                Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty,
                BackColor = PageBack
            };
            subjectRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 52F));
            subjectRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            Label subjectLabel = MakeLabel("主题", "标注主题");
            subjectLabel.Font = new Font(Font.FontFamily, 10F, FontStyle.Bold);
            subjectLabel.ForeColor = TextColor;
            subjectBox = new TextBox {
                Name = "Subject", AccessibleName = "标注主题", Multiline = false, WordWrap = false,
                BorderStyle = BorderStyle.FixedSingle, BackColor = Color.White, ForeColor = TextColor,
                Dock = DockStyle.Fill, Margin = new Padding(0, 12, 0, 12), TabIndex = 0
            };
            subjectBox.TextChanged += delegate {
                if (!composingSubject)
                {
                    pickedFragments = null;
                    pickingSubjectReady = true;
                }
                UpdateButtonState();
            };
            subjectBox.HandleCreated += delegate { SetCueBanner(subjectBox, "请输入或选择主题"); };
            subjectRow.Controls.Add(subjectLabel, 0, 0);
            subjectRow.Controls.Add(subjectBox, 1, 0);
            layout.Controls.Add(subjectRow, 0, 0);

            TableLayoutPanel commandsRow = new TableLayoutPanel {
                Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 1, Margin = Padding.Empty,
                BackColor = PageBack
            };
            for (int column = 0; column < 4; column++)
                commandsRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
            pickButton = MakePrimaryButton("取文字", 4);
            ocrButton = MakeSecondaryButton("区域识别", 5);
            ocrButton.Name = "OcrPick";
            resumeButton = MakeSecondaryButton("继续标注", 6);
            pauseButton = MakeSecondaryButton("暂停", 7);
            pickButton.Margin = new Padding(0, 6, 6, 6);
            ocrButton.Margin = new Padding(3, 6, 6, 6);
            resumeButton.Margin = new Padding(3, 6, 6, 6);
            pauseButton.Margin = new Padding(3, 6, 0, 6);
            pickButton.Click += delegate { Raise(PickRequested); };
            ocrButton.Click += delegate { Raise(OcrRequested); };
            resumeButton.Click += delegate { Raise(ResumeRequested); };
            pauseButton.Click += delegate { Raise(PauseRequested); };
            commandsRow.Controls.Add(pickButton, 0, 0);
            commandsRow.Controls.Add(ocrButton, 1, 0);
            commandsRow.Controls.Add(resumeButton, 2, 0);
            commandsRow.Controls.Add(pauseButton, 3, 0);
            layout.Controls.Add(commandsRow, 0, 1);

            TableLayoutPanel lockRow = new TableLayoutPanel {
                Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 1, Margin = Padding.Empty,
                BackColor = PageBack
            };
            lockRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 72F));
            lockRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 64F));
            lockRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 10F));
            lockRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            Label lockLabel = MakeLabel("锁定段数", "锁定前几段不动");
            lockLabel.ForeColor = TextColor;
            lockInput = new NumericUpDown {
                Name = "LockedSegments", AccessibleName = "锁定前几段", Dock = DockStyle.Fill,
                Minimum = 0, Maximum = 20, Value = 0, TextAlign = HorizontalAlignment.Center,
                Margin = new Padding(0, 8, 0, 8), TabIndex = 3
            };
            Label lockHint = MakeLabel("锁定后重新取字时前 N 段保持不变", "锁定段数说明");
            lockHint.ForeColor = Muted;
            lockHint.Font = new Font(Font.FontFamily, 8.5F);
            lockInput.ValueChanged += delegate {
                if (!applyingSettings) ApplyLockedSegments((int)lockInput.Value, true);
            };
            lockRow.Controls.Add(lockLabel, 0, 0);
            lockRow.Controls.Add(lockInput, 1, 0);
            lockRow.Controls.Add(new Label { Text = String.Empty, Dock = DockStyle.Fill }, 2, 0);
            lockRow.Controls.Add(lockHint, 3, 0);
            layout.Controls.Add(lockRow, 0, 2);
            Panel statusPanel = new Panel {
                Dock = DockStyle.Fill, BackColor = Color.FromArgb(238, 242, 248),
                Margin = new Padding(0, 4, 0, 4)
            };
            TableLayoutPanel statusRow = new TableLayoutPanel {
                Dock = DockStyle.Fill, ColumnCount = 6, RowCount = 1, Margin = Padding.Empty,
                BackColor = Color.Transparent
            };
            statusRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 16F));
            statusRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            statusRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 42F));
            statusRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 56F));
            statusRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 96F));
            statusRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 56F));
            statusDot = new Label {
                Text = "●", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter,
                ForeColor = PausedDot, Font = new Font(Font.FontFamily, 9F)
            };
            statusLabel = new Label {
                Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = TextColor, AutoEllipsis = true, AutoSize = false,
                AccessibleName = "圈注状态"
            };
            Label hotkeyLabel = MakeLabel("快捷键", "取文字快捷键");
            hotkeyLabel.ForeColor = Muted;
            hotkeyLabel.Font = new Font(Font.FontFamily, 8.5F);
            hotkeySummary = new Label {
                Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter,
                BackColor = Color.White, ForeColor = TextColor, BorderStyle = BorderStyle.FixedSingle,
                Margin = new Padding(0, 7, 6, 7), AutoEllipsis = true,
                Font = new Font(Font.FontFamily, 8.5F), AccessibleName = "当前快捷键"
            };
            summaryLabel = new Label {
                Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter,
                ForeColor = Muted, AutoEllipsis = true, Font = new Font(Font.FontFamily, 8.5F)
            };
            settingsButton = MakeSecondaryButton("设置", 12);
            settingsButton.Margin = new Padding(4, 7, 0, 7);
            settingsButton.Font = new Font(Font.FontFamily, 9F);
            settingsButton.Click += delegate { ShowSettings(true); };
            statusRow.Controls.Add(statusDot, 0, 0);
            statusRow.Controls.Add(statusLabel, 1, 0);
            statusRow.Controls.Add(hotkeyLabel, 2, 0);
            statusRow.Controls.Add(hotkeySummary, 3, 0);
            statusRow.Controls.Add(summaryLabel, 4, 0);
            statusRow.Controls.Add(settingsButton, 5, 0);
            statusPanel.Controls.Add(statusRow);
            layout.Controls.Add(statusPanel, 0, 3);

            historyLayout = new TableLayoutPanel {
                Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Margin = Padding.Empty,
                BackColor = PageBack
            };
            historyLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 30F));
            historyLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));
            historyLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            TableLayoutPanel historyHeader = new TableLayoutPanel {
                Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty,
                BackColor = PageBack
            };
            historyHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            historyHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 96F));
            Label historyTitle = MakeLabel("主题历史", "主题历史");
            historyTitle.Font = new Font(Font.FontFamily, 11F, FontStyle.Bold);
            historyTitle.ForeColor = TextColor;
            historyStatus = new Label {
                Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleRight,
                ForeColor = Muted, AutoEllipsis = true, Font = new Font(Font.FontFamily, 9F),
                AccessibleName = "历史主题数量"
            };
            historyHeader.Controls.Add(historyTitle, 0, 0);
            historyHeader.Controls.Add(historyStatus, 1, 0);
            historyLayout.Controls.Add(historyHeader, 0, 0);

            historySearch = new TextBox {
                Name = "HistorySearch", AccessibleName = "搜索主题历史",
                BorderStyle = BorderStyle.FixedSingle, BackColor = Color.White, ForeColor = TextColor,
                Dock = DockStyle.Fill, Margin = new Padding(0, 4, 0, 4), TabIndex = 10
            };
            historySearch.TextChanged += delegate { RefreshHistory(); };
            historySearch.HandleCreated += delegate { SetCueBanner(historySearch, "搜索历史主题…"); };
            historyLayout.Controls.Add(historySearch, 0, 1);

            historyGrid = new DataGridView {
                Name = "SubjectHistory", AccessibleName = "主题历史列表",
                Dock = DockStyle.Fill, Margin = Padding.Empty, TabIndex = 11,
                AllowUserToAddRows = false, AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false, RowHeadersVisible = false,
                MultiSelect = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                BackgroundColor = Color.White, BorderStyle = BorderStyle.FixedSingle,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
                ColumnHeadersHeight = 30, GridColor = BorderColor, EnableHeadersVisualStyles = false
            };
            historyGrid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(242, 245, 250);
            historyGrid.ColumnHeadersDefaultCellStyle.ForeColor = Muted;
            historyGrid.ColumnHeadersDefaultCellStyle.SelectionBackColor = Color.FromArgb(242, 245, 250);
            historyGrid.DefaultCellStyle.BackColor = Color.White;
            historyGrid.DefaultCellStyle.ForeColor = TextColor;
            historyGrid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(232, 240, 255);
            historyGrid.DefaultCellStyle.SelectionForeColor = TextColor;
            historyGrid.RowTemplate.Height = Font.Height + 14;
            historyGrid.ColumnHeadersHeight = Font.Height + 16;
            historyGrid.Columns.Add(new DataGridViewCheckBoxColumn {
                Name = "Pinned", HeaderText = "固定", Width = 64,
                AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
                SortMode = DataGridViewColumnSortMode.NotSortable
            });
            historyGrid.Columns.Add(new DataGridViewTextBoxColumn {
                Name = "HistorySubject", HeaderText = "主题", ReadOnly = true,
                SortMode = DataGridViewColumnSortMode.NotSortable
            });
            historyGrid.CellClick += delegate(object sender, DataGridViewCellEventArgs e) {
                if (!updatingHistory && e.RowIndex >= 0 && e.ColumnIndex == 1)
                    UseHistorySubject((string)historyGrid.Rows[e.RowIndex].Tag);
            };
            historyGrid.KeyDown += delegate(object sender, KeyEventArgs e) {
                if (e.KeyCode == Keys.Enter && historyGrid.CurrentRow != null)
                {
                    e.Handled = e.SuppressKeyPress = true;
                    UseHistorySubject((string)historyGrid.CurrentRow.Tag);
                }
            };
            historyGrid.CurrentCellDirtyStateChanged += delegate {
                if (historyGrid.IsCurrentCellDirty)
                    historyGrid.CommitEdit(DataGridViewDataErrorContexts.Commit);
            };
            historyGrid.CellValueChanged += HistoryPinChanged;
            historyLayout.Controls.Add(historyGrid, 0, 2);
            layout.Controls.Add(historyLayout, 0, 4);
        }

        private void BuildSettingsPage()
        {
            settingsPage = new Panel {
                Dock = DockStyle.Fill, BackColor = PageBack, Visible = false
            };
            Controls.Add(settingsPage);

            Panel scrollArea = new Panel { Dock = DockStyle.Fill, AutoScroll = true, TabIndex = 1 };
            TableLayoutPanel layout = new TableLayoutPanel {
                Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 2, Margin = Padding.Empty
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            scrollArea.Controls.Add(layout);
            settingsPage.Controls.Add(scrollArea);

            backLink = new LinkLabel {
                Text = "‹  返回主页面", Dock = DockStyle.Top, TextAlign = ContentAlignment.MiddleLeft,
                LinkColor = Accent, ActiveLinkColor = Accent,
                Font = new Font(Font.FontFamily, 9.5F), TabIndex = 0
            };
            backLink.Height = backLink.PreferredHeight + 8;
            backLink.LinkClicked += delegate { ShowSettings(false); };
            settingsPage.Controls.Add(backLink);

            AddSettingsRow(layout, MakeSettingsHeading("标注参数"));
            separatorInput = new ComboBox {
                Name = "Separator", AccessibleName = "文字分隔符", Anchor = AnchorStyles.Left,
                Width = 200, Margin = new Padding(0, 5, 0, 5), DropDownStyle = ComboBoxStyle.DropDown,
                AutoCompleteMode = AutoCompleteMode.None, Font = Font, TabIndex = 1
            };
            separatorInput.MinimumSize = new Size(0, separatorInput.PreferredHeight);
            separatorInput.Items.AddRange(new object[] {
                new SeparatorPreset("/", "/"),
                new SeparatorPreset("-", "-"),
                new SeparatorPreset("，", "，"),
                new SeparatorPreset("、", "、"),
                new SeparatorPreset("空格", " "),
                new SeparatorPreset("无分隔符", String.Empty)
            });
            separatorInput.TextChanged += SeparatorInputChanged;
            separatorInput.SelectedIndexChanged += SeparatorInputChanged;
            AddSettingsRow(layout, MakeSettingsLabel("分隔符"), separatorInput);
            RowStyle separatorStyle = layout.RowStyles[layout.GetRow(separatorInput)];
            separatorStyle.SizeType = SizeType.Absolute;
            separatorStyle.Height = Math.Max(separatorInput.Height, separatorInput.PreferredHeight) +
                separatorInput.Margin.Vertical;

            FlowLayoutPanel sizeRow = new FlowLayoutPanel {
                AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Anchor = AnchorStyles.Left, Margin = Padding.Empty, TabIndex = 2
            };
            Label dimensionLabel = MakeSettingsLabel("圈注尺寸");
            widthInput = MakeDimensionInput("椭圆宽度，毫米", 2);
            heightInput = MakeDimensionInput("椭圆高度，毫米", 3);
            widthInput.ValueChanged += DimensionValueChanged;
            heightInput.ValueChanged += DimensionValueChanged;
            sizeRow.Controls.Add(MakeSettingsDimension("宽", widthInput, 2));
            sizeRow.Controls.Add(MakeSettingsDimension("高", heightInput, 3));
            AddSettingsRow(layout, dimensionLabel, sizeRow);

            AddSettingsDivider(layout);
            AddSettingsRow(layout, MakeSettingsHeading("操作选项"));
            TableLayoutPanel hotkeyRow = MakeSettingsActions();
            hotkeyRow.TabIndex = 8;
            hotkeyButton = MakeSecondaryButton(String.Empty, 8);
            hotkeyButton.AutoEllipsis = true;
            hotkeyButton.Padding = new Padding(4, 0, 4, 0);
            hotkeyButton.Margin = new Padding(0, 5, 8, 5);
            hotkeyButton.Click += delegate { BeginHotkeyCapture(); };
            clearHotkeyButton = MakeSettingsButton("清除", 9);
            clearHotkeyButton.Click += delegate { SetHotkey(HotkeyBinding.Empty); };
            hotkeyRow.Controls.Add(hotkeyButton);
            hotkeyRow.Controls.Add(clearHotkeyButton);
            AddSettingsRow(layout, MakeSettingsLabel("快捷键"), hotkeyRow);

            TableLayoutPanel styleRow = MakeSettingsActions();
            styleRow.TabIndex = 10;
            styleEditorButton = MakeSettingsButton("编辑样式…", 10);
            styleEditorButton.Click += delegate { Raise(StyleEditRequested); };
            styleStatusLabel = new Label {
                Text = "未启用", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = Muted, Font = new Font(Font.FontFamily, 9F), AutoEllipsis = true,
                Margin = new Padding(0, 0, 8, 0)
            };
            styleRow.Controls.Add(styleStatusLabel);
            styleRow.Controls.Add(styleEditorButton);
            AddSettingsRow(layout, MakeSettingsLabel("标注样式"), styleRow);

            ocrReviewCheckBox = MakeSettingsCheckBox("ShowOcrReview", "识别后显示校对窗", 11);
            ocrReviewCheckBox.CheckedChanged += delegate {
                if (!applyingSettings) Raise(OcrReviewChanged);
            };
            AddSettingsRow(layout, MakeSettingsLabel("区域识别"), ocrReviewCheckBox);

            historyCheckBox = MakeSettingsCheckBox("ShowHistory", "在主页显示并记录", 12);
            historyCheckBox.CheckedChanged += delegate {
                if (applyingSettings) return;
                ApplyHistoryVisibility(historyCheckBox.Checked, true);
                Raise(HistoryVisibilityChanged);
            };
            AddSettingsRow(layout, MakeSettingsLabel("主题历史"), historyCheckBox);

            autoCopyCheckBox = MakeSettingsCheckBox("AutoCopyPicked", "取字后自动复制主题", 13);
            autoCopyCheckBox.CheckedChanged += delegate {
                if (!applyingSettings) Raise(AutoCopyChanged);
            };
            AddSettingsRow(layout, MakeSettingsLabel("剪贴板"), autoCopyCheckBox);

            AddSettingsDivider(layout);
            TableLayoutPanel versionRow = MakeSettingsActions();
            versionRow.TabIndex = 20;
            versionLabel = MakeSettingsLabel("软件版本");
            versionLabel.ForeColor = Muted;
            updateButton = MakeSettingsButton("检查更新", 20);
            // Reserve room for the longest update state before any download starts.
            updateButton.Text = "等待退出…";
            updateButton.MinimumSize = updateButton.PreferredSize;
            updateButton.Text = "检查更新";
            updateButton.Click += delegate { Raise(CheckUpdateRequested); };
            versionRow.Controls.Add(versionLabel);
            versionRow.Controls.Add(updateButton);
            AddSettingsRow(layout, versionRow);

            updateStatusLabel = new Label {
                AutoSize = true, Anchor = AnchorStyles.Left, ForeColor = TextColor,
                Font = new Font(Font.FontFamily, 9F), Margin = new Padding(0, 4, 0, 6),
                Visible = false
            };
            scrollArea.SizeChanged += delegate {
                // Keep each dimension and its unit together when the available width changes.
                int contentWidth = scrollArea.ClientSize.Width - SystemInformation.VerticalScrollBarWidth;
                sizeRow.MaximumSize = new Size(Math.Max(1, contentWidth -
                    dimensionLabel.PreferredWidth - dimensionLabel.Margin.Horizontal), 0);
                updateStatusLabel.MaximumSize = new Size(
                    Math.Max(1, contentWidth), 0);
            };
            AddSettingsRow(layout, updateStatusLabel);
        }

        private static Label MakeSettingsLabel(string text)
        {
            Label label = MakeLabel(text, text);
            label.Dock = DockStyle.None;
            label.Anchor = AnchorStyles.Left;
            label.AutoSize = true;
            label.ForeColor = TextColor;
            return label;
        }

        private Label MakeSettingsHeading(string text)
        {
            Label label = MakeSettingsLabel(text);
            label.Font = new Font(Font.FontFamily, 11F, FontStyle.Bold);
            label.Margin = new Padding(0, 2, 0, 4);
            return label;
        }

        private static TableLayoutPanel MakeSettingsGroup(int columns)
        {
            return new TableLayoutPanel {
                AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Dock = DockStyle.Fill, ColumnCount = columns, RowCount = 1, Margin = Padding.Empty
            };
        }

        private static TableLayoutPanel MakeSettingsActions()
        {
            TableLayoutPanel group = MakeSettingsGroup(2);
            group.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            group.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            return group;
        }

        private TableLayoutPanel MakeSettingsDimension(string text, NumericUpDown input, int tabIndex)
        {
            TableLayoutPanel group = MakeSettingsGroup(3);
            group.Dock = DockStyle.None;
            group.Margin = new Padding(0, 0, 10, 0);
            group.TabIndex = tabIndex;
            Label dimension = MakeSettingsLabel(text);
            dimension.Margin = new Padding(0, 0, 4, 0);
            Label unit = MakeSettingsLabel("mm");
            unit.ForeColor = Muted;
            unit.Margin = new Padding(4, 0, 0, 0);
            input.Dock = DockStyle.None;
            input.Anchor = AnchorStyles.Left;
            input.Margin = new Padding(0, 4, 0, 4);
            input.Width = Math.Max(72, TextRenderer.MeasureText("100.00", Font,
                Size.Empty, TextFormatFlags.NoPadding).Width + SystemInformation.VerticalScrollBarWidth + 6);
            group.Controls.Add(dimension);
            group.Controls.Add(input);
            group.Controls.Add(unit);
            return group;
        }

        private static Button MakeSettingsButton(string text, int tabIndex)
        {
            Button button = MakeSecondaryButton(text, tabIndex);
            button.AutoSize = true;
            button.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            button.Padding = new Padding(10, 0, 10, 0);
            button.Margin = new Padding(0, 5, 0, 5);
            return button;
        }

        private static CheckBox MakeSettingsCheckBox(string name, string text, int tabIndex)
        {
            return new CheckBox {
                Name = name, AccessibleName = text, Text = text, Anchor = AnchorStyles.Left,
                AutoSize = true, TabIndex = tabIndex, ForeColor = TextColor,
                Margin = new Padding(0, 3, 0, 3)
            };
        }

        private static void AddSettingsRow(TableLayoutPanel layout, Control first, Control second = null)
        {
            int row = layout.RowCount++;
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.Controls.Add(first, 0, row);
            if (second == null)
            {
                layout.SetColumnSpan(first, 2);
                return;
            }
            first.Margin = new Padding(0, 0, 16, 0);
            layout.Controls.Add(second, 1, row);
        }

        private static void AddSettingsDivider(TableLayoutPanel layout)
        {
            AddSettingsRow(layout, new Panel {
                Anchor = AnchorStyles.Left | AnchorStyles.Right, Height = 1, BackColor = BorderColor,
                Margin = new Padding(0, 6, 0, 6)
            });
        }

        private void ShowSettings(bool show)
        {
            if (settingsPage == null || mainPage == null)
                return;
            Size border = BorderSize();
            if (show && !showHistory && ClientSize.Height <= CompactPanelHeight + 40)
            {
                // 打开设置页时把紧凑面板临时撑回设置页需要的高度，避免设置项被截断。
                MinimumSize = new Size(MinimumPanelWidth + border.Width,
                    MinimumPanelHeight + border.Height);
                int target = historyHiddenHeight > CompactPanelHeight + 40
                    ? historyHiddenHeight
                    : DefaultPanelHeight;
                ClientSize = new Size(ClientSize.Width, Math.Max(MinimumPanelHeight, target));
            }
            else if (!show && !showHistory && ClientSize.Height > CompactPanelHeight + 40)
            {
                // 返回主页面且历史关着：重新收成紧凑高度。
                if (ClientSize.Height > CompactPanelHeight + 40)
                    historyHiddenHeight = ClientSize.Height;
                MinimumSize = new Size(MinimumPanelWidth + border.Width,
                    CompactPanelHeight + border.Height);
                ClientSize = new Size(ClientSize.Width, CompactPanelHeight);
            }
            settingsPage.Visible = show;
            mainPage.Visible = !show;
            ActiveControl = show ? (Control)backLink : settingsButton;
            UpdateTitle();
        }

        private void UpdateTitle()
        {
            if (versionText.Length == 0)
                return;
            string title = "取字连续圈注 v" + versionText;
            if (settingsPage != null && settingsPage.Visible)
                title += " / 设置";
            Text = title;
        }

        private void UpdateSummary()
        {
            if (summaryLabel == null)
                return;
            string separatorText = String.IsNullOrEmpty(separator) ? "无分隔符" : separator;
            summaryLabel.Text = String.Format("{0:0.##}×{1:0.##}mm · {2}",
                WidthMm, HeightMm, separatorText);
        }

        private void UpdateStatusDot()
        {
            if (statusDot == null)
                return;
            if (currentMode == "picking")
                statusDot.ForeColor = Accent;
            else if (currentMode == "stamping")
                statusDot.ForeColor = Color.FromArgb(34, 181, 115);
            else
                statusDot.ForeColor = PausedDot;
        }

        private static void SetCueBanner(TextBox box, string text)
        {
            if (box == null || !box.IsHandleCreated)
                return;
            SendMessage(box.Handle, EmSetCueBanner, (IntPtr)1, text);
        }

        private static Button MakePrimaryButton(string text, int tabIndex)
        {
            Button button = new Button {
                Text = text, AccessibleName = text, Dock = DockStyle.Fill,
                FlatStyle = FlatStyle.Flat, BackColor = Accent, ForeColor = Color.White,
                Font = new Font("Microsoft YaHei UI", 10F, FontStyle.Bold),
                TabIndex = tabIndex, UseVisualStyleBackColor = false, Cursor = Cursors.Hand
            };
            button.FlatAppearance.BorderSize = 0;
            button.FlatAppearance.MouseOverBackColor = Color.FromArgb(37, 92, 232);
            button.FlatAppearance.MouseDownBackColor = Color.FromArgb(28, 78, 205);
            return button;
        }

        private static Button MakeSecondaryButton(string text, int tabIndex)
        {
            Button button = new Button {
                Text = text, AccessibleName = text, Dock = DockStyle.Fill,
                FlatStyle = FlatStyle.Flat, BackColor = Color.White, ForeColor = TextColor,
                Font = new Font("Microsoft YaHei UI", 10F),
                TabIndex = tabIndex, UseVisualStyleBackColor = false, Cursor = Cursors.Hand
            };
            button.FlatAppearance.BorderSize = 1;
            button.FlatAppearance.BorderColor = BorderColor;
            button.FlatAppearance.MouseOverBackColor = Color.FromArgb(246, 249, 255);
            button.FlatAppearance.MouseDownBackColor = Color.FromArgb(235, 241, 250);
            button.EnabledChanged += delegate {
                button.BackColor = button.Enabled ? Color.White : Color.FromArgb(237, 240, 245);
                button.ForeColor = button.Enabled ? TextColor : Color.FromArgb(182, 189, 200);
            };
            return button;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, string lParam);

        private const int EmSetCueBanner = 0x1501;

        /// <summary>在标题栏和设置页显示版本号；传空值保持原标题。</summary>
        public void SetVersion(string version)
        {
            if (String.IsNullOrWhiteSpace(version))
                return;
            versionText = version.Trim();
            if (versionLabel != null)
                versionLabel.Text = "软件版本 v" + versionText;
            UpdateTitle();
        }

        /// <summary>更新按钮的文字与可用状态。</summary>
        public void SetUpdateState(string text, bool enabled)
        {
            if (updateButton == null)
                return;
            updateButton.Text = String.IsNullOrWhiteSpace(text) ? "检查更新" : text;
            updateButton.Enabled = enabled;
        }

        /// <summary>设置页底部的更新/提示文字；error 为真时用红色。</summary>
        public void SetUpdateStatus(string text, bool error = false)
        {
            if (updateStatusLabel == null)
                return;
            updateStatusLabel.Text = text ?? String.Empty;
            updateStatusLabel.ForeColor = error ? Color.FromArgb(208, 69, 63) : TextColor;
            updateStatusLabel.Visible = updateStatusLabel.Text.Length > 0;
        }

        /// <summary>取字成功时在鼠标旁显示短暂提示，例如“已取 2 段 · LI-282”。</summary>
        public void ShowPickHint(string fragment, int count)
        {
            ShowHint(PickHintText.ForPick(fragment, count));
        }

        /// <summary>放下圈注时在鼠标旁显示短暂提示，例如“已圈注 3 个 · LI-282”。</summary>
        public void ShowStampHint(string subject, int count)
        {
            ShowHint(PickHintText.ForStamp(subject, count));
        }

        private void ShowHint(string text)
        {
            if (String.IsNullOrEmpty(text))
                return;
            if (pickHint == null || pickHint.IsDisposed)
                pickHint = new PickHintForm();
            pickHint.ShowAt(text, Cursor.Position);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && pickHint != null)
            {
                pickHint.Dispose();
                pickHint = null;
            }
            base.Dispose(disposing);
        }

        public string Subject
        {
            get { return subjectBox.Text; }
            set
            {
                pickedFragments = null;
                subjectBox.Text = value ?? String.Empty;
            }
        }

        public string Separator
        {
            get { return separator; }
            set { SetSeparator(value, true); }
        }

        public void SetPickedFragments(IList<string> fragments)
        {
            if (fragments == null)
                throw new ArgumentNullException("fragments");
            List<string> values = new List<string>();
            foreach (string fragment in fragments)
                if (!String.IsNullOrWhiteSpace(fragment))
                    values.Add(fragment);
            if (values.Count == 0)
                return;
            pickedFragments = values.ToArray();
            RecomposeSubject();
            RememberCurrentSubject();
        }

        /// <summary>已取到、可随分隔符重组的文字片段数量；手动改过主题后为 0。</summary>
        public int PickedFragmentCount
        {
            get { return pickedFragments == null ? 0 : pickedFragments.Length; }
        }

        public bool CanFinishPicking
        {
            get { return pickingSubjectReady && !String.IsNullOrWhiteSpace(Subject); }
        }

        /// <summary>开始新一轮取字：主题文本保留，但下一次取字重新开始累积。</summary>
        public void ResetPickedFragments()
        {
            pickedFragments = null;
        }

        /// <summary>
        /// 把本次取到的片段追加到已取片段后面重新合并。新一轮取字的第一次取字直接替换旧主题。
        /// 全部为空时不改动主题并返回 false。
        /// </summary>
        public bool AppendPickedFragments(IList<string> fragments)
        {
            if (fragments == null)
                throw new ArgumentNullException("fragments");
            List<string> values = new List<string>();
            foreach (string fragment in fragments)
                if (!String.IsNullOrWhiteSpace(fragment))
                    values.Add(fragment);
            if (values.Count == 0)
                return false;
            List<string> merged = pickedFragments == null
                ? new List<string>() : new List<string>(pickedFragments);
            merged.AddRange(values);
            pickedFragments = merged.ToArray();
            RecomposeSubject();
            return true;
        }

        public string OcrLanguage
        {
            get { return ocrLanguage; }
            set
            {
                string normalized = OcrService.NormalizeLanguagePreference(value);
                if (ocrLanguage == normalized) return;
                ocrLanguage = normalized;
                if (!applyingSettings) Raise(OcrLanguageChanged);
            }
        }

        public void RememberCurrentSubject()
        {
            if (!showHistory) return;
            if (!history.Remember(Subject)) return;
            RefreshHistory();
            if (!applyingSettings) Raise(HistoryChanged);
        }

        public void UseHistorySubject(string value)
        {
            if (String.IsNullOrWhiteSpace(value)) return;
            Subject = value;
            Raise(ResumeRequested);
        }

        private void HistoryPinChanged(object sender, DataGridViewCellEventArgs e)
        {
            if (updatingHistory || e.RowIndex < 0 || e.ColumnIndex != 0) return;
            DataGridViewRow row = historyGrid.Rows[e.RowIndex];
            if (history.SetPinned((string)row.Tag, Convert.ToBoolean(row.Cells[0].Value)))
                Raise(HistoryChanged);
            else SetStatus("最多固定 " + SubjectHistory.PinnedLimit + " 个主题");
            // Reordering during a grid edit would re-enter its current-cell handler.
            if (IsHandleCreated)
                BeginInvoke((Action)delegate { if (!IsDisposed) RefreshHistory(); });
            else RefreshHistory();
        }

        private void RefreshHistory()
        {
            if (historyGrid == null || historyStatus == null) return;
            string selected = historyGrid.CurrentRow == null ? null : (string)historyGrid.CurrentRow.Tag;
            updatingHistory = true;
            try
            {
                historyGrid.Rows.Clear();
                foreach (SubjectHistoryEntry entry in history.Search(historySearch.Text))
                {
                    int index = historyGrid.Rows.Add(entry.Pinned, entry.Subject);
                    DataGridViewRow row = historyGrid.Rows[index];
                    row.Tag = entry.Subject;
                    row.Cells[1].ToolTipText = entry.Subject;
                    if (entry.Subject == selected) historyGrid.CurrentCell = row.Cells[1];
                }
                historyStatus.Text = historyGrid.Rows.Count == 0
                    ? (String.IsNullOrWhiteSpace(historySearch.Text) ? "暂无历史主题" : "无匹配主题")
                    : historyGrid.Rows.Count + " 个主题";
            }
            finally { updatingHistory = false; }
        }

        private void RecomposeSubject()
        {
            if (pickedFragments == null)
                return;
            pickingSubjectReady = pickedFragments.Length != 0;
            composingSubject = true;
            try { subjectBox.Text = String.Join(separator, pickedFragments); }
            finally { composingSubject = false; }
        }

        private void SeparatorInputChanged(object sender, EventArgs e)
        {
            if (updatingSeparator)
                return;
            SeparatorPreset preset = separatorInput.SelectedItem as SeparatorPreset;
            string value = preset != null && separatorInput.Text == preset.Label
                ? preset.Value : separatorInput.Text;
            SetSeparator(value, false);
        }

        private void SetSeparator(string value, bool updateControl)
        {
            string normalized = value ?? "/";
            bool changed = separator != normalized;
            separator = normalized;
            if (updateControl)
            {
                updatingSeparator = true;
                try
                {
                    int selected = -1;
                    for (int index = 0; index < separatorInput.Items.Count; ++index)
                        if (((SeparatorPreset)separatorInput.Items[index]).Value == normalized)
                        {
                            selected = index;
                            break;
                        }
                    separatorInput.SelectedIndex = selected;
                    if (selected < 0)
                        separatorInput.Text = normalized;
                }
                finally { updatingSeparator = false; }
            }
            if (!changed)
                return;
            RecomposeSubject();
            UpdateSummary();
            if (!applyingSettings)
                Raise(SeparatorChanged);
        }

        private sealed class SeparatorPreset
        {
            public readonly string Label;
            public readonly string Value;

            public SeparatorPreset(string label, string value)
            {
                Label = label;
                Value = value;
            }

            public override string ToString() { return Label; }
        }

        public double WidthMm
        {
            get { return (double)widthInput.Value; }
        }

        public double HeightMm
        {
            get { return (double)heightInput.Value; }
        }

        /// <summary>当前“取文字”快捷键；IsEmpty 表示未设置。</summary>
        public HotkeyBinding Hotkey
        {
            get { return hotkey; }
        }

        /// <summary>焦点是否落在主题、搜索、分隔符或尺寸输入框里。</summary>
        public bool IsTextInputFocused()
        {
            if (!ContainsFocus)
                return false;
            Control focused = FindFocusedControl(this);
            return focused is TextBoxBase || focused is NumericUpDown || focused is ComboBox ||
                focused is DataGridView;
        }

        private static Control FindFocusedControl(Control parent)
        {
            if (parent == null)
                return null;
            foreach (Control child in parent.Controls)
            {
                if (child.Focused)
                    return child;
                if (child.ContainsFocus)
                {
                    if (child is ComboBox)
                        return child;
                    Control nested = FindFocusedControl(child);
                    if (nested != null)
                        return nested;
                }
            }
            return null;
        }

        /// <summary>是否显示主题历史（设置页开关；关掉后不显示也不记录）。</summary>
        public bool ShowHistory
        {
            get { return showHistory; }
        }

        /// <summary>当前锁定的段数：重新取字时这些片段保留，新取的字接在后面。</summary>
        public int LockedSegments
        {
            get { return lockedFragments.Count; }
        }

        /// <summary>锁定/解锁前 N 段；N 超过已取段数时按实际段数锁定。</summary>
        private void ApplyLockedSegments(int requested, bool fromUser)
        {
            int count = Math.Max(0, Math.Min(20, requested));
            IList<string> available = pickedFragments != null
                ? (IList<string>)pickedFragments : lockedFragments;
            lockedFragments = new List<string>();
            count = Math.Min(count, available.Count);
            for (int i = 0; i < count; ++i)
                lockedFragments.Add(available[i]);
            if (lockInput != null && (int)lockInput.Value != count)
            {
                applyingSettings = true;
                try { lockInput.Value = count; }
                finally { applyingSettings = false; }
            }
            if (lockedFragments.Count > 0)
            {
                pickedFragments = lockedFragments.ToArray();
                RecomposeSubject();
            }
            if (fromUser && !applyingSettings)
                Raise(LockedSegmentsChanged);
        }

        /// <summary>从设置恢复锁定段数与片段（不改变当前主题）。</summary>
        private void ApplyLockedSettings(int count, List<string> fragments)
        {
            lockedFragments = new List<string>();
            if (fragments != null)
            {
                foreach (string value in fragments)
                {
                    if (lockedFragments.Count >= 20) break;
                    string trimmed = (value ?? String.Empty).Trim();
                    if (trimmed.Length > 0) lockedFragments.Add(trimmed);
                }
            }
            if (count >= 0 && count < lockedFragments.Count)
                lockedFragments.RemoveRange(count, lockedFragments.Count - count);
            if (lockInput != null)
            {
                applyingSettings = true;
                try { lockInput.Value = lockedFragments.Count; }
                finally { applyingSettings = false; }
            }
        }

        /// <summary>开始新一轮取字：有锁定片段时用它们起步（主题也回到锁定片段），否则按原逻辑清空。</summary>
        public void BeginPickingRound(bool restartingPick)
        {
            if (lockedFragments.Count > 0)
            {
                pickedFragments = lockedFragments.ToArray();
                RecomposeSubject();
                return;
            }
            pickedFragments = null;
            if (restartingPick)
                Subject = String.Empty;
            pickingSubjectReady = false;
        }
        /// <summary>取字成功后是否自动把当前主题复制到剪贴板（设置页开关，默认关）。</summary>
        public bool AutoCopyPicked
        {
            get { return autoCopyCheckBox != null && autoCopyCheckBox.Checked; }
        }

        /// <summary>把当前主题复制到剪贴板；主题为空或剪贴板被占用时返回 false。</summary>
        public bool CopySubjectToClipboard()
        {
            string text = Subject;
            if (String.IsNullOrWhiteSpace(text))
                return false;
            try
            {
                Clipboard.SetText(text);
                return true;
            }
            catch
            {
                return false;
            }
        }
        /// <summary>显示/隐藏主题历史：隐藏时把面板收成紧凑高度，打开时恢复原高度。</summary>
        private void ApplyHistoryVisibility(bool show, bool restoreHeight, int requestedHeight = -1)
        {
            showHistory = show;
            if (historyCheckBox != null && historyCheckBox.Checked != show)
                historyCheckBox.Checked = show;
            if (historyLayout != null)
                historyLayout.Visible = show;
            if (mainLayout != null && mainLayout.RowStyles.Count > 4)
                mainLayout.RowStyles[4] = show
                    ? new RowStyle(SizeType.Percent, 100F)
                    : new RowStyle(SizeType.Absolute, 0F);
            Size border = BorderSize();
            if (show)
            {
                MinimumSize = new Size(MinimumPanelWidth + border.Width,
                    MinimumPanelHeight + border.Height);
                int target = historyHiddenHeight > 0
                    ? historyHiddenHeight
                    : (requestedHeight > 0 ? requestedHeight : DefaultPanelHeight);
                if (restoreHeight && ClientSize.Height > CompactPanelHeight + 40)
                    target = ClientSize.Height;
                historyHiddenHeight = -1;
                ClientSize = new Size(ClientSize.Width, Math.Max(MinimumPanelHeight, target));
            }
            else
            {
                int height = requestedHeight > 0 ? requestedHeight : ClientSize.Height;
                if (height > CompactPanelHeight + 40)
                    historyHiddenHeight = height;
                // 设置页还开着就先不缩窗口，等返回主页面再收，免得把设置页截断。
                if (settingsPage == null || !settingsPage.Visible ||
                    ClientSize.Height <= CompactPanelHeight + 40)
                {
                    MinimumSize = new Size(MinimumPanelWidth + border.Width,
                        CompactPanelHeight + border.Height);
                    ClientSize = new Size(ClientSize.Width, CompactPanelHeight);
                }
            }
            RefreshHistory();
        }
        public void ApplySettings(PluginSettings settings)
        {
            if (settings == null)
                throw new ArgumentNullException("settings");

            applyingSettings = true;
            try
            {
                widthInput.Value = PluginSettings.ClampDimension(settings.WidthMm, 1.5);
                heightInput.Value = PluginSettings.ClampDimension(settings.HeightMm, 1.2);
                Separator = settings.Separator;
                OcrLanguage = settings.OcrLanguage;
                if (ocrReviewCheckBox != null)
                    ocrReviewCheckBox.Checked = settings.ShowOcrReview;
                if (autoCopyCheckBox != null)
                    autoCopyCheckBox.Checked = settings.AutoCopyPicked;
                AnnotStyle style = (settings.Style ?? AnnotStyle.Default()).Clone();
                style.Normalize();
                Style = style;
                history = new SubjectHistory(settings.SubjectHistory);
                int requestedHeight = PluginSettings.ClampPanelHeight(settings.PanelHeight, DefaultPanelHeight);
                ClientSize = new Size(
                    PluginSettings.ClampPanelWidth(settings.PanelWidth, DefaultPanelWidth),
                    requestedHeight);
                historyHiddenHeight = -1;
                ApplyHistoryVisibility(settings.ShowHistory, false, requestedHeight);
                ApplyLockedSettings(settings.LockedSegments, settings.LockedFragments);
            }
            finally
            {
                applyingSettings = false;
            }
            hotkey = HotkeyBinding.ParseOrDefault(settings.PickHotkey);
            UpdateHotkeyButton();
            UpdateSummary();
            UpdateStyleStatus();
            if (separatorInput != null)
                separatorInput.SelectionLength = 0;
        }

        public PluginSettings GetSettings()
        {
            return new PluginSettings {
                WidthMm = WidthMm,
                HeightMm = HeightMm,
                PickHotkey = hotkey.ToStorage(),
                Separator = Separator,
                OcrLanguage = OcrLanguage,
                ShowOcrReview = ShowOcrReview,
                ShowHistory = showHistory,
                AutoCopyPicked = AutoCopyPicked,
                LockedSegments = lockedFragments.Count,
                LockedFragments = new List<string>(lockedFragments),
                Style = (Style ?? AnnotStyle.Default()).Clone(),
                SubjectHistory = history.Export(),
                PanelWidth = ClientSize.Width,
                PanelHeight = ClientSize.Height
            };
        }

        /// <summary>新标注自动套用的样式；由插件在“编辑标注样式”确定后写回。</summary>
        public AnnotStyle Style { get; set; }

        /// <summary>区域识别完成后是否弹出校对窗；关闭则直接把识别结果并入主题/圈注。</summary>
        public bool ShowOcrReview
        {
            get { return ocrReviewCheckBox == null || ocrReviewCheckBox.Checked; }
        }

        /// <summary>设置页“标注样式”一行的状态文字。</summary>
        public void UpdateStyleStatus()
        {
            if (styleStatusLabel == null)
                return;
            AnnotStyle style = Style;
            if (style == null || !style.Enabled)
            {
                styleStatusLabel.Text = "未启用";
                styleStatusLabel.ForeColor = Muted;
                return;
            }
            string subject = String.IsNullOrEmpty(style.Subject) ? "不改主题" : style.Subject;
            styleStatusLabel.Text = (style.MeasureOnly ? "测量标注 · " : "所有新标注 · ") + subject;
            styleStatusLabel.ForeColor = Color.FromArgb(34, 181, 115);
        }

        // Modes: "picking", "stamping", and "paused"; aliases keep the host simple.
        public void SetMode(string mode, string status = null)
        {
            string normalized = (mode ?? String.Empty).Trim().ToLowerInvariant();
            if (normalized == "pick" || normalized == "picking" || normalized == "取字")
                currentMode = "picking";
            else if (normalized == "stamp" || normalized == "stamping" ||
                     normalized == "marking" || normalized == "标注中")
                currentMode = "stamping";
            else
                currentMode = "paused";

            if (status == null)
            {
                status = currentMode == "picking" ? "待取字" :
                    currentMode == "stamping" ? "标注中" : "已暂停";
            }
            statusLabel.Text = status;
            UpdateButtonState();
            UpdateStatusDot();
        }

        /// <summary>只改状态文字，不动当前模式（用于快捷键不可用等提示）。</summary>
        public void SetStatus(string text)
        {
            if (statusLabel != null)
                statusLabel.Text = text ?? String.Empty;
        }

        /// <summary>
        /// 处理快捷键录入期间的一次按键。由 ProcessCmdKey 转发；独立成公开方法也便于自动化验证。
        /// 返回 true 表示该按键已被录制流程消费。
        /// </summary>
        public bool HandleHotkeyKey(Keys keyData)
        {
            if (!capturingHotkey)
                return false;
            Keys key = keyData & Keys.KeyCode;
            if (key == Keys.Escape)
            {
                CancelHotkeyCapture();
                SetStatus("已取消快捷键设置");
                return true;
            }
            if (HotkeyBinding.IsModifierKey(key))
                return true;
            if (key == Keys.Back || key == Keys.Delete)
            {
                CancelHotkeyCapture();
                SetHotkey(HotkeyBinding.Empty);
                return true;
            }
            if (key == Keys.None)
                return true;
            CancelHotkeyCapture();
            SetHotkey(new HotkeyBinding(key, keyData & Keys.Modifiers));
            return true;
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (HandleHotkeyKey(keyData))
                return true;
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void BeginHotkeyCapture()
        {
            if (capturingHotkey)
            {
                CancelHotkeyCapture();
                return;
            }
            capturingHotkey = true;
            UpdateHotkeyButton();
            SetStatus("请按要使用的键（Esc 取消）");
            if (!hotkeyButton.Focused)
                hotkeyButton.Focus();
            Raise(HotkeyCaptureStarted);
        }

        private void CancelHotkeyCapture()
        {
            if (!capturingHotkey)
                return;
            capturingHotkey = false;
            UpdateHotkeyButton();
            Raise(HotkeyCaptureStopped);
        }

        /// <summary>快捷键引擎在键盘钩子里抓到按键后回调；value 为 null 表示用户按了 Esc。</summary>
        public void CompleteHotkeyCapture(HotkeyBinding value)
        {
            if (!capturingHotkey)
                return;
            capturingHotkey = false;
            if (value == null)
            {
                UpdateHotkeyButton();
                SetStatus("已取消快捷键设置");
                return;
            }
            SetHotkey(value);
        }

        private void SetHotkey(HotkeyBinding value)
        {
            HotkeyBinding normalized = value ?? HotkeyBinding.Empty;
            hotkey = normalized;
            UpdateHotkeyButton();
            // Applying the binding may replace this status with an error.
            SetStatus(hotkey.IsEmpty ? "快捷键已清除" : "快捷键已设为 " + hotkey.ToDisplay());
            Raise(HotkeyChanged);
            if (hotkey.IsEmpty)
                SetStatus("快捷键已清除");
        }

        private void UpdateHotkeyButton()
        {
            if (hotkeyButton == null)
                return;
            string display = hotkey.IsEmpty ? "未设置" : hotkey.ToDisplay();
            hotkeyButton.Text = capturingHotkey ? "请按组合键…" :
                hotkey.IsEmpty ? "未设置（点击设置）" : display;
            hotkeyButton.AccessibleName = "取文字快捷键：" + display;
            if (hotkeySummary != null)
            {
                hotkeySummary.Text = hotkey.IsEmpty ? "无" : display;
                hotkeySummary.ForeColor = hotkey.IsEmpty ? Muted : TextColor;
            }
            if (clearHotkeyButton != null)
                clearHotkeyButton.Enabled = !hotkey.IsEmpty && !capturingHotkey;
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                Raise(PauseRequested);
            }
            base.OnKeyDown(e);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Raise(PauseRequested);
                Hide();
            }
            base.OnFormClosing(e);
        }

        private void UpdateButtonState()
        {
            if (resumeButton == null)
                return;
            resumeButton.Enabled = currentMode != "stamping" &&
                !String.IsNullOrWhiteSpace(subjectBox.Text);
            pauseButton.Enabled = currentMode != "paused";
            pickButton.Enabled = true;
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            // MinimumSize 用的是窗口尺寸，客户区必须留出 MinimumPanelWidth × 最小客户区高度：
            // 否则拖到最小时主题历史表格只剩一条缝；关掉主题历史时用紧凑高度。
            Size border = BorderSize();
            int minimumHeight = showHistory ? MinimumPanelHeight : CompactPanelHeight;
            MinimumSize = new Size(MinimumPanelWidth + border.Width, minimumHeight + border.Height);
        }

        /// <summary>窗口边框与标题栏占用的尺寸（客户区之外的宽高）。</summary>
        private Size BorderSize()
        {
            Size border = new Size(Width - ClientSize.Width, Height - ClientSize.Height);
            if (border.Width <= 0 || border.Height <= 0)
                border = new Size(16, 39);
            return border;
        }

        private void DimensionValueChanged(object sender, EventArgs e)
        {
            UpdateSummary();
            if (!applyingSettings)
                Raise(DimensionsChanged);
        }

        private static void Raise(Action handler)
        {
            if (handler != null)
                handler();
        }

        /// <summary>控件首选高度；布局信息还不完整时回落到给定值。</summary>
        private static int PreferredHeight(Control control, int fallback)
        {
            int height = control.PreferredSize.Height;
            if (height <= 0) height = control.Height;
            return height > 0 ? height : fallback;
        }

        /// <summary>在给定行高里把控件垂直居中：Dock=Fill 加上下相等的边距，净高正好等于首选高度。</summary>
        private static Padding TopCentered(Control control, int rowHeight)
        {
            int preferred = PreferredHeight(control, control.Height);
            int inset = Math.Max(0, (rowHeight - preferred) / 2);
            return new Padding(0, inset, 0, inset);
        }

        private static Label MakeLabel(string text, string accessibleName)
        {
            return new Label {
                Text = text,
                AccessibleName = accessibleName,
                Dock = DockStyle.Fill,
                Margin = Padding.Empty,
                TextAlign = ContentAlignment.MiddleLeft
            };
        }

        private static NumericUpDown MakeDimensionInput(string accessibleName, int tabIndex)
        {
            return new NumericUpDown {
                Minimum = 0.1M,
                Maximum = 100M,
                DecimalPlaces = 2,
                Increment = 0.1M,
                Dock = DockStyle.Top,
                TextAlign = HorizontalAlignment.Right,
                AccessibleName = accessibleName,
                TabIndex = tabIndex
            };
        }

        private static Button MakeButton(string text, int tabIndex)
        {
            return new Button {
                Text = text,
                AccessibleName = text,
                Dock = DockStyle.Fill,
                UseVisualStyleBackColor = true,
                TabIndex = tabIndex
            };
        }
    }

    [XmlRoot("CircleStampSettings")]
    public sealed class PluginSettings
    {
        public PluginSettings()
        {
            WidthMm = 1.5;
            HeightMm = 1.2;
            PickHotkey = HotkeyBinding.Default.ToStorage();
            Separator = "/";
            OcrLanguage = String.Empty;
            ShowOcrReview = false;
            ShowHistory = false;
            AutoCopyPicked = false;
            LockedSegments = 0;
            LockedFragments = new List<string>();
            SubjectHistory = new List<SubjectHistoryEntry>();
            PanelWidth = StampPanel.DefaultPanelWidth;
            PanelHeight = StampPanel.DefaultPanelHeight;
            Style = new AnnotStyle();
        }

        public double WidthMm { get; set; }
        public double HeightMm { get; set; }

        /// <summary>"Ctrl+Alt+P" 形式的快捷键文本；"None" 表示不注册。</summary>
        public string PickHotkey { get; set; }
        public string Separator { get; set; }
        public string OcrLanguage { get; set; }

        /// <summary>区域识别完成后是否弹出校对窗；默认开，旧 settings.xml 没有这一项也按开处理。</summary>
        public bool ShowOcrReview { get; set; }

        /// <summary>是否显示主题历史；默认开，旧 settings.xml 没有这一项也按开处理。</summary>
        public bool ShowHistory { get; set; }

        /// <summary>取字成功后是否自动把当前主题复制到剪贴板；默认关。</summary>
        public bool AutoCopyPicked { get; set; }

        /// <summary>锁定的段数：重新取字时这些片段保留。</summary>
        public int LockedSegments { get; set; }

        /// <summary>被锁定的片段内容（与 LockedSegments 一起保存，重开面板后仍可沿用）。</summary>
        public List<string> LockedFragments { get; set; }
        public List<SubjectHistoryEntry> SubjectHistory { get; set; }

        /// <summary>新标注自动套用的样式（字段/颜色/边框/测量参数）。</summary>
        public AnnotStyle Style { get; set; }

        /// <summary>面板客户区宽度；重启后按它恢复窗口大小。</summary>
        public int PanelWidth { get; set; }

        /// <summary>面板客户区高度；重启后按它恢复窗口大小。</summary>
        public int PanelHeight { get; set; }

        public static PluginSettings Load(string path)
        {
            try
            {
                if (!File.Exists(path))
                    return new PluginSettings();
                XmlReaderSettings readerSettings = new XmlReaderSettings {
                    DtdProcessing = DtdProcessing.Prohibit,
                    XmlResolver = null
                };
                using (XmlReader reader = XmlReader.Create(path, readerSettings))
                {
                    PluginSettings settings = (PluginSettings)
                        new XmlSerializer(typeof(PluginSettings)).Deserialize(reader);
                    if (settings == null)
                        return new PluginSettings();
                    settings.WidthMm = (double)ClampDimension(settings.WidthMm, 1.5);
                    settings.HeightMm = (double)ClampDimension(settings.HeightMm, 1.2);
                    settings.PickHotkey = HotkeyBinding.ParseOrDefault(settings.PickHotkey).ToStorage();
                    if (settings.Separator == null)
                        settings.Separator = "/";
                    settings.OcrLanguage = OcrService.NormalizeLanguagePreference(settings.OcrLanguage);
                    settings.Style = NormalizeStyle(settings.Style);
                    settings.SubjectHistory = new SubjectHistory(settings.SubjectHistory).Export();
                    settings.LockedSegments = Math.Max(0, Math.Min(20, settings.LockedSegments));
                    if (settings.LockedFragments == null) settings.LockedFragments = new List<string>();
                    settings.PanelWidth = ClampPanelWidth(settings.PanelWidth, StampPanel.DefaultPanelWidth);
                    settings.PanelHeight = ClampPanelHeight(settings.PanelHeight, StampPanel.DefaultPanelHeight);
                    return settings;
                }
            }
            catch (Exception)
            {
                return new PluginSettings();
            }
        }

        public bool Save(string path)
        {
            try
            {
                string directory = Path.GetDirectoryName(path);
                if (!String.IsNullOrEmpty(directory))
                    Directory.CreateDirectory(directory);
                PluginSettings sanitized = new PluginSettings {
                    WidthMm = (double)ClampDimension(WidthMm, 1.5),
                    HeightMm = (double)ClampDimension(HeightMm, 1.2),
                    PickHotkey = HotkeyBinding.ParseOrDefault(PickHotkey).ToStorage(),
                    Separator = Separator ?? "/",
                    OcrLanguage = OcrService.NormalizeLanguagePreference(OcrLanguage),
                    ShowOcrReview = ShowOcrReview,
                    ShowHistory = ShowHistory,
                    AutoCopyPicked = AutoCopyPicked,
                    LockedSegments = LockedSegments,
                    LockedFragments = LockedFragments == null ? new List<string>() : new List<string>(LockedFragments),
                    Style = NormalizeStyle(Style),
                    SubjectHistory = new SubjectHistory(SubjectHistory).Export(),
                    PanelWidth = ClampPanelWidth(PanelWidth, StampPanel.DefaultPanelWidth),
                    PanelHeight = ClampPanelHeight(PanelHeight, StampPanel.DefaultPanelHeight)
                };
                XmlWriterSettings writerSettings = new XmlWriterSettings {
                    Indent = true,
                    CloseOutput = true
                };
                string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try
                {
                    using (XmlWriter writer = XmlWriter.Create(temporary, writerSettings))
                        new XmlSerializer(typeof(PluginSettings)).Serialize(writer, sanitized);
                    if (File.Exists(path)) File.Replace(temporary, path, null);
                    else File.Move(temporary, path);
                }
                finally
                {
                    if (File.Exists(temporary)) File.Delete(temporary);
                }
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>反序列化得到的样式可能为 null 或数值越界，统一夹回范围。</summary>
        public static AnnotStyle NormalizeStyle(AnnotStyle style)
        {
            AnnotStyle normalized = (style ?? AnnotStyle.Default()).Clone();
            normalized.Normalize();
            return normalized;
        }

        internal static decimal ClampDimension(double value, double fallback)        {
            if (Double.IsNaN(value) || Double.IsInfinity(value))
                value = fallback;
            return Decimal.Round((decimal)Math.Min(100, Math.Max(0.1, value)), 2);
        }

        /// <summary>窗口宽度：非正数回落到默认值，然后夹在最小与 4000 之间。</summary>
        internal static int ClampPanelWidth(int value, int fallback)
        {
            if (value <= 0) value = fallback;
            return Math.Min(4000, Math.Max(StampPanel.MinimumPanelWidth, value));
        }

        /// <summary>窗口高度：非正数回落到默认值，然后夹在最小与 4000 之间。</summary>
        internal static int ClampPanelHeight(int value, int fallback)
        {
            if (value <= 0) value = fallback;
            return Math.Min(4000, Math.Max(StampPanel.MinimumPanelHeight, value));
        }
    }
}
