using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

[assembly: AssemblyTitle("LarpHelper")]
[assembly: AssemblyDescription("Independent LarpCity runtime configuration and diagnostics helper")]
[assembly: AssemblyProduct("LarpHelper")]
[assembly: AssemblyVersion("0.2.0.0")]
[assembly: AssemblyFileVersion("0.2.0.0")]
[assembly: AssemblyInformationalVersion("0.2.0")]

namespace LarpHelper
{
    public sealed class AdminState
    {
        public string LarpRoot { get; set; }
        public int HeapMB { get; set; }
        public string Language { get; set; }
    }

    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            string adminArgument = args.FirstOrDefault(a => a.StartsWith("/nv-admin:", StringComparison.OrdinalIgnoreCase));
            if (adminArgument != null)
            {
                try
                {
                    string json = Encoding.UTF8.GetString(Convert.FromBase64String(adminArgument.Substring(10)));
                    AdminState state = new JavaScriptSerializer().Deserialize<AdminState>(json);
                    I18n.SetLanguage(state.Language);
                    return AdminTask.Run(state);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(I18n.F("adminChildBadState") + "\r\n" + ex.Message, I18n.T("appName"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return 2;
                }
            }

            string selfTestArgument = args.FirstOrDefault(a => a.StartsWith("/self-test:", StringComparison.OrdinalIgnoreCase));
            if (selfTestArgument != null) return SelfTest.Run(selfTestArgument.Substring(11));

            UserSettings settings = SettingsStore.Load();
            I18n.SetLanguage(settings.Language);
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string mutexName;
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(baseDir.ToUpperInvariant()));
                mutexName = "Local\\LarpHelper_" + BitConverter.ToString(hash, 0, 8).Replace("-", "");
            }

            using (Mutex mutex = new Mutex(false, mutexName))
            {
                bool acquired = false;
                try
                {
                    try { acquired = mutex.WaitOne(0); }
                    catch (AbandonedMutexException) { acquired = true; }
                    if (!acquired)
                    {
                        MessageBox.Show(I18n.T("alreadyRunning"), I18n.T("appName"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                        return 0;
                    }
                    Application.Run(new MainForm(args, settings));
                    return 0;
                }
                finally
                {
                    if (acquired) mutex.ReleaseMutex();
                }
            }
        }
    }

    internal static class AdminTask
    {
        public static int Run(AdminState state)
        {
            try
            {
                if (state == null || (state.HeapMB != 1024 && state.HeapMB != 2048) || string.IsNullOrWhiteSpace(state.LarpRoot))
                    throw new InvalidOperationException(I18n.T("adminChildBadState"));
                string root = ProcessTools.NormalizeDirectory(state.LarpRoot);
                ProcessTools.AssertPortablePath(root, "Larp runtime");
                string exe = Path.Combine(root, "bin", "larp.exe");
                if (!File.Exists(exe)) throw new FileNotFoundException("bin\\larp.exe was not found.", exe);

                ProcessResult changed = ProcessTools.RunCaptureAsync(exe, "--lang en nv-profile --mb " + state.HeapMB, root).GetAwaiter().GetResult();
                if (changed.ExitCode != 0)
                    throw new InvalidOperationException(ProcessTools.FormatExitCode(changed.ExitCode) + "\r\n" + changed.Output);
                ProcessResult queried = ProcessTools.RunCaptureAsync(exe, "--lang en nv-profile", root).GetAwaiter().GetResult();
                int actual = ProcessTools.ParseNvHeap(queried);
                if (actual != state.HeapMB)
                    throw new InvalidOperationException(I18n.F("nvMismatch", state.HeapMB, actual));
                return 0;
            }
            catch (Exception ex)
            {
                MessageBox.Show(I18n.F("adminChildError", ex.Message), I18n.T("appName"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
        }
    }
}
