using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace LarpHelper
{
    public sealed class MainForm : Form
    {
        private readonly string baseDir;
        private readonly bool initialCheckOnly;
        private readonly UserSettings settings;
        private readonly string[] stepStates = new string[6];
        private readonly List<string> logHistory = new List<string>();

        private TabControl tabs;
        private TabPage setupPage;
        private TabPage diagnosticsPage;
        private Label titleLabel;
        private Label subtitleLabel;
        private Label languageLabel;
        private ComboBox languageCombo;
        private ListBox stepList;
        private Label pathHint;
        private Label larpCaption;
        private Label gameCaption;
        private Label gpuCaption;
        private Label planCaption;
        private Label packageCaption;
        private Label systemCaption;
        private TextBox larpBox;
        private TextBox gameBox;
        private ComboBox gpuCombo;
        private TextBox planBox;
        private TextBox packageBox;
        private TextBox systemBox;
        private Button larpBrowse;
        private Button gameBrowse;
        private Label logCaption;
        private Label statusLabel;
        private TextBox logBox;
        private Button startButton;
        private Button checkButton;
        private Button closeButton;
        private ProgressBar progress;

        private Label searchHintLabel;
        private TextBox queryBox;
        private Button searchButton;
        private RichTextBox resultBox;
        private Button analyzeButton;
        private Button zipButton;
        private Button guideButton;
        private Label knowledgeLabel;

        private string larpRoot;
        private string gameDir;
        private RuntimePackageInfo packageInfo;
        private SystemReport systemReport;
        private string logFile;
        private bool busy;
        private bool hasRun;
        private bool changingLanguage;

        public MainForm(string[] args, UserSettings loadedSettings)
        {
            baseDir = ProcessTools.NormalizeDirectory(Path.GetDirectoryName(Application.ExecutablePath));
            initialCheckOnly = args.Any(a => string.Equals(a, "/check", StringComparison.OrdinalIgnoreCase));
            settings = loadedSettings ?? new UserSettings { Language = "en" };
            I18n.SetLanguage(settings.Language);
            InitializeUi();
            try { Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            Shown += OnShown;
        }

        private void InitializeUi()
        {
            Text = I18n.T("appName");
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(1040, 780);
            MinimumSize = new Size(1000, 740);
            BackColor = Color.FromArgb(247, 249, 252);
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = new Font(I18n.IsChinese ? "Microsoft YaHei UI" : "Segoe UI", 9F);

            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.Padding = new Padding(16);
            root.ColumnCount = 1;
            root.RowCount = 3;
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 70));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
            Controls.Add(root);

            TableLayoutPanel header = new TableLayoutPanel();
            header.Dock = DockStyle.Fill;
            header.ColumnCount = 4;
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 64));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 148));
            root.Controls.Add(header, 0, 0);

            PictureBox iconBox = new PictureBox();
            iconBox.Size = new Size(54, 54);
            iconBox.Margin = new Padding(0, 3, 8, 3);
            iconBox.SizeMode = PictureBoxSizeMode.Zoom;
            try
            {
                using (Icon appIcon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath)) iconBox.Image = appIcon.ToBitmap();
            }
            catch { }
            header.Controls.Add(iconBox, 0, 0);

            TableLayoutPanel headingText = new TableLayoutPanel();
            headingText.Dock = DockStyle.Fill;
            headingText.RowCount = 2;
            headingText.RowStyles.Add(new RowStyle(SizeType.Absolute, 33));
            headingText.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            titleLabel = new Label();
            titleLabel.Dock = DockStyle.Fill;
            titleLabel.Font = new Font(Font.FontFamily, 16F, FontStyle.Bold);
            titleLabel.UseMnemonic = false;
            headingText.Controls.Add(titleLabel, 0, 0);
            subtitleLabel = new Label();
            subtitleLabel.Dock = DockStyle.Fill;
            subtitleLabel.ForeColor = Color.DimGray;
            subtitleLabel.AutoEllipsis = true;
            headingText.Controls.Add(subtitleLabel, 0, 1);
            header.Controls.Add(headingText, 1, 0);

            languageLabel = new Label();
            languageLabel.AutoSize = true;
            languageLabel.Anchor = AnchorStyles.Right;
            languageLabel.Margin = new Padding(8, 0, 8, 0);
            header.Controls.Add(languageLabel, 2, 0);
            languageCombo = new ComboBox();
            languageCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            languageCombo.Dock = DockStyle.Fill;
            languageCombo.Margin = new Padding(0, 16, 0, 16);
            languageCombo.Items.Add(new LanguageItem { Code = "en", Label = "English" });
            languageCombo.Items.Add(new LanguageItem { Code = "zh-CN", Label = "简体中文" });
            languageCombo.SelectedIndexChanged += LanguageChanged;
            header.Controls.Add(languageCombo, 3, 0);

            tabs = new TabControl();
            tabs.Dock = DockStyle.Fill;
            root.Controls.Add(tabs, 0, 1);
            setupPage = new TabPage();
            diagnosticsPage = new TabPage();
            tabs.TabPages.Add(setupPage);
            tabs.TabPages.Add(diagnosticsPage);
            BuildSetupPage();
            BuildDiagnosticsPage();

            TableLayoutPanel buttons = new TableLayoutPanel();
            buttons.Dock = DockStyle.Fill;
            buttons.ColumnCount = 4;
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 205));
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 215));
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 105));
            root.Controls.Add(buttons, 0, 2);
            startButton = new Button();
            startButton.Dock = DockStyle.Fill;
            startButton.BackColor = Color.FromArgb(220, 235, 250);
            startButton.Click += async delegate { await RunWorkflow(false); };
            buttons.Controls.Add(startButton, 0, 0);
            checkButton = new Button();
            checkButton.Dock = DockStyle.Fill;
            checkButton.Click += async delegate { await RunWorkflow(true); };
            buttons.Controls.Add(checkButton, 1, 0);
            progress = new ProgressBar();
            progress.Style = ProgressBarStyle.Marquee;
            progress.MarqueeAnimationSpeed = 25;
            progress.Visible = false;
            progress.Height = 18;
            progress.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            progress.Margin = new Padding(18, 0, 18, 0);
            buttons.Controls.Add(progress, 2, 0);
            closeButton = new Button();
            closeButton.Dock = DockStyle.Fill;
            closeButton.Click += delegate { Close(); };
            buttons.Controls.Add(closeButton, 3, 0);

            FormClosing += delegate(object sender, FormClosingEventArgs e)
            {
                if (busy)
                {
                    e.Cancel = true;
                    MessageBox.Show(this, I18n.T("busyClose"), I18n.T("appName"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                try { SaveSettings(); } catch (Exception ex) { Log(I18n.F("settingsWarning", ex.Message)); }
            };
            ApplyLanguage();
        }

        private void BuildSetupPage()
        {
            TableLayoutPanel layout = new TableLayoutPanel();
            layout.Dock = DockStyle.Fill;
            layout.ColumnCount = 2;
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 220));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            setupPage.Controls.Add(layout);

            TableLayoutPanel left = new TableLayoutPanel();
            left.Dock = DockStyle.Fill;
            left.RowCount = 2;
            left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            left.RowStyles.Add(new RowStyle(SizeType.Absolute, 76));
            layout.Controls.Add(left, 0, 0);
            stepList = new ListBox();
            stepList.Dock = DockStyle.Fill;
            stepList.IntegralHeight = false;
            stepList.Margin = new Padding(3, 3, 10, 3);
            left.Controls.Add(stepList, 0, 0);
            pathHint = new Label();
            pathHint.Dock = DockStyle.Fill;
            pathHint.ForeColor = Color.DimGray;
            left.Controls.Add(pathHint, 0, 1);

            TableLayoutPanel right = new TableLayoutPanel();
            right.Dock = DockStyle.Fill;
            right.ColumnCount = 1;
            for (int i = 0; i < 6; i++) right.RowStyles.Add(new RowStyle(SizeType.Absolute, 35));
            right.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
            right.RowStyles.Add(new RowStyle(SizeType.Absolute, 27));
            right.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            right.RowCount = 9;
            layout.Controls.Add(right, 1, 0);

            TableLayoutPanel larpRow = MakePathRow(false, out larpBox, out larpBrowse);
            larpCaption = (Label)larpRow.Controls[0];
            larpBrowse.Click += delegate { BrowseLarp(); };
            right.Controls.Add(larpRow, 0, 0);
            TableLayoutPanel gameRow = MakePathRow(true, out gameBox, out gameBrowse);
            gameCaption = (Label)gameRow.Controls[0];
            gameBrowse.Click += delegate { BrowseGame(); };
            right.Controls.Add(gameRow, 0, 1);

            TableLayoutPanel gpuRow = MakeTextRow(out gpuCombo);
            gpuCaption = (Label)gpuRow.Controls[0];
            gpuCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            gpuCombo.SelectedIndexChanged += delegate { UpdateRecommendationText(); };
            right.Controls.Add(gpuRow, 0, 2);
            TableLayoutPanel planRow = MakeTextRow(out planBox);
            planCaption = (Label)planRow.Controls[0];
            planBox.ReadOnly = true;
            planBox.BackColor = Color.White;
            right.Controls.Add(planRow, 0, 3);
            TableLayoutPanel packageRow = MakeTextRow(out packageBox);
            packageCaption = (Label)packageRow.Controls[0];
            packageBox.ReadOnly = true;
            packageBox.BackColor = Color.White;
            right.Controls.Add(packageRow, 0, 4);
            TableLayoutPanel systemRow = MakeTextRow(out systemBox);
            systemCaption = (Label)systemRow.Controls[0];
            systemBox.ReadOnly = true;
            systemBox.BackColor = Color.White;
            right.Controls.Add(systemRow, 0, 5);

            statusLabel = new Label();
            statusLabel.Dock = DockStyle.Fill;
            statusLabel.ForeColor = Color.FromArgb(25, 75, 125);
            statusLabel.AutoEllipsis = true;
            right.Controls.Add(statusLabel, 0, 6);
            logCaption = new Label();
            logCaption.Dock = DockStyle.Fill;
            logCaption.Font = new Font(Font, FontStyle.Bold);
            right.Controls.Add(logCaption, 0, 7);
            logBox = new TextBox();
            logBox.Dock = DockStyle.Fill;
            logBox.Multiline = true;
            logBox.ReadOnly = true;
            logBox.ScrollBars = ScrollBars.Vertical;
            logBox.BackColor = Color.White;
            right.Controls.Add(logBox, 0, 8);
        }

        private static TableLayoutPanel MakePathRow(bool game, out TextBox box, out Button browse)
        {
            TableLayoutPanel row = new TableLayoutPanel();
            row.Dock = DockStyle.Fill;
            row.ColumnCount = 3;
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 125));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 88));
            Label label = new Label();
            label.Dock = DockStyle.Fill;
            label.TextAlign = ContentAlignment.MiddleLeft;
            row.Controls.Add(label, 0, 0);
            box = new TextBox();
            box.Dock = DockStyle.Fill;
            box.Margin = new Padding(3, 4, 3, 3);
            row.Controls.Add(box, 1, 0);
            browse = new Button();
            browse.Dock = DockStyle.Fill;
            browse.Margin = new Padding(3, 2, 3, 3);
            row.Controls.Add(browse, 2, 0);
            return row;
        }

        private static TableLayoutPanel MakeTextRow(out ComboBox combo)
        {
            TableLayoutPanel row = MakeTextRowBase();
            combo = new ComboBox();
            combo.Dock = DockStyle.Fill;
            combo.Margin = new Padding(3, 4, 3, 3);
            row.Controls.Add(combo, 1, 0);
            return row;
        }

        private static TableLayoutPanel MakeTextRow(out TextBox box)
        {
            TableLayoutPanel row = MakeTextRowBase();
            box = new TextBox();
            box.Dock = DockStyle.Fill;
            box.Margin = new Padding(3, 4, 3, 3);
            row.Controls.Add(box, 1, 0);
            return row;
        }

        private static TableLayoutPanel MakeTextRowBase()
        {
            TableLayoutPanel row = new TableLayoutPanel();
            row.Dock = DockStyle.Fill;
            row.ColumnCount = 2;
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 125));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            Label label = new Label();
            label.Dock = DockStyle.Fill;
            label.TextAlign = ContentAlignment.MiddleLeft;
            row.Controls.Add(label, 0, 0);
            return row;
        }

        private void BuildDiagnosticsPage()
        {
            TableLayoutPanel layout = new TableLayoutPanel();
            layout.Dock = DockStyle.Fill;
            layout.RowCount = 5;
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 45));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
            diagnosticsPage.Controls.Add(layout);

            searchHintLabel = new Label();
            searchHintLabel.Dock = DockStyle.Fill;
            searchHintLabel.ForeColor = Color.DimGray;
            layout.Controls.Add(searchHintLabel, 0, 0);
            TableLayoutPanel queryRow = new TableLayoutPanel();
            queryRow.Dock = DockStyle.Fill;
            queryRow.ColumnCount = 2;
            queryRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            queryRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
            layout.Controls.Add(queryRow, 0, 1);
            queryBox = new TextBox();
            queryBox.Dock = DockStyle.Fill;
            queryBox.Margin = new Padding(3, 4, 3, 3);
            queryBox.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) { SearchDiagnostics(); e.SuppressKeyPress = true; }
            };
            queryRow.Controls.Add(queryBox, 0, 0);
            searchButton = new Button();
            searchButton.Dock = DockStyle.Fill;
            searchButton.Click += delegate { SearchDiagnostics(); };
            queryRow.Controls.Add(searchButton, 1, 0);

            resultBox = new RichTextBox();
            resultBox.Dock = DockStyle.Fill;
            resultBox.ReadOnly = true;
            resultBox.BackColor = Color.White;
            resultBox.DetectUrls = true;
            resultBox.LinkClicked += delegate(object sender, LinkClickedEventArgs e)
            {
                try { ProcessTools.OpenUrl(e.LinkText); } catch (Exception ex) { ProcessTools.ShowError(this, ex.Message); }
            };
            layout.Controls.Add(resultBox, 0, 2);

            TableLayoutPanel actions = new TableLayoutPanel();
            actions.Dock = DockStyle.Fill;
            actions.ColumnCount = 3;
            actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33));
            actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33));
            actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34));
            layout.Controls.Add(actions, 0, 3);
            analyzeButton = new Button();
            analyzeButton.Dock = DockStyle.Fill;
            analyzeButton.Click += delegate { AnalyzeLatestLogs(); };
            actions.Controls.Add(analyzeButton, 0, 0);
            zipButton = new Button();
            zipButton.Dock = DockStyle.Fill;
            zipButton.Click += async delegate { await CreateZipLogs(); };
            actions.Controls.Add(zipButton, 1, 0);
            guideButton = new Button();
            guideButton.Dock = DockStyle.Fill;
            guideButton.Click += delegate
            {
                try { ProcessTools.OpenUrl("https://github.com/larpcity/larp/blob/main/docs/troubleshooting-and-crashes.md"); }
                catch (Exception ex) { ProcessTools.ShowError(this, ex.Message); }
            };
            actions.Controls.Add(guideButton, 2, 0);
            knowledgeLabel = new Label();
            knowledgeLabel.Dock = DockStyle.Fill;
            knowledgeLabel.ForeColor = Color.DimGray;
            knowledgeLabel.AutoEllipsis = true;
            layout.Controls.Add(knowledgeLabel, 0, 4);
        }

        private void ApplyLanguage()
        {
            changingLanguage = true;
            try
            {
                Font = new Font(I18n.IsChinese ? "Microsoft YaHei UI" : "Segoe UI", 9F);
                titleLabel.Font = new Font(Font.FontFamily, 16F, FontStyle.Bold);
                Text = I18n.T("appName");
                titleLabel.Text = I18n.T("appName");
                subtitleLabel.Text = I18n.T("subtitle");
                languageLabel.Text = I18n.T("language");
                setupPage.Text = I18n.T("setupTab");
                diagnosticsPage.Text = I18n.T("diagnosticsTab");
                larpCaption.Text = I18n.T("larpFolder");
                gameCaption.Text = I18n.T("gameFolder");
                gpuCaption.Text = I18n.T("gpu");
                planCaption.Text = I18n.T("plan");
                packageCaption.Text = I18n.T("package");
                systemCaption.Text = I18n.T("system");
                larpBrowse.Text = I18n.T("browse");
                gameBrowse.Text = I18n.T("browse");
                startButton.Text = I18n.T("start");
                checkButton.Text = I18n.T("check");
                closeButton.Text = I18n.T("close");
                logCaption.Text = I18n.T("logCaption");
                pathHint.Text = I18n.T("noChanges");
                searchHintLabel.Text = I18n.T("searchHint") + "\r\n" + I18n.T("searchPlaceholder");
                searchButton.Text = I18n.T("search");
                analyzeButton.Text = I18n.T("analyzeLogs");
                zipButton.Text = I18n.T("zipLogs");
                guideButton.Text = I18n.T("officialGuide");
                knowledgeLabel.Text = I18n.T("knowledgeVersion");
                languageCombo.SelectedIndex = I18n.IsChinese ? 1 : 0;
                RefreshStepList();
                UpdateRecommendationText();
                if (!hasRun && !busy) statusLabel.Text = I18n.T("ready");
            }
            finally { changingLanguage = false; }
        }

        private void LanguageChanged(object sender, EventArgs e)
        {
            if (changingLanguage) return;
            LanguageItem selected = languageCombo.SelectedItem as LanguageItem;
            if (selected == null) return;
            I18n.SetLanguage(selected.Code);
            ApplyLanguage();
            try { SaveSettings(); } catch (Exception ex) { Log(I18n.F("settingsWarning", ex.Message)); }
        }

        private void OnShown(object sender, EventArgs e)
        {
            string initialLarp = settings.LarpRoot;
            if (string.IsNullOrWhiteSpace(initialLarp) || !File.Exists(Path.Combine(ProcessTools.TryResolveLarpRoot(initialLarp) ?? "", "bin", "larp.exe")))
                initialLarp = File.Exists(Path.Combine(baseDir, "bin", "larp.exe")) ? baseDir : Path.Combine(baseDir, "Larp");
            larpBox.Text = initialLarp ?? "";
            gameBox.Text = settings.GameDir ?? "";
            if (string.IsNullOrWhiteSpace(gameBox.Text))
            {
                try { gameBox.Text = ProcessTools.ReadGameDir(ProcessTools.ResolveLarpRoot(initialLarp)) ?? ""; } catch { }
            }
            Log(I18n.T("startup"));
            statusLabel.Text = I18n.T("ready");
            resultBox.Text = I18n.T("searchHint") + "\r\n\r\n" + I18n.T("knowledgeVersion");
            if (initialCheckOnly) BeginInvoke(new Action(async () => await RunWorkflow(true)));
        }

        private void BrowseLarp()
        {
            using (FolderBrowserDialog dialog = new FolderBrowserDialog())
            {
                dialog.Description = I18n.T("selectLarp");
                dialog.ShowNewFolderButton = false;
                if (Directory.Exists(larpBox.Text)) dialog.SelectedPath = larpBox.Text;
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                larpBox.Text = ProcessTools.ResolveLarpRoot(dialog.SelectedPath);
                if (string.IsNullOrWhiteSpace(gameBox.Text))
                {
                    try { gameBox.Text = ProcessTools.ReadGameDir(larpBox.Text) ?? ""; } catch { }
                }
            }
        }

        private void BrowseGame()
        {
            using (FolderBrowserDialog dialog = new FolderBrowserDialog())
            {
                dialog.Description = I18n.T("selectGame");
                dialog.ShowNewFolderButton = false;
                if (Directory.Exists(gameBox.Text)) dialog.SelectedPath = gameBox.Text;
                if (dialog.ShowDialog(this) == DialogResult.OK) gameBox.Text = dialog.SelectedPath;
            }
        }

        private void SaveSettings()
        {
            settings.Language = I18n.Current;
            settings.LarpRoot = larpBox.Text.Trim();
            settings.GameDir = gameBox.Text.Trim();
            SettingsStore.Save(settings);
        }

        private void RefreshStepList()
        {
            int selected = stepList.SelectedIndex;
            stepList.Items.Clear();
            for (int i = 0; i < stepStates.Length; i++)
            {
                if (string.IsNullOrEmpty(stepStates[i])) stepStates[i] = "waiting";
                stepList.Items.Add(string.Format("[{0}] {1}. {2}", I18n.T(stepStates[i]), i + 1, I18n.T("step" + i)));
            }
            if (selected >= 0 && selected < stepList.Items.Count) stepList.SelectedIndex = selected;
        }

        private void SetStep(int index, string state)
        {
            stepStates[index] = state;
            RefreshStepList();
            stepList.SelectedIndex = index;
            stepList.Refresh();
        }

        private void SetStatus(string text)
        {
            statusLabel.Text = text;
            statusLabel.Refresh();
        }

        private void Log(string text)
        {
            string line = string.Format("[{0}] {1}", DateTime.Now.ToString("HH:mm:ss"), text ?? "");
            logHistory.Add(line);
            if (!logBox.IsDisposed)
            {
                logBox.AppendText(line + Environment.NewLine);
                logBox.ScrollToCaret();
            }
            if (!string.IsNullOrEmpty(logFile))
            {
                try { File.AppendAllText(logFile, line + Environment.NewLine, Encoding.UTF8); } catch { }
            }
        }

        private void SetBusy(bool value)
        {
            busy = value;
            if (IsDisposed) return;
            startButton.Enabled = !value;
            checkButton.Enabled = !value;
            closeButton.Enabled = !value;
            larpBrowse.Enabled = !value;
            gameBrowse.Enabled = !value;
            larpBox.ReadOnly = value;
            gameBox.ReadOnly = value;
            gpuCombo.Enabled = !value;
            zipButton.Enabled = !value;
            analyzeButton.Enabled = !value;
            progress.Visible = value;
        }

        private void ValidateRuntime(string root)
        {
            ProcessTools.AssertPortablePath(root, I18n.T("larpFolder"));
            string[] files = { "configure.cmd", "series-s.cmd", "series-x.cmd", "options.ini", "bin\\larp.exe" };
            foreach (string relative in files)
                if (!File.Exists(Path.Combine(root, relative))) throw new InvalidOperationException(I18n.F("missingRuntimeFile", relative));
            string[] directories = { "bin\\shader-replace", "bin\\dlss", "bin\\fsr", "bin\\D3D12" };
            foreach (string relative in directories)
            {
                string path = Path.Combine(root, relative);
                if (!Directory.Exists(path) || !Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories).Any())
                    throw new InvalidOperationException(I18n.F("missingRuntimeFile", relative));
            }
            List<string> missing = new List<string>();
            string system32 = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "System32");
            foreach (string name in new[] { "msvcp140.dll", "vcruntime140.dll" })
                if (!File.Exists(Path.Combine(system32, name))) missing.Add(name);
            if (missing.Count > 0) throw new InvalidOperationException(I18n.F("missingVcruntime", string.Join(", ", missing.ToArray())));
        }

        private void ValidateGame(string path)
        {
            ProcessTools.AssertPortablePath(path, I18n.T("gameFolder"));
            if (!Directory.Exists(path)) throw new InvalidOperationException(I18n.T("missingGame"));
            foreach (string relative in new[] { "game_scarlett_master.exe", "appdata0.rpf", "common.rpf", "levels.rpf" })
            {
                string file = Path.Combine(path, relative);
                if (!File.Exists(file) || new FileInfo(file).Length == 0)
                    throw new InvalidOperationException(I18n.F("badGameFile", relative));
            }
            string texture = Path.Combine(path, "data", "ttdb", "graphics", "ttdb_graphics.ttpf");
            if (!File.Exists(texture)) throw new InvalidOperationException(I18n.F("badGameFile", "data\\ttdb\\graphics\\ttdb_graphics.ttpf"));
            long length = new FileInfo(texture).Length;
            if (length != 34411776L) throw new InvalidOperationException(I18n.F("badTexture", length));
        }

        private void UpdateRecommendationText()
        {
            if (planBox == null) return;
            GpuInfo gpu = gpuCombo.SelectedItem as GpuInfo;
            if (gpu == null) { planBox.Text = ""; return; }
            string plan = gpu.Profile == "series-x" ? I18n.T("seriesX") : I18n.T("seriesS");
            if (gpu.StreamBudgetMB > 0) plan += I18n.F("streamAdvice", gpu.StreamBudgetMB);
            planBox.Text = plan;
        }

        private GpuInfo SelectedGpu { get { return gpuCombo.SelectedItem as GpuInfo; } }

        private async Task<int> QueryNvHeap()
        {
            ProcessResult result = await ProcessTools.RunCaptureAsync(Path.Combine(larpRoot, "bin", "larp.exe"), "--lang en nv-profile", larpRoot);
            if (result.ExitCode != 0)
                throw new InvalidOperationException("nv-profile " + ProcessTools.FormatExitCode(result.ExitCode) + "\r\n" + result.Output);
            return ProcessTools.ParseNvHeap(result);
        }

        private void InitializeFileLog()
        {
            Directory.CreateDirectory(SettingsStore.LogDirectory);
            logFile = Path.Combine(SettingsStore.LogDirectory, "helper-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".log");
            File.WriteAllLines(logFile, logHistory.ToArray(), Encoding.UTF8);
            Log("Log: " + logFile);
        }

        private async Task ApplyNvidiaWithElevation(int heapMB)
        {
            if (ProcessTools.IsAdministrator())
            {
                ProcessResult direct = await ProcessTools.RunCaptureAsync(Path.Combine(larpRoot, "bin", "larp.exe"), "--lang en nv-profile --mb " + heapMB, larpRoot);
                if (!string.IsNullOrWhiteSpace(direct.Output)) Log(direct.Output);
                if (direct.ExitCode != 0) throw new InvalidOperationException(I18n.F("adminFailed", direct.ExitCode));
                return;
            }
            Log(I18n.T("adminRequired"));
            SetStatus(I18n.T("adminRequired"));
            AdminState state = new AdminState { LarpRoot = larpRoot, HeapMB = heapMB, Language = I18n.Current };
            string argument = Convert.ToBase64String(Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(state)));
            ProcessStartInfo info = new ProcessStartInfo();
            info.FileName = Application.ExecutablePath;
            info.Arguments = "/nv-admin:" + argument;
            info.WorkingDirectory = baseDir;
            info.UseShellExecute = true;
            info.Verb = "runas";
            Process process;
            try { process = Process.Start(info); }
            catch (Win32Exception ex)
            {
                if (ex.NativeErrorCode == 1223) throw new InvalidOperationException(I18n.T("adminCancelled"));
                throw;
            }
            using (process) await Task.Run(new Action(process.WaitForExit));
            if (process.ExitCode != 0) throw new InvalidOperationException(I18n.F("adminFailed", process.ExitCode));
        }

        private async Task RunWorkflow(bool checkOnly)
        {
            if (busy) return;
            SetBusy(true);
            hasRun = true;
            for (int i = 0; i < stepStates.Length; i++) SetStep(i, "waiting");
            try
            {
                SetStep(0, "running");
                SetStatus(I18n.T("step0"));
                if (!Environment.Is64BitOperatingSystem || Environment.OSVersion.Version.Major < 10)
                    throw new InvalidOperationException(I18n.T("unsupportedOs"));
                larpRoot = ProcessTools.ResolveLarpRoot(larpBox.Text);
                if (string.IsNullOrEmpty(larpRoot) || !File.Exists(Path.Combine(larpRoot, "bin", "larp.exe")))
                    throw new InvalidOperationException(I18n.T("missingLarp"));
                ValidateRuntime(larpRoot);
                larpBox.Text = larpRoot;
                packageInfo = await Task.Run(() => HardwareScanner.InspectPackage(larpRoot));
                packageBox.Text = packageInfo.DisplayName;
                Log(packageInfo.DisplayName + " | SHA-256 " + packageInfo.Sha256);
                SetStep(0, "done");

                SetStep(1, "running");
                SetStatus(I18n.T("step1"));
                gameDir = ProcessTools.NormalizeDirectory(gameBox.Text);
                if (string.IsNullOrEmpty(gameDir)) gameDir = ProcessTools.ReadGameDir(larpRoot);
                if (string.IsNullOrEmpty(gameDir)) throw new InvalidOperationException(I18n.T("missingGame"));
                ValidateGame(gameDir);
                string gameExe = Path.Combine(gameDir, "game_scarlett_master.exe");
                ProcessResult imageCheck = await ProcessTools.RunCaptureAsync(Path.Combine(larpRoot, "bin", "larp.exe"), "--lang en inspect \"" + gameExe + "\"", larpRoot);
                if (imageCheck.ExitCode != 0) throw new InvalidOperationException(I18n.F("gameImageInvalid", imageCheck.Output));
                Log(I18n.T("gameImageVerified"));
                gameBox.Text = gameDir;
                SetStep(1, "done");

                SetStep(2, "running");
                SetStatus(I18n.T("step2"));
                List<GpuInfo> detected = await Task.Run(() => HardwareScanner.DetectGpus());
                GpuInfo previous = SelectedGpu;
                gpuCombo.Items.Clear();
                foreach (GpuInfo adapter in detected) gpuCombo.Items.Add(adapter);
                GpuInfo recommended = HardwareScanner.SelectDefault(detected);
                if (recommended == null) throw new InvalidOperationException(I18n.T("noGpu"));
                GpuInfo retained = previous == null ? null : detected.FirstOrDefault(adapter =>
                    adapter.VendorId == previous.VendorId && adapter.DeviceId == previous.DeviceId
                    && string.Equals(adapter.Name, previous.Name, StringComparison.OrdinalIgnoreCase));
                gpuCombo.SelectedItem = retained ?? recommended;
                GpuInfo gpu = SelectedGpu;
                if (!gpu.VramReliable) throw new InvalidOperationException(I18n.F("unknownVram", gpu.Name));
                string unsupported = HardwareScanner.UnsupportedReason(gpu);
                if (!string.IsNullOrEmpty(unsupported)) throw new InvalidOperationException(unsupported);
                systemReport = await Task.Run(() => HardwareScanner.GetSystemReport(larpRoot, gameDir));
                systemBox.Text = systemReport.Summary;
                Log(systemReport.Summary);
                Log(systemReport.Cpu + " | " + gpu.Name + " | driver " + gpu.DriverVersion);
                if (!systemReport.AutomaticPagefile && systemReport.PagefileMB == 0)
                    Log(I18n.IsChinese ? "警告：未检测到分页文件。官方将提交内存不足列为 WaterTarget 崩溃的可能原因。" : "Warning: no pagefile was detected. The official guide links insufficient commit space to WaterTarget crashes.");
                if (systemReport.LarpFreeGB >= 0 && systemReport.LarpFreeGB < 20)
                    Log(I18n.IsChinese ? "提示：Larp 所在磁盘剩余空间较少；这里只提示工作空间，不把它当作官方最低要求。" : "Notice: free space on the Larp drive is limited. This is a working-space warning, not an official minimum requirement.");
                if (gpu.VramMB < 6144) Log(I18n.F("lowVram", (gpu.VramMB / 1024.0).ToString("0.#")));
                SetStep(2, "done");

                SetStep(3, "running");
                SetStatus(I18n.T("step3"));
                if (packageInfo.Channel != "Unknown" && packageInfo.Channel != gpu.Vendor)
                    throw new InvalidOperationException(I18n.F("packageMismatch", gpu.Vendor, packageInfo.Channel));
                if (packageInfo.Channel == "Unknown") Log(I18n.F("packageUnknown", gpu.Vendor));
                int currentHeap = 0;
                if (gpu.Vendor == "NVIDIA")
                {
                    currentHeap = await QueryNvHeap();
                    Log(I18n.F("nvCurrent", currentHeap == 0 ? "512/default" : currentHeap.ToString(), gpu.HeapMB));
                    packageBox.Text = packageInfo.DisplayName + " | " + I18n.F("nvCurrent", currentHeap == 0 ? "512/default" : currentHeap.ToString(), gpu.HeapMB);
                }
                else
                {
                    Log(I18n.T("amdNoNv"));
                    packageBox.Text = packageInfo.DisplayName + " | " + I18n.T("amdNoNv");
                }
                SetStep(3, packageInfo.Channel == "Unknown" ? "warning" : "done");

                if (checkOnly)
                {
                    SetStep(4, "skipped");
                    SetStep(5, "skipped");
                    SetStatus(I18n.T("checkComplete"));
                    Log(I18n.T("checkComplete"));
                    MessageBox.Show(this, I18n.T("checkComplete"), I18n.T("appName"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                SetStep(4, "running");
                string heapText = gpu.Vendor == "NVIDIA" ? I18n.F("nvCurrent", currentHeap == 0 ? "512/default" : currentHeap.ToString(), gpu.HeapMB) : I18n.T("amdNoNv");
                string summary = I18n.F("confirmSummary", gpu.Name, gpu.VramMB, packageInfo.DisplayName, gameDir, planBox.Text, heapText);
                if (packageInfo.Channel == "Unknown") summary += "\r\n\r\n" + I18n.F("packageUnknown", gpu.Vendor);
                if (gpu.VramMB < 6144) summary += "\r\n\r\n" + I18n.F("lowVram", (gpu.VramMB / 1024.0).ToString("0.#"));
                if (MessageBox.Show(this, summary, I18n.T("confirmTitle"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                {
                    SetStep(4, "skipped");
                    SetStep(5, "skipped");
                    SetStatus(I18n.T("cancelled"));
                    return;
                }

                InitializeFileLog();
                ProcessTools.SaveGameDir(larpRoot, gameDir);
                Log(I18n.F("gameDirSaved", gameDir));
                if (gpu.Vendor == "NVIDIA")
                {
                    if (currentHeap != gpu.HeapMB)
                    {
                        await ApplyNvidiaWithElevation(gpu.HeapMB);
                        currentHeap = await QueryNvHeap();
                    }
                    if (currentHeap != gpu.HeapMB) throw new InvalidOperationException(I18n.F("nvMismatch", gpu.HeapMB, currentHeap));
                    Log(I18n.F("nvVerified", currentHeap));
                }
                SetStep(4, "done");
                SaveSettings();

                SetStep(5, "running");
                if (Process.GetProcessesByName("larp").Length > 0) throw new InvalidOperationException(I18n.T("gameAlreadyRunning"));
                string launcherName = gpu.Profile + ".cmd";
                string launcher = Path.Combine(larpRoot, launcherName);
                SetStatus(I18n.F("launcherOpened", launcherName));
                Log(I18n.F("launcherOpened", launcherName));
                ProcessTools.LauncherResult launch = await ProcessTools.RunLauncherAsync(launcher, larpRoot, update =>
                {
                    if (update.GameRunning)
                    {
                        SetStatus(I18n.F("gameRunning", launcherName));
                        Log(I18n.F("gameRunning", launcherName));
                    }
                    else if (update.GameExited)
                    {
                        if (update.GameExitCode.HasValue && update.GameExitCode.Value != 0)
                        {
                            SetStep(5, "failed");
                            SetStatus(I18n.F(update.LauncherOpen ? "gameStoppedOpen" : "gameStopped", ProcessTools.FormatExitCode(update.GameExitCode.Value)));
                        }
                        else if (update.GameExitCode.HasValue)
                        {
                            SetStatus(I18n.T(update.LauncherOpen ? "gameClosedOpen" : "gameClosed"));
                        }
                        else
                        {
                            SetStatus(I18n.T("gameExitUnknown"));
                        }
                    }
                    else
                    {
                        SetStatus(I18n.T("launcherNoGame"));
                    }
                });
                Log("Launcher exit: " + ProcessTools.FormatExitCode(launch.ExitCode));
                if (launch.GameExitCode.HasValue) Log("larp.exe exit: " + ProcessTools.FormatExitCode(launch.GameExitCode.Value));
                if (!string.IsNullOrWhiteSpace(launch.GameExitCodeError)) Log("larp.exe exit code unavailable: " + launch.GameExitCodeError);
                int exitCode = ProcessTools.GetEffectiveExitCode(launch);
                if (ProcessTools.IsLaunchSuccessful(launch))
                {
                    SetStep(5, "done");
                    SetStatus(I18n.T("gameExited"));
                }
                else
                {
                    SetStep(5, "failed");
                    string failureMessage = !launch.GameStarted && exitCode == 0 ? I18n.T("gameNotObserved")
                        : launch.GameExited && !launch.GameExitCode.HasValue ? I18n.T("gameExitUnknown")
                        : I18n.F("gameFailed", ProcessTools.FormatExitCode(exitCode));
                    SetStatus(failureMessage);
                    queryBox.Text = exitCode == 0 && !launch.GameExitCode.HasValue ? "" : ProcessTools.FormatExitCode(exitCode);
                    AnalyzeLatestLogs(queryBox.Text);
                    tabs.SelectedTab = diagnosticsPage;
                    if (MessageBox.Show(this, failureMessage + "\r\n\r\n" + I18n.T("zipPrompt"), I18n.T("appName"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
                        await CreateZipLogs(false);
                }
            }
            catch (Exception ex)
            {
                Log("Error: " + ex.Message);
                SetStatus(ex.Message);
                for (int i = 0; i < stepStates.Length; i++)
                {
                    if (stepStates[i] == "running") { SetStep(i, "failed"); break; }
                }
                ProcessTools.ShowError(this, ex.Message);
            }
            finally
            {
                SetBusy(false);
            }
        }

        private void SearchDiagnostics()
        {
            RenderEntries(DiagnosticsCatalog.Lookup(queryBox.Text), null);
        }

        private void AnalyzeLatestLogs(string additionalEvidence = null)
        {
            try
            {
                string root = ProcessTools.ResolveLarpRoot(larpBox.Text);
                if (string.IsNullOrEmpty(root) || !File.Exists(Path.Combine(root, "bin", "larp.exe")))
                    throw new InvalidOperationException(I18n.T("logsMissing"));
                string play = ProcessTools.ReadTextTail(Path.Combine(root, "logs", "play.log"), 1048576);
                string crash = ProcessTools.ReadTextTail(Path.Combine(root, "data", "7952987A", "crashes.log"), 1048576);
                IList<DiagnosticEntry> entries = DiagnosticsCatalog.AnalyzeText(play + "\r\n" + crash + "\r\n" + (additionalEvidence ?? ""));
                RenderEntries(entries, entries.Count > 0 ? I18n.T("logMatches") : I18n.T("noLogMatches"));
                StringBuilder excerpts = new StringBuilder();
                if (!string.IsNullOrWhiteSpace(play))
                    excerpts.AppendLine(I18n.T("recentPlayLog")).AppendLine(ProcessTools.TailLines(play, 80)).AppendLine();
                if (!string.IsNullOrWhiteSpace(crash))
                    excerpts.AppendLine(I18n.T("recentCrashLog")).AppendLine(ProcessTools.TailLines(crash, 60));
                if (excerpts.Length > 0)
                {
                    resultBox.AppendText(Environment.NewLine + excerpts.ToString());
                    resultBox.SelectionStart = 0;
                    resultBox.ScrollToCaret();
                }
            }
            catch (Exception ex) { ProcessTools.ShowError(this, ex.Message); }
        }

        private void RenderEntries(IList<DiagnosticEntry> entries, string heading)
        {
            StringBuilder text = new StringBuilder();
            if (!string.IsNullOrEmpty(heading)) text.AppendLine(heading).AppendLine();
            if (entries == null || entries.Count == 0)
            {
                if (string.IsNullOrEmpty(heading)) text.AppendLine(I18n.T("noResult"));
                resultBox.Text = text.ToString();
                return;
            }
            foreach (DiagnosticEntry entry in entries)
            {
                text.AppendLine(entry.CodeLabel + " — " + entry.Title);
                text.AppendLine(I18n.T("possibleCauses") + ": " + entry.Cause);
                text.AppendLine(I18n.T("suggestedSteps") + ":");
                for (int i = 0; i < entry.Steps.Length; i++) text.AppendLine((i + 1) + ". " + entry.Steps[i]);
                text.AppendLine(I18n.T("officialSource") + ": " + entry.SourceUrl);
                text.AppendLine(new string('─', 72));
            }
            resultBox.Text = text.ToString();
            resultBox.SelectionStart = 0;
            resultBox.ScrollToCaret();
        }

        private async Task CreateZipLogs(bool manageBusy = true)
        {
            if (busy && manageBusy) return;
            if (manageBusy) SetBusy(true);
            try
            {
                string root = ProcessTools.ResolveLarpRoot(larpBox.Text);
                if (string.IsNullOrEmpty(root) || !File.Exists(Path.Combine(root, "bin", "larp.exe")))
                    throw new InvalidOperationException(I18n.T("logsMissing"));
                SetStatus(I18n.T("zipLogs"));
                ProcessResult result = await ProcessTools.RunCaptureAsync(Path.Combine(root, "bin", "larp.exe"), "--lang en zip-logs", root);
                Log(result.Output);
                if (result.ExitCode != 0) throw new InvalidOperationException(I18n.F("zipFailed", result.ExitCode, result.Output));
                MessageBox.Show(this, I18n.F("zipSuccess", result.Output), I18n.T("appName"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex) { ProcessTools.ShowError(this, ex.Message); }
            finally { if (manageBusy) SetBusy(false); }
        }
    }
}
