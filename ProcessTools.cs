using System;
using System.Diagnostics;
using System.IO;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace LarpHelper
{
    public sealed class ProcessResult
    {
        public int ExitCode { get; set; }
        public string Output { get; set; }
    }

    internal static class ProcessTools
    {
        public static string NormalizeDirectory(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return null;
            string full = Path.GetFullPath(path.Trim().Trim('"'));
            if (full.Length > 3) full = full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            return full;
        }

        public static string ResolveLarpRoot(string selected)
        {
            string full = NormalizeDirectory(selected);
            if (string.IsNullOrEmpty(full)) return null;
            if (File.Exists(Path.Combine(full, "bin", "larp.exe"))) return full;
            string child = Path.Combine(full, "Larp");
            if (File.Exists(Path.Combine(child, "bin", "larp.exe"))) return child;
            return full;
        }

        public static string TryResolveLarpRoot(string selected)
        {
            try { return ResolveLarpRoot(selected); }
            catch { return null; }
        }

        public static void AssertPortablePath(string path, string displayName)
        {
            bool valid = !string.IsNullOrWhiteSpace(path);
            if (valid)
            {
                string full = NormalizeDirectory(path);
                valid = !Regex.IsMatch(full, "[^\\x20-\\x7E]")
                    && !full.StartsWith("\\\\", StringComparison.Ordinal)
                    && full.Length < 240
                    && Path.IsPathRooted(full);
                if (valid)
                {
                    DriveInfo drive = new DriveInfo(Path.GetPathRoot(full));
                    valid = drive.DriveType != DriveType.Network && drive.DriveType != DriveType.CDRom;
                }
            }
            if (!valid) throw new InvalidOperationException(I18n.F("badPath", displayName, path ?? ""));
        }

        public static string ReadGameDir(string larpRoot)
        {
            if (string.IsNullOrEmpty(larpRoot)) return null;
            string file = Path.Combine(larpRoot, "game-dir.txt");
            if (!File.Exists(file)) return null;
            string text = File.ReadAllText(file, Encoding.UTF8);
            if (string.IsNullOrWhiteSpace(text)) return null;
            string first = text.Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.None)[0];
            return NormalizeDirectory(first);
        }

        public static void SaveGameDir(string larpRoot, string gameDir)
        {
            string file = Path.Combine(larpRoot, "game-dir.txt");
            string desired = gameDir + "\r\n";
            if (File.Exists(file))
            {
                string existing = File.ReadAllText(file, Encoding.UTF8);
                if (string.Equals(existing, desired, StringComparison.Ordinal)) return;
                string backup = file + ".larphelper-backup";
                if (!File.Exists(backup)) File.Copy(file, backup, false);
            }
            string temporary = file + ".tmp";
            File.WriteAllText(temporary, desired, new UTF8Encoding(false));
            try
            {
                File.Copy(temporary, file, true);
            }
            finally
            {
                if (File.Exists(temporary)) File.Delete(temporary);
            }
            string verified = ReadGameDir(larpRoot);
            if (!string.Equals(verified, gameDir, StringComparison.OrdinalIgnoreCase))
                throw new IOException("game-dir.txt verification failed.");
        }

        public static bool IsAdministrator()
        {
            using (WindowsIdentity identity = WindowsIdentity.GetCurrent())
            {
                WindowsPrincipal principal = new WindowsPrincipal(identity);
                return principal.IsInRole(WindowsBuiltInRole.Administrator);
            }
        }

        public static async Task<ProcessResult> RunCaptureAsync(string fileName, string arguments, string workingDirectory)
        {
            ProcessStartInfo info = new ProcessStartInfo();
            info.FileName = fileName;
            info.Arguments = arguments;
            info.WorkingDirectory = workingDirectory;
            info.UseShellExecute = false;
            info.CreateNoWindow = true;
            info.RedirectStandardOutput = true;
            info.RedirectStandardError = true;
            info.StandardOutputEncoding = Encoding.UTF8;
            info.StandardErrorEncoding = Encoding.UTF8;
            using (Process process = Process.Start(info))
            {
                Task<string> stdout = process.StandardOutput.ReadToEndAsync();
                Task<string> stderr = process.StandardError.ReadToEndAsync();
                await Task.Run(new Action(process.WaitForExit)).ConfigureAwait(true);
                await Task.WhenAll(stdout, stderr).ConfigureAwait(true);
                return new ProcessResult { ExitCode = process.ExitCode, Output = (stdout.Result + Environment.NewLine + stderr.Result).Trim() };
            }
        }

        internal sealed class LaunchProgress
        {
            public bool LauncherOpen { get; set; }
            public bool GameStarted { get; set; }
            public bool GameRunning { get; set; }
            public bool GameExited { get; set; }
            public int? GameExitCode { get; set; }
        }

        internal sealed class LauncherResult
        {
            public int ExitCode { get; set; }
            public bool GameStarted { get; set; }
            public bool GameExited { get; set; }
            public int? GameExitCode { get; set; }
            public string GameExitCodeError { get; set; }
        }

        private static bool HasExited(Process process)
        {
            try { return process.HasExited; }
            catch (System.ComponentModel.Win32Exception) { return false; }
            catch (InvalidOperationException) { return false; }
        }

        [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint access, bool inheritHandle, int processId);

        [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetExitCodeProcess(IntPtr processHandle, out uint exitCode);

        [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true)]
        private static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);

        [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr handle);

        private static bool HasGameExited(IntPtr queryHandle)
        {
            uint result = WaitForSingleObject(queryHandle, 0);
            if (result == 0) return true;
            if (result == 0x102) return false;
            throw new System.ComponentModel.Win32Exception(System.Runtime.InteropServices.Marshal.GetLastWin32Error());
        }

        private static int? ReadExitCode(IntPtr queryHandle, out string error)
        {
            error = "";
            uint code;
            if (GetExitCodeProcess(queryHandle, out code)) return unchecked((int)code);
            error = new System.ComponentModel.Win32Exception(System.Runtime.InteropServices.Marshal.GetLastWin32Error()).Message;
            return null;
        }

        private static Process FindRunningProcess(string processName, out IntPtr queryHandle)
        {
            Process selected = null;
            queryHandle = IntPtr.Zero;
            Process[] candidates = Process.GetProcessesByName(processName);
            for (int i = 0; i < candidates.Length; i++)
            {
                Process candidate = candidates[i];
                try
                {
                    if (selected == null)
                    {
                        // Retain a limited query + synchronize handle while the process is alive.
                        // This works without requesting full control of an elevated game process.
                        IntPtr handle = OpenProcess(0x1000 | 0x00100000, false, candidate.Id);
                        if (handle != IntPtr.Zero)
                        {
                            selected = candidate;
                            queryHandle = handle;
                        }
                    }
                }
                catch (System.ComponentModel.Win32Exception) { }
                catch (InvalidOperationException) { }
                if (!object.ReferenceEquals(selected, candidate)) candidate.Dispose();
            }
            return selected;
        }

        private static void ReportLaunchProgress(Action<LaunchProgress> callback, bool launcherOpen,
            bool gameStarted, bool gameRunning, bool gameExited, int? gameExitCode)
        {
            if (callback == null) return;
            callback(new LaunchProgress
            {
                LauncherOpen = launcherOpen,
                GameStarted = gameStarted,
                GameRunning = gameRunning,
                GameExited = gameExited,
                GameExitCode = gameExitCode
            });
        }

        public static async Task<LauncherResult> RunLauncherAsync(string launcher, string workingDirectory,
            Action<LaunchProgress> progressChanged = null, bool requestElevation = true, string gameProcessName = "larp")
        {
            if (string.IsNullOrWhiteSpace(gameProcessName)) throw new ArgumentException("A game process name is required.", "gameProcessName");
            ProcessStartInfo info = new ProcessStartInfo();
            info.FileName = Environment.GetEnvironmentVariable("ComSpec") ?? "cmd.exe";
            info.Arguments = string.Format("/d /c \"\"{0}\"\"", launcher);
            info.WorkingDirectory = workingDirectory;
            info.UseShellExecute = requestElevation;
            info.Verb = requestElevation ? "runas" : string.Empty;
            info.CreateNoWindow = !requestElevation;
            Process launcherProcess;
            try { launcherProcess = Process.Start(info); }
            catch (System.ComponentModel.Win32Exception ex)
            {
                if (ex.NativeErrorCode == 1223) throw new InvalidOperationException(I18n.T("launchAdminCancelled"));
                throw;
            }
            if (launcherProcess == null) throw new InvalidOperationException("The launcher process could not be started.");

            using (launcherProcess)
            {
                Process gameProcess = null;
                IntPtr gameQueryHandle = IntPtr.Zero;
                bool gameStarted = false;
                bool gameExited = false;
                bool waitingReported = false;
                int? gameExitCode = null;
                string gameExitCodeError = "";
                int waitingPolls = 0;
                try
                {
                    // A paused CMD window can remain open after larp.exe has already failed.
                    // Monitor the real game process independently of that launcher window.
                    while (!HasExited(launcherProcess))
                    {
                        if (gameProcess == null)
                        {
                            gameProcess = FindRunningProcess(gameProcessName, out gameQueryHandle);
                            if (gameProcess != null)
                            {
                                gameStarted = true;
                                ReportLaunchProgress(progressChanged, true, true, true, false, null);
                            }
                            else if (!waitingReported && ++waitingPolls >= 10)
                            {
                                waitingReported = true;
                                ReportLaunchProgress(progressChanged, true, false, false, false, null);
                            }
                        }
                        else if (HasGameExited(gameQueryHandle))
                        {
                            gameExited = true;
                            gameExitCode = ReadExitCode(gameQueryHandle, out gameExitCodeError);
                            ReportLaunchProgress(progressChanged, !HasExited(launcherProcess), true, false, true, gameExitCode);
                            break;
                        }
                        if (!HasExited(launcherProcess)) await Task.Delay(200).ConfigureAwait(true);
                    }

                    if (gameProcess == null)
                    {
                        // A fast launcher may have returned between polls. Check once more for
                        // a still-running game before deciding that no game was observed.
                        gameProcess = FindRunningProcess(gameProcessName, out gameQueryHandle);
                        gameStarted = gameProcess != null;
                    }
                    if (gameProcess != null && !gameExited)
                    {
                        if (!HasGameExited(gameQueryHandle))
                            ReportLaunchProgress(progressChanged, !HasExited(launcherProcess), true, true, false, null);
                        uint waitResult = await Task.Run(() => WaitForSingleObject(gameQueryHandle, 0xFFFFFFFF)).ConfigureAwait(true);
                        if (waitResult != 0)
                            throw new System.ComponentModel.Win32Exception(System.Runtime.InteropServices.Marshal.GetLastWin32Error());
                        gameExited = true;
                        gameExitCode = ReadExitCode(gameQueryHandle, out gameExitCodeError);
                        ReportLaunchProgress(progressChanged, !HasExited(launcherProcess), true, false, true, gameExitCode);
                    }
                    await Task.Run(new Action(launcherProcess.WaitForExit)).ConfigureAwait(true);
                    return new LauncherResult
                    {
                        ExitCode = launcherProcess.ExitCode,
                        GameStarted = gameStarted,
                        GameExited = gameExited,
                        GameExitCode = gameExitCode,
                        GameExitCodeError = gameExitCodeError
                    };
                }
                finally
                {
                    if (gameProcess != null) gameProcess.Dispose();
                    if (gameQueryHandle != IntPtr.Zero) CloseHandle(gameQueryHandle);
                }
            }
        }

        public static int GetEffectiveExitCode(LauncherResult result)
        {
            if (result == null) return -1;
            if (result.GameExitCode.HasValue && result.GameExitCode.Value != 0) return result.GameExitCode.Value;
            return result.ExitCode;
        }

        public static bool IsLaunchSuccessful(LauncherResult result)
        {
            return result != null && result.ExitCode == 0 && result.GameStarted && result.GameExited
                && result.GameExitCode.HasValue && GetEffectiveExitCode(result) == 0;
        }

        public static string TailLines(string text, int maximumLines)
        {
            if (string.IsNullOrEmpty(text) || maximumLines <= 0) return "";
            string clean = Regex.Replace(text, "\x1B\\[[0-?]*[ -/]*[@-~]", "");
            string[] lines = clean.Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.None);
            int start = Math.Max(0, lines.Length - maximumLines);
            return string.Join(Environment.NewLine, lines, start, lines.Length - start).Trim();
        }

        public static int ParseNvHeap(ProcessResult result)
        {
            if (result == null || result.ExitCode != 0) return 0;
            if (result.Output.IndexOf("did not identify the same profile", StringComparison.OrdinalIgnoreCase) >= 0)
                throw new InvalidOperationException(result.Output);
            Match match = Regex.Match(result.Output, "shader heap\\s+(1024|2048)\\s+MiB", RegexOptions.IgnoreCase);
            return match.Success ? int.Parse(match.Groups[1].Value) : 0;
        }

        public static string FormatExitCode(int code)
        {
            return string.Format("{0} (0x{1:X8})", code, unchecked((uint)code));
        }

        public static string ReadTextTail(string path, int maximumBytes)
        {
            if (!File.Exists(path)) return "";
            using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                long offset = Math.Max(0, stream.Length - maximumBytes);
                stream.Seek(offset, SeekOrigin.Begin);
                byte[] bytes = new byte[stream.Length - offset];
                int read = 0;
                while (read < bytes.Length)
                {
                    int count = stream.Read(bytes, read, bytes.Length - read);
                    if (count == 0) break;
                    read += count;
                }
                return Encoding.UTF8.GetString(bytes, 0, read);
            }
        }

        public static void OpenUrl(string url)
        {
            Uri uri;
            if (!Uri.TryCreate(url, UriKind.Absolute, out uri) || uri.Scheme != Uri.UriSchemeHttps)
                throw new InvalidOperationException("Only verified HTTPS documentation links can be opened.");
            Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true });
        }

        public static void ShowError(Form owner, string message)
        {
            if (owner != null && !owner.IsDisposed)
                MessageBox.Show(owner, message, I18n.T("appName"), MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
