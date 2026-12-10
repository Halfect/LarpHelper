# LarpHelper

An independent, single-EXE Windows helper for configuring and diagnosing a legally obtained game installation with the [LarpCity](https://github.com/larpcity/larp) runtime. It is **not an official LarpCity project** and does not include the runtime, game files, saves, or proprietary assets.

> **Current version:** v0.2.0 test release. The Windows build workflow compiles the EXE and runs its offline self-tests before publishing. NVIDIA/AMD player hardware testing is still required; the EXE is unsigned.

简体中文说明见下文。

> **Player testing:** Real Windows 10/11 + NVIDIA/AMD results are needed. Follow the safe checklist and report one PC per comment in [v0.2.0 testing issue #1](https://github.com/Halfect/LarpHelper/issues/1). Review logs for personal information before sharing.
>
> **玩家测试：**正在征集 Windows 10／11、NVIDIA／AMD 实机结果。请按照[第二版测试招募帖 #1](https://github.com/Halfect/LarpHelper/issues/1)的步骤测试，每台电脑单独回复一条评论；分享日志前先检查个人信息。

## What this version changes

- English is the default interface language. Use the language selector in the upper-right corner to switch to 简体中文; the selection and folder choices are remembered.
- The helper EXE, Larp runtime, and game folder **do not need to be together**. Select the runtime and game folders independently.
- Only the selected runtime and game paths must be short, local, visible-ASCII paths. The helper's own location is not restricted.
- NVIDIA and AMD adapters are enumerated through 64-bit DXGI dedicated-memory values. An unreliable WMI fallback is never used to guess a configuration.
- The runtime channel is checked against `BUILD.txt` and the known v1.3.0 NVIDIA/AMD hashes. Unknown packages produce a warning and require confirmation rather than a guessed channel.
- Official exit codes and crash offsets, PE parser errors, and selected log symptoms open bilingual, source-linked guidance. Unknown codes remain unknown.
- A pre-launch read-only inspection checks `game_scarlett_master.exe`. Independent monitoring tracks the real game process and preserves its failure code even if the launcher stays open or returns zero.
- Automatic Larp updates are **not** included in this version.

## Requirements

1. 64-bit Windows 10 or Windows 11.
2. A matching official LarpCity **FULL** Windows package for the GPU channel — not a source-code archive or an UPDATE-only package.
3. Your own complete, unpacked game files, including `game_scarlett_master.exe`, the RPF archives, and `data\ttdb\graphics\ttdb_graphics.ttpf` (exactly 34,411,776 bytes).
4. Local runtime and game paths containing visible ASCII characters only, each shorter than 240 characters. UNC and network paths are rejected. Spaces are allowed.
5. Microsoft's Visual C++ 2015–2022 x64 runtime if the checker reports it missing.

Example layouts are flexible:

```text
D:\Tools\LarpHelper.exe
E:\LarpCity\Larp\
F:\Games\My Game\
```

The FULL runtime must retain its original structure, including `configure.cmd`, `series-s.cmd`, `series-x.cmd`, `options.ini`, `bin\larp.exe`, `bin\shader-replace`, `bin\dlss`, `bin\fsr`, and `bin\D3D12`.

## Use

1. Start `LarpHelper.exe` normally, **not as administrator**.
2. Choose the Larp runtime and game folders independently. Selecting the runtime's parent folder is also supported.
3. Click **Check environment only** first. This reads the runtime, game files, hardware, and NVIDIA profile without changing configuration, requesting elevation, or launching the game.
4. On a multi-GPU system, the recommended discrete NVIDIA/AMD adapter is selected. After a check, another detected adapter can be selected and is retained on the next run. This choice is a recommendation, not proof of the adapter Windows will ultimately use.
5. Review the detected VRAM, runtime channel, launch plan, and system report. Then click **Configure & launch** and confirm the summary.
6. The helper backs up an existing `game-dir.txt`, writes the selected game path as UTF-8 without BOM, and reads it back for verification. It does not require moving either folder or opening `configure.cmd`.
7. Wait for first-time shader compilation to reach 100%. Do not clear the cache merely because compilation takes time.

### GPU recommendations

These are the official LarpCity v1.3.0 starting points, not guarantees for every machine.

| Dedicated VRAM | NVIDIA Shader Heap | AMD `nv-profile` | Launcher | Troubleshooting budget if needed |
|---|---:|---|---|---|
| 6 GB (tight) | 1024 MiB | Not applicable | Series S | 1500 |
| 8–10 GB | 1024 MiB | Not applicable | Series S | 2500 |
| 12 GB | 2048 MiB | Not applicable | Series S | 3000 only if Series X is deliberately used |
| 16 GB+ | 2048 MiB | Not applicable | Series X | Default |

- NVIDIA: the helper queries the current heap without elevation. If a change is needed, it runs the official `larp.exe nv-profile --mb 1024|2048` command and then queries it again. If the helper itself is not elevated, a separate UAC task performs the modification.
- AMD: `nv-profile` is never run. Use the matching AMD runtime package and the VRAM-appropriate launcher.
- Unsupported hardware is not hidden by forcing an environment switch. Intel Arc requires a separate official test path; integrated graphics and older GPUs without the required DXR / Shader Model features are not treated as supported substitutes.

Before hardware configuration, the helper runs the official read-only `inspect` command on `game_scarlett_master.exe`. A malformed-image result means Larp cannot parse that executable; the helper cannot repair it. Restore an original, unmodified executable for the supported game version from your own complete backup and inspect it again rather than downloading a replacement EXE or DLL.

The game starts through the original `series-s.cmd` or `series-x.cmd` with **administrator privileges**, as required for this helper's launch workflow. Windows will request UAC consent if the helper is not already elevated. The helper independently monitors the real `larp.exe` process: an open or paused command window alone is not reported as a running game, and a nonzero game exit code takes precedence over a misleading zero from the launcher. The helper does not modify PowerShell execution policy or create scheduled tasks.

## Error lookup and logs

Open **Error lookup** to enter a decimal code, hexadecimal code, crash offset such as `+0x3e42541`, or a log fragment. Most entries cite the official LarpCity **v1.3.0** documentation. PE parsing guidance cites the corresponding Larp source, and the console-interruption code cites Microsoft's NTSTATUS reference; sources are shown separately rather than presented as a live update service.

Covered exit codes:

- `-2005270523` / `0x887A0005`
- `-2005270522` / `0x887A0006`
- `-1073741819` / `0xC0000005`
- `-1073740791` / `0xC0000409`
- `78` / `0x4E`
- `-2147483645` / `0x80000003`
- `-1073741510` / `0xC000013A` (console interruption, not a specific GPU diagnosis)

Covered offsets include `3e42541`, `247af2d`, `2219650`, `2237178`, `2237320`, `1ce6e13`, `29defb1`, `4dcbc9d`, `2215c35`, and `23cf683`. A generic access violation or engine breakpoint is never treated as proof of a specific cause. The AMD compiler workaround applies only when the evidence names `amdxc64.dll`; the helper never deletes cache automatically.

**Analyze latest logs** reads the tail of `logs\play.log` and `data\7952987A\crashes.log` without modifying them and retains multiple verified clues from the same text. Recent read-only excerpts are shown when no entry explains the failure. **Create diagnostic ZIP** calls the official `zip-logs` command. Review the resulting archive for personal information before sharing it.

## Privacy and safety boundaries

- No automatic downloads, driver installation, runtime updates, or game-file installation.
- No automatic deletion of cache, `data`, settings, or saves.
- No game files or saves are uploaded by the helper.
- Language and selected paths are stored in `%LOCALAPPDATA%\LarpHelper\settings.json`.
- Activity logs from configuration runs are stored under `%LOCALAPPDATA%\LarpHelper\Logs`.
- External links are limited to HTTPS documentation URLs. The diagnostic archive is created locally by the official command and is shared only if the user chooses to share it.
- The EXE is unsigned, so Windows SmartScreen may warn. Review the source and build workflow before testing.

## Build on Windows

Players need only `LarpHelper.exe`. Developers can run:

```bat
Build-LarpHelper.cmd
```

The script uses the .NET Framework 4.x C# compiler included with 64-bit Windows, targets C# 5 / x64, and embeds the supplied icon and `asInvoker` manifest. It does not require Python, Node.js, a downloaded .NET SDK, or a separate player installer.

The GitHub Actions workflow compiles on Windows and then runs:

```powershell
Start-Process -FilePath .\LarpHelper.exe -ArgumentList '/self-test:selftest.json' -Wait -PassThru
```

The self-tests cover code conversion and aliases, unknown-code handling, bilingual resources, GPU recommendation rules, DXGI descriptor layout, path validation, isolated `game-dir.txt` backup/write verification, and a temporary simulated process that fails before its launcher closes and returns zero. They do **not** modify an NVIDIA driver profile or launch a game. Passing self-tests is not a substitute for real NVIDIA/AMD player testing. After a successful main-branch build, the workflow publishes a prerelease only when `VERSION` names a version whose Release does not yet exist; ordinary changes that do not advance `VERSION` leave the published assets unchanged.

## 简体中文

这是一个独立的 Windows 单文件配置与诊断工具，不是 LarpCity 官方项目，不包含运行包、游戏文件或存档。

### 当前版本的使用方式

1. 正常双击 `LarpHelper.exe`，不要对整个助手使用管理员权限。
2. 首次默认英文，在右上角可切换简体中文；语言与目录选择会被记住。
3. 分别选择 Larp 运行包和游戏目录。助手 EXE、`Larp\` 和游戏目录可以位于不同磁盘，不再要求三者同级。
4. 运行包与游戏目录必须为本机可见英文路径，支持空格，不支持中文、UNC 或网络路径。助手自身所在路径不受此限制。
5. 先点击“仅检查环境”。该模式会只读检查游戏主 EXE，但不修改配置、不申请管理员权限、不启动游戏。如果官方 `inspect` 无法解析主 EXE，请从自己的原始完整备份恢复受支持版本、未经修改的同名文件，再重新检查；不要下载来路不明的替换 EXE／DLL。
6. 核对显卡、显存、运行包通道和启动方案，再点击“开始配置并启动”。程序会先备份已有 `game-dir.txt`，写入并复读核实游戏目录。
7. NVIDIA 仅在需要修改 Shader Heap 时申请 UAC；AMD 不执行 `nv-profile`。Series S／X 以管理员权限启动，助手未提权时 Windows 会请求授权。助手独立监控真实 `larp.exe`，不会仅凭命令窗口打开就误报游戏正在运行。
8. 首次启动请等待着色器编译达到 100%，不要把耗时编译直接当作闪退或死机。

### 显卡与故障诊断

程序使用 DXGI 的 64 位独立显存数值，不使用不可靠的 WMI 回退值猜测配置。NVIDIA 的 8–10 GB 通常使用 1024 MiB Shader Heap，12 GB 及以上通常使用 2048 MiB；AMD 需要匹配的 AMD FULL 包。Series S／X 按官方显存分档推荐，不保证每台电脑都不需要进一步排查。

“错误码查询”支持十进制、十六进制、崩溃偏移和日志片段，并提供中英双语处理建议及官方来源。未知代码不会猜测原因；通用访问冲突不会自动套用 AMD 修复，程序也不会自动清缓存、删除设置或修改存档。

“分析最新日志”只读取官方日志；“打包诊断日志”调用官方 `zip-logs`。分享日志包前请检查个人信息。

### 当前验证范围

当前版本为 v0.2.0 测试版。Windows 构建流程会先编译 EXE 并完成离线自检，再创建测试发布；NVIDIA／AMD 玩家实机测试仍然必要，程序暂未签名。主分支构建成功后，只有 `VERSION` 指定了一个尚未发布的新版本时才会创建 Release；未推进版本号的普通修改不会改变已发布文件。

反馈时请注明 Windows 版本、显卡型号与显存、驱动版本、LarpCity 版本、所选启动器、停止的步骤、退出代码及 `+0x…` 偏移。必要时附官方日志包，但请先检查并遮盖个人信息。
