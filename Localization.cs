using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace LarpHelper
{
    internal static class I18n
    {
        private static readonly Dictionary<string, string[]> Text = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            { "appName", new[] { "LarpHelper", "Larp 配置与诊断助手" } },
            { "subtitle", new[] { "Independent runtime and game folders · NVIDIA / AMD · English / 简体中文", "独立选择运行包与游戏目录 · 支持 NVIDIA / AMD · 中英文界面" } },
            { "language", new[] { "Language", "界面语言" } },
            { "setupTab", new[] { "Setup && launch", "配置与启动" } },
            { "diagnosticsTab", new[] { "Error lookup", "错误码查询" } },
            { "larpFolder", new[] { "Larp runtime", "Larp 运行包" } },
            { "gameFolder", new[] { "Game folder", "游戏目录" } },
            { "gpu", new[] { "GPU", "显卡" } },
            { "plan", new[] { "Launch plan", "启动方案" } },
            { "package", new[] { "Package / driver", "运行包 / 驱动配置" } },
            { "system", new[] { "System", "系统信息" } },
            { "browse", new[] { "Browse…", "浏览…" } },
            { "start", new[] { "Configure && launch", "开始配置并启动" } },
            { "check", new[] { "Check environment only", "仅检查环境" } },
            { "close", new[] { "Close", "关闭" } },
            { "ready", new[] { "Ready. Select the Larp runtime and game folders, then check the environment.", "准备就绪。请选择 Larp 运行包与游戏目录，然后检查环境。" } },
            { "noChanges", new[] { "Check-only mode does not change configuration, request elevation, or launch the game.", "仅检查模式不会修改配置、申请管理员权限或启动游戏。" } },
            { "logCaption", new[] { "Activity and guidance", "流程与提示" } },
            { "waiting", new[] { "Waiting", "等待" } },
            { "running", new[] { "Running", "进行中" } },
            { "done", new[] { "Done", "完成" } },
            { "skipped", new[] { "Skipped", "跳过" } },
            { "failed", new[] { "Failed", "失败" } },
            { "warning", new[] { "Warning", "警告" } },
            { "step0", new[] { "Paths && FULL runtime", "路径与 FULL 运行包" } },
            { "step1", new[] { "Game files && saved path", "游戏文件与目录配置" } },
            { "step2", new[] { "Hardware && GPU detection", "硬件与显卡检测" } },
            { "step3", new[] { "GPU / package configuration", "显卡与运行包配置" } },
            { "step4", new[] { "Confirmation && permissions", "确认与权限处理" } },
            { "step5", new[] { "Normal-privilege game launch", "普通权限启动游戏" } },
            { "searchHint", new[] { "Enter an exit code, hexadecimal code, crash offset, or paste a log fragment.", "输入十进制／十六进制退出代码、崩溃偏移，或直接粘贴日志片段。" } },
            { "searchPlaceholder", new[] { "Examples: -2005270523 · 0x887A0005 · +0x3e42541", "例如：-2005270523 · 0x887A0005 · +0x3e42541" } },
            { "search", new[] { "Look up", "查询" } },
            { "analyzeLogs", new[] { "Analyze latest logs", "分析最新日志" } },
            { "zipLogs", new[] { "Create diagnostic ZIP", "打包诊断日志" } },
            { "officialGuide", new[] { "Official troubleshooting guide", "查看官方故障指南" } },
            { "knowledgeVersion", new[] { "Built-in guidance: official LarpCity v1.3.0 documentation. Unknown codes are never guessed.", "内置知识库来源：LarpCity v1.3.0 官方文档。未知代码不会猜测原因。" } },
            { "noResult", new[] { "No verified entry matches this input. Check the code and crash offset, then create a diagnostic ZIP. No cause will be guessed.", "没有找到经过核实的条目。请核对代码和崩溃偏移，然后打包诊断日志；程序不会猜测原因。" } },
            { "possibleCauses", new[] { "What it means", "含义与可能原因" } },
            { "suggestedSteps", new[] { "Suggested steps", "建议处理步骤" } },
            { "officialSource", new[] { "Official source", "官方来源" } },
            { "selectLarp", new[] { "Select the Larp folder (or its parent folder)", "选择 Larp 文件夹（或它的上一级目录）" } },
            { "selectGame", new[] { "Select the folder containing game_scarlett_master.exe and the RPF files", "选择包含 game_scarlett_master.exe 和 RPF 文件的游戏目录" } },
            { "missingLarp", new[] { "Select a valid Larp runtime folder containing bin\\larp.exe.", "请选择包含 bin\\larp.exe 的有效 Larp 运行包目录。" } },
            { "missingGame", new[] { "Select the game folder containing game_scarlett_master.exe and the RPF files.", "请选择包含 game_scarlett_master.exe 和 RPF 文件的游戏目录。" } },
            { "badPath", new[] { "{0} must be a short local path using visible ASCII characters only. UNC/network paths are not accepted.\r\nPath: {1}", "{0} 必须使用本机磁盘上的简短可见英文路径，不支持 UNC／网络路径。\r\n路径：{1}" } },
            { "missingRuntimeFile", new[] { "The FULL runtime is incomplete. Missing: {0}\r\nUse the official FULL package for your GPU, not Source code or an UPDATE-only package.", "FULL 运行包不完整，缺少：{0}\r\n请使用与你的显卡匹配的官方 FULL 包，而不是源码包或 UPDATE 更新包。" } },
            { "missingVcruntime", new[] { "Visual C++ 2015–2022 x64 runtime files are missing: {0}\r\nInstall Microsoft's official x64 redistributable, then try again.", "缺少 Visual C++ 2015–2022 x64 运行库文件：{0}\r\n请安装微软官方 x64 运行库后重试。" } },
            { "badGameFile", new[] { "The game folder is incomplete or invalid. Missing or empty: {0}\r\nKeep game_scarlett_master.exe and the RPF files in the same folder.", "游戏目录不完整或无效，缺少空文件／项目：{0}\r\n请确保 game_scarlett_master.exe 与 RPF 文件位于同一目录。" } },
            { "badTexture", new[] { "data\\ttdb\\graphics\\ttdb_graphics.ttpf has the wrong size. Expected 34,411,776 bytes; found {0}. Restore it from your complete, legally obtained game files.", "data\\ttdb\\graphics\\ttdb_graphics.ttpf 大小异常。应为 34,411,776 字节，实际为 {0}。请从自己合法持有且完整的游戏文件中恢复。" } },
            { "unsupportedOs", new[] { "LarpHelper supports 64-bit Windows 10/11 only.", "本程序仅支持 64 位 Windows 10／11。" } },
            { "noGpu", new[] { "No usable graphics adapter was detected through DXGI. Install or repair the graphics driver. VRAM will not be guessed.", "未能通过 DXGI 检测到可用显卡。请安装或修复显卡驱动；程序不会猜测显存。" } },
            { "unknownVram", new[] { "Windows did not provide a reliable 64-bit VRAM value for {0}. Repair the graphics driver and run the check again.", "Windows 未能提供 {0} 的可靠 64 位显存数值。请修复显卡驱动后重新检查。" } },
            { "unsupportedVendor", new[] { "{0} is not supported by the official Windows v1.3.0 path. Intel Arc needs a separate official test build; integrated graphics cannot be substituted for a supported discrete GPU.", "官方 Windows v1.3.0 路径不支持 {0}。Intel Arc 需要官方单独测试包，核显不能替代受支持的独立显卡。" } },
            { "unsupportedDxr", new[] { "{0} is in a GPU family documented as lacking the required DXR / Shader Model support. Updating drivers or clearing cache cannot add these hardware features.", "{0} 所属显卡系列缺少官方要求的 DXR／着色器模型能力。更新驱动或清理缓存无法增加这些硬件功能。" } },
            { "lowVram", new[] { "Only about {0} GB of dedicated VRAM was detected. The official guide documents 6 GB as tight; below 6 GB there is no reliable recommended configuration.", "检测到独立显存约 {0} GB。官方指南指出 6 GB 已经很紧张，低于 6 GB 没有可靠的推荐配置。" } },
            { "packageMismatch", new[] { "The selected GPU is {0}, but the runtime is identified as {1}. Use the matching official Windows FULL package. NVIDIA and AMD binaries are not interchangeable.", "当前选择 {0} 显卡，但运行包识别为 {1}。请使用匹配的官方 Windows FULL 包，NVIDIA 与 AMD 程序不能混用。" } },
            { "packageUnknown", new[] { "The runtime channel cannot be verified from BUILD.txt or the known v1.3.0 hashes. Confirm that this FULL package is intended for {0} before continuing.", "无法通过 BUILD.txt 或已知的 v1.3.0 哈希核实运行包通道。继续前请确认此 FULL 包适用于 {0}。" } },
            { "nvCurrent", new[] { "NVIDIA Shader Heap: current {0} MiB; recommended {1} MiB", "NVIDIA Shader Heap：当前 {0} MiB，建议 {1} MiB" } },
            { "amdNoNv", new[] { "AMD: nv-profile is not applicable. Verify the AMD runtime channel and use the VRAM-appropriate launcher.", "AMD：不适用 nv-profile。请核实 AMD 运行包通道，并选择与显存匹配的启动方式。" } },
            { "seriesS", new[] { "Series S (1920×1080 output)", "Series S（1920×1080 输出）" } },
            { "seriesX", new[] { "Series X (default 3840×2160 output)", "Series X（默认 3840×2160 输出）" } },
            { "streamAdvice", new[] { " · If VRAM pressure occurs: stream_budget = {0}", " · 如出现显存压力，可设置 stream_budget = {0}" } },
            { "checkComplete", new[] { "Environment check finished. No configuration was changed and the game was not launched.", "环境检查完成。未修改任何配置，也未启动游戏。" } },
            { "confirmTitle", new[] { "Confirm configuration", "确认配置方案" } },
            { "confirmSummary", new[] { "GPU: {0}\r\nDedicated VRAM: {1} MiB\r\nRuntime: {2}\r\nGame: {3}\r\nLaunch: {4}\r\n{5}\r\n\r\nThe helper will save game-dir.txt (backing up an existing file). NVIDIA Shader Heap will be changed if needed, then Series S/X will be launched with ADMINISTRATOR privileges. Windows will request permission for each elevated operation that needs it.\r\n\r\nContinue?", "显卡：{0}\r\n独立显存：{1} MiB\r\n运行包：{2}\r\n游戏目录：{3}\r\n启动方式：{4}\r\n{5}\r\n\r\n程序将保存 game-dir.txt（已有文件会先备份），按需修改 NVIDIA Shader Heap，随后以管理员权限启动 Series S／X。需要提权的操作会分别请求 Windows 授权。\r\n\r\n是否继续？" } },
            { "cancelled", new[] { "Cancelled. No configuration was changed and the game was not launched.", "已取消。未修改配置，也未启动游戏。" } },
            { "adminRequired", new[] { "Windows will request administrator access for the NVIDIA change if the helper is not already elevated. Series S/X will also be launched as administrator.", "如果当前助手尚未提权，Windows 将请求管理员权限以修改 NVIDIA 配置。Series S／X 也会以管理员权限启动。" } },
            { "launchAdminCancelled", new[] { "Administrator access was not granted for Series S/X. The game was not launched.", "未获得 Series S／X 所需的管理员权限，游戏未启动。" } },
            { "adminCancelled", new[] { "Administrator access was not granted. The NVIDIA profile was not changed and the game was not launched.", "未获得管理员权限。NVIDIA 配置未修改，游戏未启动。" } },
            { "adminFailed", new[] { "The elevated NVIDIA configuration task failed with exit code {0}. Review the message shown by that task; the game was not launched.", "NVIDIA 管理员配置任务失败，退出代码为 {0}。请查看该任务显示的错误；游戏未启动。" } },
            { "nvVerified", new[] { "NVIDIA Shader Heap verified: {0} MiB", "NVIDIA Shader Heap 已核实：{0} MiB" } },
            { "nvMismatch", new[] { "NVIDIA Shader Heap verification failed. Expected {0} MiB, but the query returned {1} MiB. The game was not launched.", "NVIDIA Shader Heap 复查失败。期望 {0} MiB，查询结果为 {1} MiB。游戏未启动。" } },
            { "gameDirSaved", new[] { "Saved and verified game-dir.txt: {0}", "已保存并核实 game-dir.txt：{0}" } },
            { "gameImageVerified", new[] { "game_scarlett_master.exe passed Larp's read-only PE inspection.", "game_scarlett_master.exe 已通过 Larp 官方只读 PE 检查。" } },
            { "gameImageInvalid", new[] { "Larp's read-only inspection could not parse game_scarlett_master.exe. Restore an original, unmodified executable for the supported game version from your own backup, then run this check again. Do not clear shader cache or download replacement DLLs. The official output is:\r\n\r\n{0}", "Larp 官方只读检查无法解析 game_scarlett_master.exe。请从自己的原始备份恢复受支持版本、未经修改的游戏主程序，然后重新检查。不要清理着色器缓存，也不要从其他网站下载替换 DLL。官方输出：\r\n\r\n{0}" } },
            { "launcherOpened", new[] { "Opening {0} as administrator. Waiting for the actual larp.exe process; an open command window alone does not mean the game is running.", "正在以管理员权限打开 {0}，等待真正的 larp.exe 进程。仅有命令窗口打开并不代表游戏正在运行。" } },
            { "gameRunning", new[] { "larp.exe is running through {0}. Wait for shader compilation to reach 100% on the first run.", "larp.exe 已通过 {0} 运行。首次运行请等待着色器编译达到 100%。" } },
            { "launcherNoGame", new[] { "No running larp.exe has been detected yet. Check the launcher window. If it shows an error or asks for a key, read the message and press a key once to finish.", "尚未检测到运行中的 larp.exe。请查看启动窗口；如果出现错误或等待按键提示，请先阅读信息，再按一次按键结束。" } },
            { "gameStoppedOpen", new[] { "larp.exe exited with code {0}; the launcher is still open. Review its message and press a key once to finish.", "larp.exe 已退出，代码为 {0}，启动窗口仍然打开。请查看窗口信息，再按一次按键结束。" } },
            { "gameStopped", new[] { "larp.exe exited with code {0}.", "larp.exe 已退出，代码为 {0}。" } },
            { "gameClosedOpen", new[] { "The larp.exe process has exited, but the launcher window is still open. Check its message and press a key once to finish.", "larp.exe 进程已退出，但启动窗口仍然打开。请查看窗口信息，再按一次按键结束。" } },
            { "gameClosed", new[] { "The larp.exe process is no longer running.", "larp.exe 进程已不在运行。" } },
            { "gameAlreadyRunning", new[] { "larp.exe is already running. Close the existing game before starting another copy.", "检测到 larp.exe 已在运行。请先关闭现有游戏，避免重复启动。" } },
            { "gameExited", new[] { "The game exited normally.", "游戏已正常退出。" } },
            { "gameNotObserved", new[] { "The launcher returned 0, but no running game process was observed. Review the logs before considering this a successful run.", "启动器返回 0，但未观察到游戏进程运行。需要检查日志，不能据此认定游戏已成功运行。" } },
            { "gameExitUnknown", new[] { "larp.exe exited, but Windows did not provide its exit code. Review the launcher output and logs; this will not be reported as a normal exit.", "larp.exe 已退出，但 Windows 未能提供其退出码。请检查启动窗口和日志；程序不会将此情况报告为正常退出。" } },
            { "gameFailed", new[] { "Launch failed with code {0}. Review the launcher output and the latest log excerpts in Diagnostics; the code alone may not identify a unique cause.", "启动失败，代码为 {0}。请查看启动窗口及“诊断”中的最新日志摘录；仅凭代码可能无法确定唯一原因。" } },
            { "zipPrompt", new[] { "Create the official diagnostic ZIP now? Review it for personal information before sharing.", "是否现在使用官方命令打包诊断日志？分享前请检查其中是否包含个人信息。" } },
            { "zipSuccess", new[] { "Diagnostic command finished:\r\n{0}", "诊断命令执行完成：\r\n{0}" } },
            { "zipFailed", new[] { "zip-logs failed with exit code {0}:\r\n{1}", "zip-logs 执行失败，退出代码 {0}：\r\n{1}" } },
            { "logsMissing", new[] { "Select a valid Larp runtime first. The helper reads logs\\play.log and data\\7952987A\\crashes.log without changing them.", "请先选择有效的 Larp 运行包。程序只读取 logs\\play.log 与 data\\7952987A\\crashes.log，不会修改它们。" } },
            { "logMatches", new[] { "Verified entries found in the latest logs:", "在最新日志中找到以下可核实条目：" } },
            { "noLogMatches", new[] { "No known code or offset was found in the available logs. Create a diagnostic ZIP and include your GPU, driver, OS, CPU, RAM and launcher in the report.", "现有日志中没有找到已知代码或偏移。请打包诊断日志，并在反馈时附上显卡、驱动、系统、CPU、内存和启动方式。" } },
            { "recentPlayLog", new[] { "Latest play.log excerpt (read-only):", "最新 play.log 摘录（只读）：" } },
            { "recentCrashLog", new[] { "Latest crashes.log excerpt (read-only):", "最新 crashes.log 摘录（只读）：" } },
            { "busyClose", new[] { "The current operation is still running. Wait for it to finish before closing.", "当前操作尚未结束，请等待完成后再关闭。" } },
            { "alreadyRunning", new[] { "LarpHelper from this folder is already running.", "此目录中的 LarpHelper 已在运行。" } },
            { "settingsWarning", new[] { "Settings could not be saved: {0}", "无法保存设置：{0}" } },
            { "startup", new[] { "Interface started. No system configuration has been changed.", "界面已启动。尚未修改任何系统配置。" } },
            { "adminChildError", new[] { "NVIDIA profile task failed:\r\n{0}", "NVIDIA 配置任务失败：\r\n{0}" } },
            { "adminChildBadState", new[] { "The elevated task received invalid parameters.", "管理员任务收到的参数无效。" } }
        };

        public static string Current { get; private set; }

        static I18n()
        {
            Current = "en";
        }

        public static bool IsChinese { get { return Current == "zh-CN"; } }

        public static void SetLanguage(string language)
        {
            Current = string.Equals(language, "zh-CN", StringComparison.OrdinalIgnoreCase) ? "zh-CN" : "en";
            CultureInfo culture = new CultureInfo(IsChinese ? "zh-CN" : "en-US");
            Thread.CurrentThread.CurrentUICulture = culture;
            Thread.CurrentThread.CurrentCulture = culture;
        }

        public static string T(string key)
        {
            string[] values;
            return Text.TryGetValue(key, out values) ? values[IsChinese ? 1 : 0] : key;
        }

        public static string F(string key, params object[] args)
        {
            return string.Format(CurrentCulture, T(key), args);
        }

        private static CultureInfo CurrentCulture { get { return Thread.CurrentThread.CurrentCulture; } }
    }

    internal sealed class LanguageItem
    {
        public string Code { get; set; }
        public string Label { get; set; }
        public override string ToString() { return Label; }
    }

    public sealed class UserSettings
    {
        public string Language { get; set; }
        public string LarpRoot { get; set; }
        public string GameDir { get; set; }
    }

    internal static class SettingsStore
    {
        private static string DirectoryPath
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LarpHelper"); }
        }

        public static string LogDirectory { get { return Path.Combine(DirectoryPath, "Logs"); } }
        private static string FilePath { get { return Path.Combine(DirectoryPath, "settings.json"); } }

        public static UserSettings Load()
        {
            try
            {
                if (!File.Exists(FilePath)) return new UserSettings { Language = "en" };
                UserSettings value = new JavaScriptSerializer().Deserialize<UserSettings>(File.ReadAllText(FilePath, Encoding.UTF8));
                return value ?? new UserSettings { Language = "en" };
            }
            catch
            {
                return new UserSettings { Language = "en" };
            }
        }

        public static void Save(UserSettings settings)
        {
            Directory.CreateDirectory(DirectoryPath);
            string temporary = FilePath + ".tmp";
            string json = new JavaScriptSerializer().Serialize(settings);
            File.WriteAllText(temporary, json, new UTF8Encoding(false));
            try
            {
                if (File.Exists(FilePath)) File.Replace(temporary, FilePath, null);
                else File.Move(temporary, FilePath);
            }
            finally
            {
                if (File.Exists(temporary)) File.Delete(temporary);
            }
        }
    }
}
