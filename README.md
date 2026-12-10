# LarpHelper v0.1.0 测试版

一个面向 Windows 10／11 x64 的原生 WinForms 图形界面工具，用于检查并配置 [LarpCity](https://github.com/larpcity/larp) 运行环境，然后启动游戏。

**这是第一版公开测试程序，不是 LarpCity 官方项目。当前重点是验证不同电脑上的编译、环境检测、配置和启动流程。**

## 功能

- 图形界面显示六个流程步骤、当前状态和操作日志；
- 检查全英文路径和固定同级目录结构；
- 检查 FULL 运行包、游戏 EXE、RPF 和纹理数据库；
- 检测 NVIDIA 显卡与显存，其他显卡可手动选择；
- 查询、修改并复查 NVIDIA Shader Heap；
- 请求一次管理员权限，并以管理员权限启动 Series S／X；
- 游戏异常退出时显示退出代码，并可打包诊断日志；
- “仅检查环境”模式不修改配置、不提权、不启动游戏。

## 下载与测试

从 Releases 下载由 GitHub Actions 在 Windows 环境构建的 `LarpHelper.exe`。程序没有数字签名，Windows SmartScreen 可能提示；测试前可以核对本仓库源码和构建工作流。

准备：

1. 64 位 Windows 10 或 Windows 11；
2. 对应显卡的 LarpCity **FULL** 运行包；
3. 自己合法持有并已解包的游戏文件；
4. 所有目录使用纯英文路径。

按下面的结构放置：

```text
D:\LarpGame\
├── LarpHelper.exe
├── Larp\
│   ├── configure.cmd
│   ├── series-s.cmd
│   ├── series-x.cmd
│   └── bin\
└── YourGameFolder\
    ├── game_scarlett_master.exe
    ├── common.rpf
    └── data\
```

测试步骤：

1. 双击 `LarpHelper.exe`；
2. 先点击“仅检查环境”，确认路径和文件检测情况；
3. 返回后点击“开始配置并启动”；
4. 未配置时，在官方 `configure.cmd` 窗口中选择游戏目录；
5. 确认推荐方案并允许 UAC；
6. 首次启动等待着色器编译到 100%。

**程序不包含 Larp 运行包、游戏文件或任何存档。不要把游戏文件提交到本仓库。**

## 本地构建

一般测试者不需要构建。需要自行构建时，在 Windows 10／11 x64 上双击：

```bat
Build-LarpHelper.cmd
```

构建脚本使用 .NET Framework 自带的 C# 编译器，并将图标和权限清单嵌入 EXE。构建成功后，玩家只需要 `LarpHelper.exe`。

## 反馈

提交 Issue 时请附上：

- Windows 版本；
- NVIDIA／AMD 显卡型号与显存；
- LarpCity 版本；
- 停在哪一个步骤；
- 界面显示的错误和退出代码；
- 必要时提供日志，但请先检查并遮盖个人路径等信息。

建议先测试“仅检查环境”，再测试正式配置和启动。不同硬件、驱动和 LarpCity 版本的结果可能不同。

## 安全边界

- 不自动下载或安装驱动、运行库、游戏文件；
- 不删除 `cache`、`data` 或存档；
- 不修改系统 PowerShell 执行策略；
- 只有必要的 NVIDIA 修改和游戏启动需要管理员权限；
- 图标由项目提供者提供。
