using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Management;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace LarpHelper
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string mutexName;
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(baseDir.ToUpperInvariant()));
                mutexName = "Local\\LarpHelper_" + BitConverter.ToString(hash, 0, 8).Replace("-", "");
            }

            bool isResume = args.Any(a => a.StartsWith("/resume:", StringComparison.OrdinalIgnoreCase));
            using (Mutex mutex = new Mutex(false, mutexName))
            {
                bool acquired = false;
                try
                {
                    try
                    {
                        // During UAC elevation, wait for the original window to release the lock.
                        acquired = mutex.WaitOne(isResume ? 10000 : 0);
                    }
                    catch (AbandonedMutexException)
                    {
                        acquired = true;
                    }
                    if (!acquired)
                    {
                        MessageBox.Show("此目录中的 Larp 助手已经在运行。", "Larp 助手", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        return;
                    }
                    Application.Run(new MainForm(args));
                }
                finally
                {
                    if (acquired) mutex.ReleaseMutex();
                }
            }
        }
    }

    public sealed class GpuInfo
    {
        public string Name { get; set; }
        public string Vendor { get; set; }
        public int VramMB { get; set; }
        public int HeapMB { get; set; }
        public string Profile { get; set; }
    }

    public sealed class ResumeState
    {
        public int Version { get; set; }
        public string LarpRoot { get; set; }
        public string GameDir { get; set; }
        public GpuInfo Gpu { get; set; }
        public bool Confirmed { get; set; }
    }

    public sealed class ProcessResult
    {
        public int ExitCode { get; set; }
        public string Output { get; set; }
    }

    public sealed class MainForm : Form
    {
        private readonly string baseDir;
        private readonly string initialResume;
        private readonly bool initialCheckOnly;
        private readonly string[] stepNames = { "路径与运行包", "游戏目录配置", "显卡与显存检测", "NVIDIA 配置核实", "管理员权限", "Series S／X 启动" };
        private readonly string[] stepStates = { "等待", "等待", "等待", "等待", "等待", "等待" };
        private readonly List<string> logHistory = new List<string>();

        private ListBox stepList;
        private TextBox larpBox;
        private TextBox gameBox;
        private TextBox gpuBox;
        private TextBox planBox;
        private TextBox nvBox;
        private Label statusLabel;
        private TextBox logBox;
        private Button startButton;
        private Button checkButton;
        private Button closeButton;
        private ProgressBar progress;

        private string larpRoot;
        private string gameDir;
        private GpuInfo gpuInfo;
        private string logFile;
        private bool busy;
        private bool isElevating;

        public MainForm(string[] args)
        {
            baseDir = NormalizeDirectory(Path.GetDirectoryName(Application.ExecutablePath));
            initialCheckOnly = args.Any(a => string.Equals(a, "/check", StringComparison.OrdinalIgnoreCase));
            string resumeArg = args.FirstOrDefault(a => a.StartsWith("/resume:", StringComparison.OrdinalIgnoreCase));
            initialResume = resumeArg == null ? null : resumeArg.Substring(8);

            InitializeUi();
            try { Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            Shown += OnShown;
        }

        private static string NormalizeDirectory(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return null;
            string full = Path.GetFullPath(path.Trim().Trim('"'));
            if (full.Length > 3) full = full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            return full;
        }

        private static bool IsEnglishPath(string path)
        {
            return !string.IsNullOrWhiteSpace(path) && !Regex.IsMatch(path, "[^\\x20-\\x7E]");
        }

        private static void AssertEnglishPath(string path, string name)
        {
            if (!IsEnglishPath(path))
                throw new InvalidOperationException(name + " 包含非英文或不可见字符。\r\n请移动到纯英文路径，例如 D:\\LarpGame\\。\r\n当前路径：" + path);
            if (path.StartsWith("\\\\", StringComparison.Ordinal))
                throw new InvalidOperationException(name + " 不能使用网络路径。请将文件放在本机磁盘：" + path);
            if (path.Length >= 240)
                throw new InvalidOperationException(name + " 过长，请移动到更短的英文目录：" + path);
        }

        private static bool IsAdministrator()
        {
            using (WindowsIdentity identity = WindowsIdentity.GetCurrent())
            {
                WindowsPrincipal principal = new WindowsPrincipal(identity);
                return principal.IsInRole(WindowsBuiltInRole.Administrator);
            }
        }

        private void InitializeUi()
        {
            Text = "Larp 配置与启动助手";
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(860, 720);
            MinimumSize = new Size(880, 760);
            Font = new Font("Microsoft YaHei UI", 9F);
            BackColor = Color.FromArgb(247, 249, 252);

            PictureBox iconBox = new PictureBox();
            iconBox.Location = new Point(20, 12);
            iconBox.Size = new Size(56, 56);
            iconBox.SizeMode = PictureBoxSizeMode.Zoom;
            try
            {
                using (Icon appIcon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath))
                    iconBox.Image = appIcon.ToBitmap();
            }
            catch { }
            Controls.Add(iconBox);

            Label title = new Label();
            title.Location = new Point(88, 12);
            title.Size = new Size(740, 34);
            title.Font = new Font("Microsoft YaHei UI", 16F, FontStyle.Bold);
            title.Text = "Larp 配置与启动助手";
            Controls.Add(title);

            Label subtitle = new Label();
            subtitle.Location = new Point(90, 47);
            subtitle.Size = new Size(740, 25);
            subtitle.ForeColor = Color.DimGray;
            subtitle.Text = "EXE、Larp 文件夹与游戏文件夹必须同级，全部使用英文路径";
            Controls.Add(subtitle);

            stepList = new ListBox();
            stepList.Location = new Point(20, 88);
            stepList.Size = new Size(215, 289);
            stepList.IntegralHeight = false;
            for (int i = 0; i < stepNames.Length; i++)
                stepList.Items.Add(string.Format("[等待] {0}. {1}", i + 1, stepNames[i]));
            Controls.Add(stepList);

            AddFieldLabel("Larp 目录", 91);
            larpBox = AddFieldBox(91);
            AddFieldLabel("游戏目录", 131);
            gameBox = AddFieldBox(131);
            AddFieldLabel("显卡信息", 171);
            gpuBox = AddFieldBox(171);
            AddFieldLabel("推荐方案", 211);
            planBox = AddFieldBox(211);
            AddFieldLabel("NVIDIA", 251);
            nvBox = AddFieldBox(251);

            Label statusCaption = new Label();
            statusCaption.Location = new Point(250, 298);
            statusCaption.Size = new Size(100, 24);
            statusCaption.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold);
            statusCaption.Text = "当前状态";
            Controls.Add(statusCaption);

            statusLabel = new Label();
            statusLabel.Location = new Point(250, 326);
            statusLabel.Size = new Size(590, 52);
            statusLabel.ForeColor = Color.FromArgb(25, 75, 125);
            statusLabel.Text = "准备就绪。请先运行“仅检查环境”，或直接进入配置并启动。";
            Controls.Add(statusLabel);

            Label logCaption = new Label();
            logCaption.Location = new Point(20, 390);
            logCaption.Size = new Size(200, 24);
            logCaption.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold);
            logCaption.Text = "流程与提示";
            Controls.Add(logCaption);

            logBox = new TextBox();
            logBox.Location = new Point(20, 418);
            logBox.Size = new Size(820, 215);
            logBox.Multiline = true;
            logBox.ReadOnly = true;
            logBox.ScrollBars = ScrollBars.Vertical;
            logBox.BackColor = Color.White;
            Controls.Add(logBox);

            startButton = new Button();
            startButton.Location = new Point(20, 655);
            startButton.Size = new Size(190, 42);
            startButton.Text = "开始配置并启动";
            startButton.BackColor = Color.FromArgb(220, 235, 250);
            startButton.Click += async delegate { await InvokeWorkflow(null, false); };
            Controls.Add(startButton);

            checkButton = new Button();
            checkButton.Location = new Point(225, 655);
            checkButton.Size = new Size(160, 42);
            checkButton.Text = "仅检查环境";
            checkButton.Click += async delegate { await InvokeWorkflow(null, true); };
            Controls.Add(checkButton);

            closeButton = new Button();
            closeButton.Location = new Point(710, 655);
            closeButton.Size = new Size(130, 42);
            closeButton.Text = "关闭";
            closeButton.Click += delegate { Close(); };
            Controls.Add(closeButton);

            progress = new ProgressBar();
            progress.Location = new Point(410, 668);
            progress.Size = new Size(270, 16);
            progress.Style = ProgressBarStyle.Marquee;
            progress.MarqueeAnimationSpeed = 25;
            progress.Visible = false;
            Controls.Add(progress);

            FormClosing += delegate(object sender, FormClosingEventArgs e)
            {
                if (busy && !isElevating)
                {
                    e.Cancel = true;
                    MessageBox.Show("当前流程尚未结束，请等待操作完成后再关闭。", "Larp 助手");
                }
            };
        }

        private void AddFieldLabel(string text, int y)
        {
            Label label = new Label();
            label.Location = new Point(250, y);
            label.Size = new Size(100, 23);
            label.Text = text;
            Controls.Add(label);
        }

        private TextBox AddFieldBox(int y)
        {
            TextBox box = new TextBox();
            box.Location = new Point(350, y - 3);
            box.Size = new Size(490, 25);
            box.ReadOnly = true;
            box.BackColor = Color.White;
            Controls.Add(box);
            return box;
        }

        private async void OnShown(object sender, EventArgs e)
        {
            Log("界面已启动。未执行任何系统修改。");
            if (!IsEnglishPath(baseDir))
            {
                startButton.Enabled = false;
                checkButton.Enabled = false;
                MessageBox.Show("程序所在路径包含非英文字符。\r\n请将 EXE、Larp 和游戏文件夹一起移动到纯英文目录，例如 D:\\LarpGame\\。\r\n当前路径：" + baseDir, "Larp 助手", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            if (!string.IsNullOrEmpty(initialResume))
            {
                try
                {
                    string json = Encoding.UTF8.GetString(Convert.FromBase64String(initialResume));
                    ResumeState state = new JavaScriptSerializer().Deserialize<ResumeState>(json);
                    Log("已取得管理员权限，继续执行。");
                    await InvokeWorkflow(state, false);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("无法恢复提权前的配置：" + ex.Message, "Larp 助手", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
            else if (initialCheckOnly)
            {
                await InvokeWorkflow(null, true);
            }
        }

        private void SetStep(int index, string state)
        {
            stepStates[index] = state;
            stepList.Items[index] = string.Format("[{0}] {1}. {2}", state, index + 1, stepNames[index]);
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
            progress.Visible = value;
        }

        private static async Task<ProcessResult> RunCaptureAsync(string fileName, string arguments, string workingDirectory)
        {
            ProcessStartInfo info = new ProcessStartInfo();
            info.FileName = fileName;
            info.Arguments = arguments;
            info.WorkingDirectory = workingDirectory;
            info.UseShellExecute = false;
            info.CreateNoWindow = true;
            info.RedirectStandardOutput = true;
            info.RedirectStandardError = true;

            using (Process process = Process.Start(info))
            {
                Task<string> stdout = process.StandardOutput.ReadToEndAsync();
                Task<string> stderr = process.StandardError.ReadToEndAsync();
                await Task.Run(new Action(process.WaitForExit));
                await Task.WhenAll(stdout, stderr);
                return new ProcessResult { ExitCode = process.ExitCode, Output = (stdout.Result + stderr.Result).Trim() };
            }
        }

        private static async Task<int> RunCmdAndWaitAsync(string cmdPath, string workingDirectory)
        {
            ProcessStartInfo info = new ProcessStartInfo();
            info.FileName = Environment.GetEnvironmentVariable("ComSpec") ?? "cmd.exe";
            info.Arguments = string.Format("/d /c \"\"{0}\"\"", cmdPath);
            info.WorkingDirectory = workingDirectory;
            info.UseShellExecute = true;
            using (Process process = Process.Start(info))
            {
                await Task.Run(new Action(process.WaitForExit));
                return process.ExitCode;
            }
        }

        private void AssertLarpPackage()
        {
            AssertEnglishPath(baseDir, "程序所在目录");
            larpRoot = Path.Combine(baseDir, "Larp");
            AssertEnglishPath(larpRoot, "Larp 运行包路径");
            if (!Directory.Exists(larpRoot))
                throw new InvalidOperationException("未找到 Larp 文件夹。\r\n\r\n请保持以下结构：\r\n同一目录\\LarpHelper.exe\r\n同一目录\\Larp\\\r\n同一目录\\你的游戏文件夹\\");

            string[] requiredFiles = { "configure.cmd", "series-s.cmd", "series-x.cmd", "options.ini", "bin\\larp.exe" };
            foreach (string relative in requiredFiles)
                if (!File.Exists(Path.Combine(larpRoot, relative)))
                    throw new InvalidOperationException("Larp 运行包不完整，缺少：" + relative + "\r\n请确认使用的是 FULL 包，而不是源码包或 UPDATE 包。");

            string[] requiredDirs = { "bin\\shader-replace", "bin\\dlss", "bin\\fsr", "bin\\D3D12" };
            foreach (string relative in requiredDirs)
                if (!Directory.Exists(Path.Combine(larpRoot, relative)))
                    throw new InvalidOperationException("Larp 运行包不完整，缺少目录：" + relative + "\r\n请使用完整的 FULL 运行包。");

            DriveInfo drive = new DriveInfo(Path.GetPathRoot(larpRoot));
            if (drive.DriveType == DriveType.Network)
                throw new InvalidOperationException("不能使用映射网络盘。请将 EXE、Larp 和游戏移动到本机磁盘。");
            if (drive.IsReady)
            {
                double freeGB = Math.Round(drive.AvailableFreeSpace / 1073741824.0, 1);
                if (freeGB < 20) Log("警告：磁盘剩余空间约 " + freeGB + " GB，着色器缓存可能占用较多空间。");
            }

            string[] runtimeFiles = { "msvcp140.dll", "vcruntime140.dll", "vcruntime140_1.dll" };
            List<string> missing = new List<string>();
            string system32 = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "System32");
            foreach (string name in runtimeFiles)
                if (!File.Exists(Path.Combine(system32, name))) missing.Add(name);
            if (missing.Count > 0)
                throw new InvalidOperationException("检测到可能缺少 Visual C++ 2015-2022 x64 运行库：" + string.Join(", ", missing.ToArray()) + "\r\n请从微软官方安装 VC++ x64 Redistributable 后重试。");
        }

        private string ReadGameDir()
        {
            string file = Path.Combine(larpRoot, "game-dir.txt");
            if (!File.Exists(file)) return null;
            string text = File.ReadAllText(file, Encoding.UTF8);
            if (string.IsNullOrWhiteSpace(text)) return null;
            string first = text.Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.None)[0];
            return NormalizeDirectory(first);
        }

        private void AssertGameDirectory(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new InvalidOperationException("game-dir.txt 中没有有效的游戏目录。");
            AssertEnglishPath(path, "游戏目录");
            string full = NormalizeDirectory(path);
            string parent = NormalizeDirectory(Path.GetDirectoryName(full));
            if (!string.Equals(parent, NormalizeDirectory(baseDir), StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("游戏文件夹必须与 EXE 和 Larp 文件夹同级。\r\n游戏目录：" + full + "\r\n应位于：" + baseDir);
            if (!Directory.Exists(full)) throw new InvalidOperationException("游戏目录不存在：" + full);
            if (!File.Exists(Path.Combine(full, "game_scarlett_master.exe")))
                throw new InvalidOperationException("游戏目录缺少 game_scarlett_master.exe：\r\n" + full);
            if (!Directory.EnumerateFiles(full, "*.rpf", SearchOption.TopDirectoryOnly).Any())
                throw new InvalidOperationException("游戏目录中没有找到 .rpf 文件：\r\n" + full);
            string ttpf = Path.Combine(full, "data", "ttdb", "graphics", "ttdb_graphics.ttpf");
            if (!File.Exists(ttpf)) throw new InvalidOperationException("游戏文件不完整，缺少：data\\ttdb\\graphics\\ttdb_graphics.ttpf");
            long length = new FileInfo(ttpf).Length;
            if (length != 34411776L)
                throw new InvalidOperationException("ttdb_graphics.ttpf 大小异常。\r\n期望：34,411,776 字节\r\n实际：" + length + " 字节");
        }

        private async Task ResolveGameConfigurationAsync(bool checkMode)
        {
            string existing = ReadGameDir();
            if (!string.IsNullOrEmpty(existing))
            {
                try
                {
                    AssertGameDirectory(existing);
                    gameDir = existing;
                    return;
                }
                catch
                {
                    if (checkMode) throw;
                }
            }
            else if (checkMode)
            {
                throw new InvalidOperationException("尚未配置游戏目录，缺少有效的 game-dir.txt。");
            }

            while (true)
            {
                DialogResult answer = MessageBox.Show(
                    "需要选择包含 game_scarlett_master.exe 和 .rpf 文件的游戏目录。\r\n\r\n游戏文件夹必须与 EXE、Larp 文件夹同级，并使用全英文路径。\r\n接下来将运行官方 configure.cmd，选择完成后按回车关闭其窗口。\r\n\r\n是否继续？",
                    "配置游戏目录", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (answer != DialogResult.Yes) throw new InvalidOperationException("用户取消了游戏目录配置。");

                SetStatus("等待你在 configure.cmd 中选择游戏目录…");
                Log("正在运行官方 configure.cmd。");
                await RunCmdAndWaitAsync(Path.Combine(larpRoot, "configure.cmd"), larpRoot);

                try
                {
                    string selected = ReadGameDir();
                    AssertGameDirectory(selected);
                    gameDir = selected;
                    Log("游戏目录验证通过：" + selected);
                    return;
                }
                catch (Exception ex)
                {
                    Log("游戏配置验证失败：" + ex.Message);
                    DialogResult retry = MessageBox.Show(ex.Message + "\r\n\r\n是否重新运行 configure.cmd？", "游戏目录不符合要求", MessageBoxButtons.RetryCancel, MessageBoxIcon.Warning);
                    if (retry != DialogResult.Retry) throw new InvalidOperationException("游戏目录配置未完成。");
                }
            }
        }

        private static List<string> GetVideoControllerNames()
        {
            List<string> names = new List<string>();
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher("SELECT Name FROM Win32_VideoController"))
                using (ManagementObjectCollection results = searcher.Get())
                    foreach (ManagementObject item in results)
                    {
                        object value = item["Name"];
                        if (value != null) names.Add(value.ToString());
                    }
            }
            catch { }
            return names;
        }

        private static async Task<List<GpuInfo>> GetNvidiaGpusAsync()
        {
            List<GpuInfo> result = new List<GpuInfo>();
            string systemSmi = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "System32", "nvidia-smi.exe");
            string smi = File.Exists(systemSmi) ? systemSmi : "nvidia-smi.exe";
            try
            {
                ProcessResult query = await RunCaptureAsync(smi, "--query-gpu=name,memory.total --format=csv,noheader,nounits", baseDirStatic());
                if (query.ExitCode != 0) return result;
                foreach (string line in query.Output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    Match match = Regex.Match(line, "^(.*),\\s*(\\d+)\\s*$");
                    if (match.Success)
                        result.Add(new GpuInfo { Name = match.Groups[1].Value.Trim(), VramMB = int.Parse(match.Groups[2].Value), Vendor = "NVIDIA" });
                }
            }
            catch { }
            return result;
        }

        private static string baseDirStatic()
        {
            return NormalizeDirectory(Path.GetDirectoryName(Application.ExecutablePath));
        }

        private async Task<GpuInfo> GetGpuRecommendationAsync()
        {
            List<string> names = GetVideoControllerNames();
            List<GpuInfo> nvidia = await GetNvidiaGpusAsync();
            bool cimHasNvidia = names.Any(n => n.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) >= 0);
            if (nvidia.Count == 0 && cimHasNvidia)
                throw new InvalidOperationException("检测到 NVIDIA 显卡，但 nvidia-smi 无法使用。请检查 NVIDIA 驱动安装，程序不会猜测显存。");

            if (nvidia.Count > 0)
            {
                GpuInfo selected = nvidia[0];
                if (nvidia.Count > 1)
                {
                    string[] choices = nvidia.Select(g => string.Format("{0} ｜ {1} MiB", g.Name, g.VramMB)).ToArray();
                    string answer = ShowChoiceDialog("检测到多个 NVIDIA GPU", "请选择用于运行游戏的显卡。", choices);
                    if (answer == null) throw new InvalidOperationException("用户取消了显卡选择。");
                    int index = Array.IndexOf(choices, answer);
                    selected = nvidia[index];
                }
                selected.HeapMB = selected.VramMB >= 12288 ? 2048 : 1024;
                selected.Profile = selected.VramMB >= 16384 ? "series-x" : "series-s";
                if (selected.VramMB < 8192)
                {
                    DialogResult low = MessageBox.Show("检测到显存不足 8 GB：" + selected.Name + "（" + selected.VramMB + " MiB）。\r\n将使用 Series S，但不能保证运行效果。是否继续？", "低显存提示", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                    if (low != DialogResult.Yes) throw new InvalidOperationException("用户取消了低显存配置。");
                }
                return selected;
            }

            string displayNames = names.Count > 0 ? string.Join("；", names.ToArray()) : "未识别显卡";
            string vendor = names.Any(n => n.IndexOf("AMD", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("Radeon", StringComparison.OrdinalIgnoreCase) >= 0) ? "AMD" : "Unknown";
            string[] vramChoices = { "6 GB", "8 GB", "10 GB", "12 GB", "16 GB", "24 GB 及以上" };
            string selectedVram = ShowChoiceDialog("选择显存档位", "未使用 NVIDIA 自动检测。\r\n检测到：" + displayNames + "\r\n请选择实际运行游戏的独立显卡显存。", vramChoices);
            if (selectedVram == null) throw new InvalidOperationException("用户取消了显存选择。");
            int vram = selectedVram.StartsWith("24") ? 24576 : int.Parse(Regex.Match(selectedVram, "\\d+").Value) * 1024;
            return new GpuInfo { Name = displayNames, Vendor = vendor, VramMB = vram, HeapMB = 0, Profile = vram >= 16384 ? "series-x" : "series-s" };
        }

        private string ShowChoiceDialog(string title, string prompt, string[] choices)
        {
            using (Form dialog = new Form())
            {
                dialog.Text = title;
                dialog.StartPosition = FormStartPosition.CenterParent;
                dialog.FormBorderStyle = FormBorderStyle.FixedDialog;
                dialog.MaximizeBox = false;
                dialog.MinimizeBox = false;
                dialog.ClientSize = new Size(500, 175);
                dialog.Font = Font;

                Label label = new Label();
                label.Location = new Point(18, 15);
                label.Size = new Size(465, 45);
                label.Text = prompt;
                dialog.Controls.Add(label);

                ComboBox combo = new ComboBox();
                combo.Location = new Point(20, 65);
                combo.Size = new Size(460, 28);
                combo.DropDownStyle = ComboBoxStyle.DropDownList;
                combo.Items.AddRange(choices);
                combo.SelectedIndex = 0;
                dialog.Controls.Add(combo);

                Button ok = new Button();
                ok.Text = "确定";
                ok.DialogResult = DialogResult.OK;
                ok.Location = new Point(290, 115);
                ok.Size = new Size(90, 32);
                dialog.Controls.Add(ok);

                Button cancel = new Button();
                cancel.Text = "取消";
                cancel.DialogResult = DialogResult.Cancel;
                cancel.Location = new Point(390, 115);
                cancel.Size = new Size(90, 32);
                dialog.Controls.Add(cancel);

                dialog.AcceptButton = ok;
                dialog.CancelButton = cancel;
                return dialog.ShowDialog(this) == DialogResult.OK ? combo.SelectedItem.ToString() : null;
            }
        }

        private async Task<int> GetNvHeapAsync()
        {
            string exe = Path.Combine(larpRoot, "bin", "larp.exe");
            ProcessResult result = await RunCaptureAsync(exe, "nv-profile", larpRoot);
            if (result.ExitCode != 0)
                throw new InvalidOperationException("nv-profile 查询失败（退出代码 " + result.ExitCode + "）：\r\n" + result.Output);
            if (result.Output.IndexOf("did not identify the same profile", StringComparison.OrdinalIgnoreCase) >= 0)
                throw new InvalidOperationException("NVIDIA 驱动配置存在路径歧义，请使用 NVIDIA Profile Inspector 检查。\r\n" + result.Output);
            Match match = Regex.Match(result.Output, "shader heap\\s+(1024|2048)\\s+MiB");
            return match.Success ? int.Parse(match.Groups[1].Value) : 0;
        }

        private async Task SetNvHeapAsync(int heapMB)
        {
            string exe = Path.Combine(larpRoot, "bin", "larp.exe");
            Log("正在以管理员权限设置 NVIDIA Shader Heap：" + heapMB + " MiB。");
            ProcessResult result = await RunCaptureAsync(exe, "nv-profile --mb " + heapMB, larpRoot);
            if (!string.IsNullOrWhiteSpace(result.Output)) Log(result.Output);
            if (result.ExitCode != 0) throw new InvalidOperationException("NVIDIA 配置失败（退出代码 " + result.ExitCode + "）。请确认已允许管理员权限。");
            int actual = await GetNvHeapAsync();
            if (actual != heapMB)
                throw new InvalidOperationException("NVIDIA 配置复查未通过。期望 " + heapMB + " MiB，实际检测结果为 " + actual + " MiB。");
        }

        private string SaveResumeState()
        {
            ResumeState state = new ResumeState { Version = 1, LarpRoot = larpRoot, GameDir = gameDir, Gpu = gpuInfo, Confirmed = true };
            string json = new JavaScriptSerializer().Serialize(state);
            return Convert.ToBase64String(Encoding.UTF8.GetBytes(json));
        }

        private void RequestElevation()
        {
            if (IsAdministrator()) return;
            SetStep(4, "进行中");
            SetStatus("等待 Windows 管理员授权…");
            Log("请求一次管理员权限，用于必要的 NVIDIA 修改和游戏启动。");
            try
            {
                ProcessStartInfo info = new ProcessStartInfo();
                info.FileName = Application.ExecutablePath;
                info.Arguments = "/resume:" + SaveResumeState();
                info.WorkingDirectory = baseDir;
                info.UseShellExecute = true;
                info.Verb = "runas";
                Process.Start(info);
                isElevating = true;
                Close();
            }
            catch
            {
                throw new InvalidOperationException("未取得管理员权限，游戏不会启动。请在 UAC 弹窗中选择“是”。");
            }
        }

        private void InitializeFileLog()
        {
            string logs = Path.Combine(larpRoot, "logs");
            Directory.CreateDirectory(logs);
            logFile = Path.Combine(logs, "larp-helper-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".log");
            File.WriteAllLines(logFile, logHistory.ToArray(), Encoding.UTF8);
            Log("日志文件：" + logFile);
        }

        private static string FormatExitCode(int code)
        {
            return string.Format("{0}（0x{1:X8}）", code, unchecked((uint)code));
        }

        private async Task InvokeWorkflow(ResumeState resume, bool checkMode)
        {
            SetBusy(true);
            try
            {
                SetStep(0, "进行中");
                SetStatus("正在检查英文路径、FULL 运行包和系统环境…");
                if (!Environment.Is64BitOperatingSystem || Environment.OSVersion.Version.Major < 10)
                    throw new InvalidOperationException("此程序只支持 64 位 Windows 10／11。当前系统：" + Environment.OSVersion.VersionString);
                AssertLarpPackage();
                larpBox.Text = larpRoot;
                Log("英文路径和 FULL 运行包检查通过。");
                SetStep(0, "完成");

                SetStep(1, "进行中");
                SetStatus("正在验证游戏目录与游戏文件…");
                if (resume != null)
                {
                    AssertGameDirectory(resume.GameDir);
                    gameDir = resume.GameDir;
                }
                else
                {
                    await ResolveGameConfigurationAsync(checkMode);
                }
                gameBox.Text = gameDir;
                Log("游戏目录、RPF 和纹理数据库检查通过。");
                SetStep(1, "完成");

                SetStep(2, "进行中");
                SetStatus("正在检测显卡并计算推荐启动方案…");
                gpuInfo = resume == null ? await GetGpuRecommendationAsync() : resume.Gpu;
                gpuBox.Text = string.Format("{0}；显存约 {1:0.#} GB", gpuInfo.Name, gpuInfo.VramMB / 1024.0);
                planBox.Text = string.Format("{0}；NVIDIA Heap：{1}", gpuInfo.Profile, gpuInfo.Vendor == "NVIDIA" ? gpuInfo.HeapMB + " MiB" : "不适用");
                Log("启动方案：" + gpuInfo.Profile + "；显卡：" + gpuInfo.Name + "。");
                SetStep(2, "完成");

                SetStep(3, "进行中");
                int currentHeap = 0;
                if (gpuInfo.Vendor == "NVIDIA")
                {
                    SetStatus("正在查询 NVIDIA Shader Heap，此操作不需要提权…");
                    currentHeap = await GetNvHeapAsync();
                    nvBox.Text = string.Format("当前：{0}；推荐：{1} MiB", currentHeap == 0 ? "未设置／512 MiB" : currentHeap + " MiB", gpuInfo.HeapMB);
                    Log("NVIDIA 当前值：" + currentHeap + " MiB；推荐值：" + gpuInfo.HeapMB + " MiB。");
                }
                else
                {
                    nvBox.Text = "非 NVIDIA 显卡，跳过 nv-profile。";
                    Log("非 NVIDIA 显卡，跳过 nv-profile。");
                    SetStep(3, "跳过");
                }

                if (checkMode)
                {
                    if (gpuInfo.Vendor == "NVIDIA") SetStep(3, "完成");
                    SetStep(4, "跳过");
                    SetStep(5, "跳过");
                    SetStatus("环境检查完成，未修改 NVIDIA 配置，也未启动游戏。");
                    Log("仅检查模式结束。");
                    MessageBox.Show("环境检查完成。未进行任何配置修改或启动操作。", "Larp 助手");
                    return;
                }

                if (resume == null)
                {
                    string summary = "即将按以下方案执行：\r\n\r\n显卡：" + gpuInfo.Name + "\r\n启动：" + gpuInfo.Profile + "\r\n";
                    summary += gpuInfo.Vendor == "NVIDIA" ? "NVIDIA 当前／推荐：" + currentHeap + "／" + gpuInfo.HeapMB + " MiB\r\n" : "NVIDIA 配置：跳过\r\n";
                    summary += "\r\n随后会请求一次管理员权限，并以管理员权限启动游戏。是否继续？";
                    if (MessageBox.Show(summary, "确认启动方案", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                    {
                        SetStatus("已取消，未修改配置，未启动游戏。");
                        Log("用户取消了执行方案。");
                        return;
                    }
                }

                if (!IsAdministrator())
                {
                    if (gpuInfo.Vendor == "NVIDIA") SetStep(3, "待提权");
                    RequestElevation();
                    return;
                }
                SetStep(4, "完成");
                InitializeFileLog();

                if (gpuInfo.Vendor == "NVIDIA")
                {
                    if (currentHeap != gpuInfo.HeapMB)
                    {
                        SetStep(3, "进行中");
                        SetStatus("正在修改并复查 NVIDIA Shader Heap…");
                        await SetNvHeapAsync(gpuInfo.HeapMB);
                    }
                    nvBox.Text = "已核实：" + gpuInfo.HeapMB + " MiB";
                    SetStep(3, "完成");
                }

                SetStep(5, "进行中");
                if (Process.GetProcessesByName("larp").Length > 0)
                    throw new InvalidOperationException("检测到 larp.exe 已在运行，请先关闭现有游戏，避免重复启动。");
                string launcherName = gpuInfo.Profile + ".cmd";
                string launcher = Path.Combine(larpRoot, launcherName);
                SetStatus("游戏正在以管理员权限运行（" + launcherName + "）。首次启动请等待着色器编译到 100%。");
                Log("正在以管理员权限启动 " + launcherName + "。");
                int exitCode = await RunCmdAndWaitAsync(launcher, larpRoot);
                Log("游戏进程已退出：" + FormatExitCode(exitCode));

                if (exitCode == 0)
                {
                    SetStep(5, "完成");
                    SetStatus("游戏已正常退出。");
                }
                else
                {
                    SetStep(5, "失败");
                    SetStatus("游戏异常退出：" + FormatExitCode(exitCode));
                    DialogResult zip = MessageBox.Show("游戏返回非零退出代码：" + FormatExitCode(exitCode) + "\r\n是否现在运行 larp.exe zip-logs 打包诊断日志？", "游戏异常退出", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                    if (zip == DialogResult.Yes)
                    {
                        ProcessResult result = await RunCaptureAsync(Path.Combine(larpRoot, "bin", "larp.exe"), "zip-logs", larpRoot);
                        Log(result.Output);
                    }
                }
            }
            catch (Exception ex)
            {
                Log("错误：" + ex.Message);
                SetStatus("流程已停止：" + ex.Message);
                for (int i = 0; i < stepStates.Length; i++)
                {
                    if (stepStates[i] == "进行中" || stepStates[i] == "待提权")
                    {
                        SetStep(i, "失败");
                        break;
                    }
                }
                if (!IsDisposed) MessageBox.Show(ex.Message, "Larp 助手", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                if (!isElevating) SetBusy(false);
            }
        }
    }
}
