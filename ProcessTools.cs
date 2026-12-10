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

        public static async Task<int> RunLauncherAsync(string launcher, string workingDirectory)
        {
            ProcessStartInfo info = new ProcessStartInfo();
            info.FileName = Environment.GetEnvironmentVariable("ComSpec") ?? "cmd.exe";
            info.Arguments = string.Format("/d /c \"\"{0}\"\"", launcher);
            info.WorkingDirectory = workingDirectory;
            info.UseShellExecute = true;
            using (Process process = Process.Start(info))
            {
                await Task.Run(new Action(process.WaitForExit)).ConfigureAwait(true);
                return process.ExitCode;
            }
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
