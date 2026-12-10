using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace LarpHelper
{
    internal sealed class DiagnosticEntry
    {
        public string Id { get; set; }
        public int? ExitCode { get; set; }
        public string Hex { get; set; }
        public string Offset { get; set; }
        public string[] Aliases { get; set; }
        public string TitleEn { get; set; }
        public string TitleZh { get; set; }
        public string CauseEn { get; set; }
        public string CauseZh { get; set; }
        public string[] StepsEn { get; set; }
        public string[] StepsZh { get; set; }
        public string SourceUrl { get; set; }

        public string Title { get { return I18n.IsChinese ? TitleZh : TitleEn; } }
        public string Cause { get { return I18n.IsChinese ? CauseZh : CauseEn; } }
        public string[] Steps { get { return I18n.IsChinese ? StepsZh : StepsEn; } }

        public string CodeLabel
        {
            get
            {
                if (!string.IsNullOrEmpty(Offset)) return "+0x" + Offset;
                if (ExitCode.HasValue) return ProcessTools.FormatExitCode(ExitCode.Value);
                if (!string.IsNullOrEmpty(Hex)) return Hex;
                return Id;
            }
        }
    }

    internal static class DiagnosticsCatalog
    {
        private const string Guide = "https://github.com/larpcity/larp/blob/v1.3.0/docs/troubleshooting-and-crashes.md";
        private static List<DiagnosticEntry> Entries = BuildEntries();

        public static IList<DiagnosticEntry> All { get { return Entries.AsReadOnly(); } }

        private static DiagnosticEntry Add(string id, int? code, string hex, string offset, string titleEn, string titleZh,
            string causeEn, string causeZh, string[] stepsEn, string[] stepsZh, params string[] aliases)
        {
            DiagnosticEntry entry = new DiagnosticEntry
            {
                Id = id, ExitCode = code, Hex = hex, Offset = offset,
                TitleEn = titleEn, TitleZh = titleZh, CauseEn = causeEn, CauseZh = causeZh,
                StepsEn = stepsEn, StepsZh = stepsZh, SourceUrl = Guide,
                Aliases = aliases ?? new string[0]
            };
            Entries.Add(entry);
            return entry;
        }

        private static DiagnosticEntry AddWithSource(string id, int? code, string hex, string offset, string titleEn, string titleZh,
            string causeEn, string causeZh, string[] stepsEn, string[] stepsZh, string sourceUrl, params string[] aliases)
        {
            DiagnosticEntry entry = new DiagnosticEntry
            {
                Id = id, ExitCode = code, Hex = hex, Offset = offset,
                TitleEn = titleEn, TitleZh = titleZh, CauseEn = causeEn, CauseZh = causeZh,
                StepsEn = stepsEn, StepsZh = stepsZh, SourceUrl = sourceUrl,
                Aliases = aliases ?? new string[0]
            };
            Entries.Add(entry);
            return entry;
        }

        private static List<DiagnosticEntry> BuildEntries()
        {
            List<DiagnosticEntry> list = new List<DiagnosticEntry>();
            Entries = list;
            Add("device-removed", -2005270523, "0x887A0005", null,
                "GPU device removed", "显卡设备被移除",
                "The GPU hung or its driver reset. On NVIDIA, a small shader heap or a hand-made driver profile is common. On AMD or low-VRAM cards, memory pressure is another documented cause. The code alone does not prove one cause.",
                "显卡挂起或驱动重置。NVIDIA 常见于 Shader Heap 过小或手工驱动配置冲突；AMD 或低显存显卡也可能是显存压力。仅凭代码不能确定唯一原因。",
                new[] {
                    "NVIDIA: query larp.exe nv-profile, then apply 1024 MiB for 8–10 GB or 2048 MiB for 12 GB+ as administrator and query it again.",
                    "If a hand-made NVIDIA Profile Inspector profile names larp.exe by path, remove that conflicting profile and repeat the official command. Do not create a profile for victory.exe.",
                    "AMD / low VRAM: use series-s.cmd. For documented 8–12 GB pressure cases, stream_budget = 2500 is an official troubleshooting option.",
                    "If OptiScaler with DLSS input is in use and removal happens right after loading, the v1.3.0 notes mention turning the upscaler off before loading a save, then back on, as a community workaround.",
                    "If it persists, collect zip-logs with the removal reason and DRED output; do not repeatedly clear cache as a generic fix."
                },
                new[] {
                    "NVIDIA：先运行 larp.exe nv-profile 查询；8–10 GB 使用 1024 MiB，12 GB 及以上使用 2048 MiB，以管理员权限修改后再次查询。",
                    "如果手工 NVIDIA Profile Inspector 配置按路径绑定了 larp.exe，请删除冲突配置并重试官方命令；不要给 victory.exe 建配置。",
                    "AMD／低显存：先使用 series-s.cmd。官方针对 8–12 GB 显存压力的故障排查选项是 stream_budget = 2500。",
                    "如果使用 OptiScaler 的 DLSS 输入并且在载入后立即出现此错误，v1.3.0 说明记录了玩家提供的临时办法：载入存档前关闭 upscaler，载入后再开启。",
                    "仍未解决时，打包 zip-logs 并附上移除原因和 DRED 信息；不要把反复清空缓存当作通用修复。"
                }, "DXGI_ERROR_DEVICE_REMOVED", "0x887A0005", "-2005270523");

            Add("device-hung", -2005270522, "0x887A0006", null,
                "GPU device hung", "显卡设备挂起",
                "The graphics device stopped responding. The removal reason and DRED records in play.log are needed to narrow it down.",
                "显卡设备停止响应，需要结合 play.log 中的移除原因和 DRED 记录进一步判断。",
                new[] {
                    "Use series-s.cmd first, especially on AMD or cards with limited VRAM.",
                    "For diagnosis, run once with LARP_D3D12_DRED=1, then collect zip-logs. This is a logging aid, not a fix.",
                    "Report the GPU, driver, OS, launcher, removal reason and DRED output through the official issue tracker."
                },
                new[] {
                    "先使用 series-s.cmd，尤其是在 AMD 或显存较小的显卡上。",
                    "诊断时可设置 LARP_D3D12_DRED=1 运行一次，然后打包 zip-logs。这个开关只增加日志，不是修复。",
                    "通过官方 Issue 提交显卡、驱动、系统、启动方式、移除原因和 DRED 输出。"
                }, "DXGI_ERROR_DEVICE_HUNG", "0x887A0006", "-2005270522");

            Add("access-violation", -1073741819, "0xC0000005", null,
                "Access violation — check the faulting module", "访问冲突——必须检查故障模块",
                "This is a generic access violation, not a specific AMD error. Only when crashes.log names amdxc64.dll during shader compilation on supported Radeon cards does the documented AMD compiler-crash guidance apply.",
                "这是通用访问冲突，并不等于 AMD 特定故障。只有 crashes.log 在着色器编译阶段指向 amdxc64.dll 时，才适用官方 AMD 编译器崩溃处理步骤。",
                new[] {
                    "Read crashes.log and identify the faulting module and crash offset before changing settings.",
                    "For the documented amdxc64.dll case: install the newest official Windows AMD package recommended on the Releases page. Stable v1.3.0 already provides separate AMD assets; never substitute the NVIDIA binary.",
                    "For that specific AMD compiler case, the official guide requires clearing Larp\\cache after updating. This causes a slow shader rebuild. Never delete Larp\\data or saves.",
                    "For any other module or unknown offset, create zip-logs and report the evidence instead of applying the AMD workaround."
                },
                new[] {
                    "先读取 crashes.log，确认故障模块和崩溃偏移，再修改设置。",
                    "对于文档所述 amdxc64.dll 情况：安装官方 Releases 页面推荐的最新 Windows AMD 包。稳定版 v1.3.0 已提供独立 AMD 附件，不能替换成 NVIDIA 程序。",
                    "仅针对这一特定 AMD 编译器故障，官方要求更新后清空 Larp\\cache。此操作会导致耗时较长的着色器重建；绝不能删除 Larp\\data 或存档。",
                    "如果是其他模块或未知偏移，请打包 zip-logs 并提交证据，不要套用 AMD 的处理方法。"
                }, "0xC0000005", "-1073741819", "amdxc64.dll", "access violation");

            Add("intentional-abort", -1073740791, "0xC0000409", null,
                "Intentional abort — check for WaterTarget", "程序主动中止——检查 WaterTarget",
                "The code is a generic intentional-abort status. When the log says WaterTarget: no host copy, the documented causes are selecting an integrated GPU, VRAM pressure, or insufficient Windows commit space.",
                "此代码是通用的程序主动中止状态。日志同时出现 WaterTarget: no host copy 时，官方记录的原因包括误用核显、显存压力或 Windows 提交内存不足。",
                new[] {
                    "Confirm the log actually contains WaterTarget before using these steps.",
                    "On laptops or systems with integrated graphics, set Larp\\bin\\larp.exe to High Performance in Windows Settings > System > Display > Graphics.",
                    "Use series-s.cmd; for 6–8 GB pressure cases the guide suggests stream_budget = 2000 or 2500 and closing VRAM-heavy background applications.",
                    "Use a system-managed pagefile, or a suitably sized pagefile on an SSD with free space. The guide suggests at least 2× physical RAM for affected systems.",
                    "If WaterTarget is absent, inspect the actual log message and create zip-logs."
                },
                new[] {
                    "先确认日志确实包含 WaterTarget，再使用以下步骤。",
                    "笔记本或带核显的电脑：在 Windows 设置 → 系统 → 显示 → 图形中，将 Larp\\bin\\larp.exe 设置为高性能。",
                    "使用 series-s.cmd；官方针对 6–8 GB 显存压力建议 stream_budget = 2000 或 2500，并关闭占用显存的后台程序。",
                    "使用系统管理的分页文件，或在有足够空间的 SSD 上设置合适大小；官方针对受影响系统建议至少为物理内存的 2 倍。",
                    "如果没有 WaterTarget，请检查日志中的实际错误并打包 zip-logs。"
                }, "0xC0000409", "-1073740791", "WaterTarget", "no host copy of the texture");

            Add("unsupported-gpu", 78, "0x4E", null,
                "The GPU lacks required DirectX ray tracing", "显卡缺少所需的 DirectX 光线追踪能力",
                "larp reports host device: unsupported GPU when the adapter has no required DXR support. GTX 10-series and other older GPUs are documented as unsupported.",
                "当显卡缺少所需 DXR 能力时，larp 会报告 host device: unsupported GPU。GTX 10 系列等旧显卡在官方文档中属于不支持范围。",
                new[] {
                    "Use a GPU that meets the official DXR / Shader Model requirements.",
                    "Do not treat LARP_ALLOW_NO_RT=1 as a fix: the official guide warns that 3D scenes are expected to stall or crash.",
                    "If the report seems wrong for your GPU, attach play.log so the detected adapter and feature level can be checked."
                },
                new[] {
                    "使用满足官方 DXR／着色器模型要求的显卡。",
                    "不要把 LARP_ALLOW_NO_RT=1 当作修复；官方明确警告进入 3D 场景后仍可能卡住或崩溃。",
                    "如果你的显卡理论上受支持，请附上 play.log，以便核实实际选择的显卡和功能级别。"
                }, "host device: unsupported GPU", "0x4E", "no DirectX ray tracing");

            Add("engine-breakpoint", -2147483645, "0x80000003", null,
                "Engine breakpoint — an exact crash offset is required", "引擎断点——需要准确的崩溃偏移",
                "This is a generic engine assertion. The +0x… offset in crashes.log distinguishes missing textures, resolution assertions, package mount failures, audio failures and watchdog stops.",
                "这是通用引擎断言。必须结合 crashes.log 中的 +0x… 偏移，才能区分纹理缺失、分辨率断言、包挂载失败、音频故障或看门狗中止。",
                new[] {
                    "Open Larp\\data\\7952987A\\crashes.log and copy the +0x… value after the DLL name into the lookup box.",
                    "Do not choose a fix from this generic code alone.",
                    "If no offset is recorded, create zip-logs and include the time and stage of the crash."
                },
                new[] {
                    "打开 Larp\\data\\7952987A\\crashes.log，将 DLL 名称后的 +0x… 数值复制到查询框。",
                    "不要仅凭这个通用代码选择修复方法。",
                    "如果没有记录偏移，请打包 zip-logs，并说明崩溃发生的阶段和时间。"
                }, "0x80000003", "-2147483645", "unhandled exception");

            Add("missing-texture-db", null, null, "3e42541",
                "Missing graphics texture database", "缺少图形纹理数据库",
                "This documented offset commonly indicates that data\\ttdb\\graphics\\ttdb_graphics.ttpf is missing or invalid shortly after the title screen.",
                "官方记录的这个偏移通常表示进入标题画面后，data\\ttdb\\graphics\\ttdb_graphics.ttpf 缺失或异常。",
                new[] {
                    "Verify <game>\\data\\ttdb\\graphics\\ttdb_graphics.ttpf exists and is exactly 34,411,776 bytes.",
                    "Restore it from your complete, legally obtained game files, then verify game-dir.txt points to that same complete folder."
                },
                new[] {
                    "确认 <游戏目录>\\data\\ttdb\\graphics\\ttdb_graphics.ttpf 存在，且大小恰好为 34,411,776 字节。",
                    "从自己合法持有且完整的游戏文件中恢复，然后核实 game-dir.txt 指向同一个完整目录。"
                }, "+0x3e42541", "0x3e42541");

            Add("resolution-assert", null, null, "247af2d",
                "Resolution / UI render-target assertion", "分辨率／界面渲染目标断言",
                "Older builds could assert at System Init, Frame 0 after a custom output resolution was selected. Current builds support specific presets, not arbitrary dimensions.",
                "旧版本在修改输出分辨率后可能于 System Init、Frame 0 触发此断言。当前版本只支持特定预设，并不支持任意尺寸。",
                new[] {
                    "Update to a current official build. Supported documented presets include 2560×1440, 1920×1080, 1664×936, 1280×720 and specific ultrawide sizes.",
                    "On an older build or an unsupported custom dimension, remove the custom resolution line from Larp\\data\\7952987A\\settings.ini after backing it up."
                },
                new[] {
                    "更新到当前官方版本。文档列出的预设包括 2560×1440、1920×1080、1664×936、1280×720 和特定超宽尺寸。",
                    "旧版本或不受支持的自定义尺寸：先备份，再删除 Larp\\data\\7952987A\\settings.ini 中自定义的 resolution 行。"
                }, "+0x247af2d", "0x247af2d");

            Add("series-s-dlaa", null, null, "2219650",
                "Series S native DLAA assertion", "Series S 原生 DLAA 断言",
                "Series S mode does not support native 1920×1080 DLAA (upscaler_mode = native) at this documented offset.",
                "官方记录表明，Series S 模式在此偏移不支持原生 1920×1080 DLAA（upscaler_mode = native）。",
                new[] {
                    "Change upscaler_mode to quality or performance in Larp\\data\\7952987A\\settings.ini, or use series-x.cmd."
                },
                new[] {
                    "在 Larp\\data\\7952987A\\settings.ini 中将 upscaler_mode 改为 quality 或 performance，或者改用 series-x.cmd。"
                }, "+0x2219650", "0x2219650", "upscaler_mode = native");

            Add("package-mount", null, null, "2237178",
                "Game package mount failure", "游戏包挂载失败",
                "Offsets +0x2237178 and +0x2237320 are associated with missing, renamed or misplaced appdata0.rpf and other package mount failures.",
                "偏移 +0x2237178 与 +0x2237320 对应 appdata0.rpf 缺失、改名、位置错误等游戏包挂载故障。",
                new[] {
                    "Keep game_scarlett_master.exe, appdata0.rpf and the other RPF archives in the exact same directory.",
                    "Restore any renamed or missing RPF from your complete game files, then save the correct folder in game-dir.txt again."
                },
                new[] {
                    "确保 game_scarlett_master.exe、appdata0.rpf 和其他 RPF 文件位于完全相同的目录。",
                    "从完整游戏文件中恢复被改名或缺失的 RPF，然后重新保存正确的 game-dir.txt。"
                }, "+0x2237178", "0x2237178", "+0x2237320", "0x2237320", "appdata0.rpf");

            Add("corrupt-rpf", null, null, "1ce6e13",
                "Truncated or zero-filled RPF data", "RPF 数据被截断或填零",
                "Offsets +0x1ce6e13 and +0x29defb1 are associated with corrupted RPF contents, sometimes even when the displayed file size looks correct.",
                "偏移 +0x1ce6e13 与 +0x29defb1 对应 RPF 内容损坏；有时文件显示的大小正常，内容仍可能被截断或填零。",
                new[] {
                    "Re-verify integrity and restore the affected RPF files from your original, complete backup.",
                    "Do not expect clearing the shader cache to repair damaged game archives."
                },
                new[] {
                    "重新校验完整性，并从原始完整备份恢复受影响的 RPF 文件。",
                    "清理着色器缓存不能修复损坏的游戏包，不要把它当作解决办法。"
                }, "+0x1ce6e13", "0x1ce6e13", "+0x29defb1", "0x29defb1");

            Add("audio-frame82", null, null, "4dcbc9d",
                "Default audio output setup failure", "默认音频输出设备初始化失败",
                "This documented Frame 82 crash involved failure to initialize the default spatial-audio output. Current LarpCity builds contain a lock-handling fix.",
                "官方记录的 Frame 82 崩溃与默认空间音频输出初始化失败有关，当前 LarpCity 版本已包含锁处理修复。",
                new[] {
                    "Update to a current official build first.",
                    "Check that a working default playback device is enabled. The guide reports that setting Windows Sonic once and then turning spatial sound off again helped one affected PC; this is not a universal guaranteed fix."
                },
                new[] {
                    "先更新到当前官方版本。",
                    "确认默认播放设备可用。官方记录中，有一台电脑通过先启用 Windows Sonic、再关闭空间音效恢复；这只是个案处理经验，不是通用保证。"
                }, "+0x4dcbc9d", "0x4dcbc9d", "Frame: 82");

            Add("title-watchdog", null, null, "2215c35",
                "Title watchdog stopped a stalled frame loop", "游戏看门狗中止了卡住的帧循环",
                "Offsets +0x2215c35 and +0x23cf683 indicate the title's 30-second watchdog fired, often during heavy first-time shader compilation or disk stalls.",
                "偏移 +0x2215c35 与 +0x23cf683 表示游戏 30 秒看门狗触发，常见于首次大量着色器编译或磁盘停顿。",
                new[] {
                    "Relaunch without deleting cache: already compiled pipeline blobs are kept and the next start can continue.",
                    "If it repeats, collect zip-logs. LARP_STACKS_AT_KILL=1 can add thread stacks for diagnosis.",
                    "Do not use LARP_TITLE_WATCHDOG=0 as a routine fix; a real hang will then remain open indefinitely."
                },
                new[] {
                    "不要清空缓存，直接重新启动；已编译的管线缓存会保留，下次可以继续。",
                    "如果反复出现，请打包 zip-logs。LARP_STACKS_AT_KILL=1 可记录线程堆栈用于诊断。",
                    "不要把 LARP_TITLE_WATCHDOG=0 当作常规修复；真正卡死时程序将一直停在那里。"
                }, "+0x2215c35", "0x2215c35", "+0x23cf683", "0x23cf683");

            Add("missing-shaders", null, null, null,
                "Replacement shaders are missing", "缺少替换着色器",
                "larp.exe is being run outside a complete FULL runtime, or the runtime's shader-replace folder is missing.",
                "larp.exe 未在完整 FULL 运行包中运行，或者运行包缺少 shader-replace 目录。",
                new[] {
                    "Use the official FULL package for your GPU and keep larp.exe inside Larp\\bin next to shader-replace, dlss and fsr.",
                    "Launch through series-s.cmd or series-x.cmd, not by double-clicking larp.exe."
                },
                new[] {
                    "使用与显卡匹配的官方 FULL 包，确保 larp.exe 位于 Larp\\bin，并与 shader-replace、dlss、fsr 保持原有结构。",
                    "通过 series-s.cmd 或 series-x.cmd 启动，不要直接双击 larp.exe。"
                }, "no replacement shaders", "none of these folders exists");

            Add("invalid-game-option", null, null, null,
                "game_dir is not a valid options.ini setting", "options.ini 不支持 game_dir 设置",
                "The launcher does not read game_dir from options.ini. The game location belongs in game-dir.txt or LARP_GAME_DIR for a direct CLI launch.",
                "启动器不会从 options.ini 读取 game_dir。游戏位置应写入 game-dir.txt，直接命令行启动时才使用 LARP_GAME_DIR。",
                new[] {
                    "Back up options.ini and remove only the invalid game_dir line.",
                    "Select the correct game folder in LarpHelper so it can write game-dir.txt, then launch through the normal package launcher."
                },
                new[] {
                    "备份 options.ini，只删除无效的 game_dir 行。",
                    "在 LarpHelper 中选择正确游戏目录，让程序写入 game-dir.txt，再通过运行包原有启动器启动。"
                }, "not an option: game_dir", "game_dir =");

            Add("no-breadcrumbs", null, "0x887A0004", null,
                "DRED breadcrumbs unavailable — not the root cause", "DRED 跟踪不可用——不是根因",
                "In older logs, no breadcrumbs (0x887A0004) means device-removed diagnostic data was unavailable. It is not itself the reason for the later removal.",
                "旧日志中的 no breadcrumbs（0x887A0004）表示无法取得设备移除诊断数据，本身并不是后续设备移除的原因。",
                new[] {
                    "Look for the later 0x887A0005 removal reason and the surrounding play.log lines.",
                    "Use LARP_D3D12_DRED=1 for a diagnostic run and attach zip-logs if the problem repeats."
                },
                new[] {
                    "继续查看随后的 0x887A0005 移除原因及 play.log 上下文。",
                    "可设置 LARP_D3D12_DRED=1 做一次诊断运行；问题复现时提交 zip-logs。"
                }, "no breadcrumbs", "0x887A0004");

            AddWithSource("malformed-image-import", null, null, null,
                "PE import directory cannot be read", "PE 导入目录无法读取",
                "Larp's PE parser cannot map an import-directory virtual address to valid section data. This happens before graphics or shader initialization. The error alone does not distinguish a damaged or modified executable from a parser compatibility issue.",
                "Larp 的 PE 解析器无法将导入目录虚拟地址映射到有效文件区段。此错误发生在显卡和着色器初始化之前，仅凭该错误无法区分文件损坏、文件被修改或解析器兼容性问题。",
                new[] {
                    "Run larp.exe inspect with the full path to game_scarlett_master.exe from the Larp folder. This is an official read-only check.",
                    "If inspect returns the same error, restore an original, unmodified executable for the supported game version from your own complete backup and inspect it again.",
                    "If the game executable passes, keep that output and collect zip-logs to investigate other PE files. Do not manually replace Windows system DLLs.",
                    "Do not use shader-cache deletion or NVIDIA heap changes as a fix for this PE parsing error."
                },
                new[] {
                    "在 Larp 目录运行 larp.exe inspect，并传入 game_scarlett_master.exe 的完整路径。这是官方只读检查。",
                    "如果 inspect 返回相同错误，请从自己的完整原始备份恢复受支持版本、未经修改的游戏主程序，然后重新检查。",
                    "如果游戏主程序通过检查，请保留输出并打包 zip-logs，继续排查其他 PE 文件。不要手工替换 Windows 系统 DLL。",
                    "不要把清理着色器缓存或修改 NVIDIA Heap 当作 PE 解析错误的修复方法。"
                }, "https://github.com/larpcity/larp/blob/v1.3.0/crates/larp-pe/src/image.rs", "Invalid import data dir virtual address", "malformed image");

            AddWithSource("console-control-exit", -1073741510, "0xC000013A", null,
                "Console session interrupted", "控制台会话被中止",
                "Windows defines this as STATUS_CONTROL_C_EXIT. It commonly follows Ctrl+C, closing a console, or external termination. It is not a specific GPU or game crash diagnosis.",
                "Windows 将此代码定义为 STATUS_CONTROL_C_EXIT，常见于 Ctrl+C、关闭控制台或外部结束进程，不是特定的显卡或游戏崩溃诊断。",
                new[] {
                    "If the console was intentionally interrupted or closed, this code alone does not imply that game files need repair.",
                    "If nobody interrupted it, identify what closed the console and inspect earlier play.log and crashes.log entries before changing GPU settings.",
                    "Use timestamps to distinguish this event from an earlier exit 1 or another error code."
                },
                new[] {
                    "如果是有意中止或关闭控制台，仅凭此代码不说明需要修复游戏文件。",
                    "如果无人中止，请查明控制台被关闭的原因，并先检查 play.log 与 crashes.log 中更早的错误，再调整显卡设置。",
                    "通过时间戳区分此事件与更早的 exit 1 或其他错误代码。"
                }, "https://learn.microsoft.com/en-us/openspecs/windows_protocols/ms-erref/596a1078-e883-4972-9bbc-49e60bebca55", "STATUS_CONTROL_C_EXIT", "Application Exit by CTRL+C");
            return list;
        }

        public static IList<DiagnosticEntry> Lookup(string query)
        {
            if (string.IsNullOrWhiteSpace(query)) return new DiagnosticEntry[0];
            string text = query.Trim();
            List<DiagnosticEntry> offsetMatches = Entries.Where(e => !string.IsNullOrEmpty(e.Offset)
                && Regex.IsMatch(text, "\\+0x0*" + e.Offset + "\\b", RegexOptions.IgnoreCase)).ToList();
            if (offsetMatches.Count > 0) return offsetMatches;

            bool combinedCode = Regex.IsMatch(text, "^(?:exit\\s*:?\\s+)?-?\\d+\\s*\\(\\s*0x[0-9a-fA-F]{1,8}\\s*\\)$", RegexOptions.IgnoreCase);
            int? code = ParseExitCode(text);
            if (combinedCode)
                return code.HasValue ? Entries.Where(e => e.ExitCode.HasValue && e.ExitCode.Value == code.Value).ToArray() : new DiagnosticEntry[0];
            if (code.HasValue)
            {
                List<DiagnosticEntry> codeMatches = Entries.Where(e => e.ExitCode.HasValue && e.ExitCode.Value == code.Value).ToList();
                if (codeMatches.Count > 0) return codeMatches;
            }

            List<DiagnosticEntry> exact = Entries.Where(e => e.Aliases.Any(a => string.Equals(a, text, StringComparison.OrdinalIgnoreCase))
                || (!string.IsNullOrEmpty(e.Hex) && string.Equals(e.Hex, text, StringComparison.OrdinalIgnoreCase))).ToList();
            if (exact.Count > 0) return exact;

            return Entries.Where(e => e.Aliases.Any(alias => alias.Length >= 5 && text.IndexOf(alias, StringComparison.OrdinalIgnoreCase) >= 0)
                || (!string.IsNullOrEmpty(e.Hex) && Regex.IsMatch(text, Regex.Escape(e.Hex) + "\\b", RegexOptions.IgnoreCase))
                || (e.ExitCode.HasValue && e.ExitCode.Value != 78 && Regex.IsMatch(text, "(?<!\\d)" + Regex.Escape(e.ExitCode.Value.ToString(CultureInfo.InvariantCulture)) + "(?!\\d)"))).ToList();
        }

        public static IList<DiagnosticEntry> AnalyzeText(string text)
        {
            if (string.IsNullOrEmpty(text)) return new DiagnosticEntry[0];
            List<DiagnosticEntry> result = Entries.Where(e => !string.IsNullOrEmpty(e.Offset)
                && Regex.IsMatch(text, "\\+0x0*" + e.Offset + "\\b", RegexOptions.IgnoreCase)).ToList();
            foreach (DiagnosticEntry entry in Entries)
            {
                if (result.Contains(entry)) continue;
                bool aliasMatch = entry.Aliases.Any(alias => alias.Length >= 5 && text.IndexOf(alias, StringComparison.OrdinalIgnoreCase) >= 0);
                bool hexMatch = !string.IsNullOrEmpty(entry.Hex) && Regex.IsMatch(text, Regex.Escape(entry.Hex) + "\\b", RegexOptions.IgnoreCase);
                bool decimalMatch = entry.ExitCode.HasValue && entry.ExitCode.Value != 78
                    && Regex.IsMatch(text, "(?<!\\d)" + Regex.Escape(entry.ExitCode.Value.ToString(CultureInfo.InvariantCulture)) + "(?!\\d)");
                if (aliasMatch || hexMatch || decimalMatch) result.Add(entry);
            }
            return result;
        }

        private static int? ParseExitCode(string text)
        {
            string value = text.Trim();
            Match combined = Regex.Match(value, "^(?:exit\\s*:?\\s+)?(-?\\d+)\\s*\\(\\s*0x([0-9a-fA-F]{1,8})\\s*\\)$", RegexOptions.IgnoreCase);
            if (combined.Success)
            {
                int signed = 0;
                uint bits = 0;
                bool valid = int.TryParse(combined.Groups[1].Value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out signed)
                    && uint.TryParse(combined.Groups[2].Value, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out bits);
                return valid && signed == unchecked((int)bits) ? signed : new int?();
            }
            Match exitPrefix = Regex.Match(value, "^exit\\s*:?\\s+(.+)$", RegexOptions.IgnoreCase);
            if (exitPrefix.Success) value = exitPrefix.Groups[1].Value.Trim();
            int decimalValue;
            if (Regex.IsMatch(value, "^-?\\d+$") && int.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out decimalValue)) return decimalValue;
            if (Regex.IsMatch(value, "^0x[0-9a-fA-F]{1,8}$"))
            {
                uint unsigned;
                if (uint.TryParse(value.Substring(2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out unsigned)) return unchecked((int)unsigned);
            }
            return null;
        }
    }
}
