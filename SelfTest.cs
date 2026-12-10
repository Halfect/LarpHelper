using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace LarpHelper
{
    public sealed class SelfTestResult
    {
        public string Name { get; set; }
        public bool Passed { get; set; }
        public string Detail { get; set; }
    }

    internal static class SelfTest
    {
        public static int Run(string outputPath)
        {
            List<SelfTestResult> results = new List<SelfTestResult>();
            ExpectLookup(results, "decimal device removed", "-2005270523", "device-removed");
            ExpectLookup(results, "hex device removed", "0x887A0005", "device-removed");
            ExpectLookup(results, "decimal access violation", "-1073741819", "access-violation");
            ExpectLookup(results, "hex access violation", "0xC0000005", "access-violation");
            ExpectLookup(results, "hex intentional abort", "0xC0000409", "intentional-abort");
            ExpectLookup(results, "decimal no DXR", "78", "unsupported-gpu");
            ExpectLookup(results, "hex no DXR", "0x4E", "unsupported-gpu");
            ExpectLookup(results, "generic breakpoint", "-2147483645", "engine-breakpoint");
            ExpectLookup(results, "primary mount offset", "+0x2237178", "package-mount");
            ExpectLookup(results, "secondary mount offset", "+0x2237320", "package-mount");
            ExpectLookup(results, "texture offset without plus", "0x3e42541", "missing-texture-db");
            ExpectLookup(results, "offset inside log", "example.dll+0x29defb1", "corrupt-rpf");
            ExpectLookup(results, "WaterTarget log fragment", "WaterTarget: no host copy of the texture; stopping", "intentional-abort");
            ExpectLookup(results, "unknown code stays unknown", "-12345", null);
            Check(results, "signed hexadecimal formatting", ProcessTools.FormatExitCode(-2005270523) == "-2005270523 (0x887A0005)", ProcessTools.FormatExitCode(-2005270523));
            Check(results, "English is the default language", I18n.Current == "en", I18n.Current);
            I18n.SetLanguage("zh-CN");
            Check(results, "Simplified Chinese resources", I18n.T("check") == "仅检查环境", I18n.T("check"));
            I18n.SetLanguage("en");
            Check(results, "English resources restored", I18n.T("check") == "Check environment only", I18n.T("check"));
            Check(results, "GTX 10 series is rejected", HardwareScanner.UnsupportedReason(new GpuInfo { Name = "NVIDIA GeForce GTX 1080 Ti", Vendor = "NVIDIA", VendorId = 0x10DE }) != null, "GTX 1080 Ti");
            Check(results, "RTX is not rejected by the family heuristic", HardwareScanner.UnsupportedReason(new GpuInfo { Name = "NVIDIA GeForce RTX 3070", Vendor = "NVIDIA", VendorId = 0x10DE }) == null, "RTX 3070");
            Check(results, "RDNA 2 is not rejected by the family heuristic", HardwareScanner.UnsupportedReason(new GpuInfo { Name = "AMD Radeon RX 6600 XT", Vendor = "AMD", VendorId = 0x1002 }) == null, "RX 6600 XT");
            Check(results, "Below 6 GB is not given an automatic configuration", HardwareScanner.UnsupportedReason(new GpuInfo { Name = "AMD Radeon RX 6500 XT", Vendor = "AMD", VendorId = 0x1002, VramMB = 4096, VramReliable = true }) != null, "RX 6500 XT 4 GB");
            Check(results, "Intel is rejected for this Windows path", HardwareScanner.UnsupportedReason(new GpuInfo { Name = "Intel Arc A770", Vendor = "Intel", VendorId = 0x8086 }) != null, "Arc A770");
            ExpectLookup(results, "formatted no DXR exit", ProcessTools.FormatExitCode(78), "unsupported-gpu");
            ExpectLookup(results, "formatted signed exit", "exit: -2005270523 (0x887A0005)", "device-removed");
            ExpectLookup(results, "padded hexadecimal no DXR", "0x0000004E", "unsupported-gpu");
            ExpectLookup(results, "conflicting code pair stays unknown", "78 (0x887A0005)", null);
            IList<DiagnosticEntry> combined = DiagnosticsCatalog.AnalyzeText("unhandled exception 0x80000003 at example.dll+0x3e42541\r\n0x887A0005 device removed");
            bool textureFound = false;
            bool removalFound = false;
            bool breakpointFound = false;
            foreach (DiagnosticEntry entry in combined)
            {
                if (entry.Id == "missing-texture-db") textureFound = true;
                if (entry.Id == "device-removed") removalFound = true;
                if (entry.Id == "engine-breakpoint") breakpointFound = true;
            }
            Check(results, "combined log retains all verified clues", textureFound && removalFound && breakpointFound, combined.Count + " entries");
            GpuInfo nvidia8 = RecommendedGpu("NVIDIA", "NVIDIA GeForce RTX 3070", 8192);
            Check(results, "NVIDIA 8 GB recommendation", nvidia8.HeapMB == 1024 && nvidia8.Profile == "series-s" && nvidia8.StreamBudgetMB == 2500, nvidia8.DisplayName);
            GpuInfo nvidia12 = RecommendedGpu("NVIDIA", "NVIDIA GeForce RTX 4070", 12288);
            Check(results, "NVIDIA 12 GB recommendation", nvidia12.HeapMB == 2048 && nvidia12.Profile == "series-s" && nvidia12.StreamBudgetMB == 0, nvidia12.DisplayName);
            GpuInfo nvidia16 = RecommendedGpu("NVIDIA", "NVIDIA GeForce RTX 5080", 16384);
            Check(results, "NVIDIA 16 GB recommendation", nvidia16.HeapMB == 2048 && nvidia16.Profile == "series-x", nvidia16.DisplayName);
            GpuInfo amd12 = RecommendedGpu("AMD", "AMD Radeon RX 6700 XT", 12288);
            Check(results, "AMD skips NVIDIA profile", amd12.HeapMB == 0 && amd12.Profile == "series-s" && amd12.StreamBudgetMB == 2500, amd12.DisplayName);
            GpuInfo amd16 = RecommendedGpu("AMD", "AMD Radeon RX 9070 XT", 16384);
            Check(results, "AMD 16 GB recommendation", amd16.HeapMB == 0 && amd16.Profile == "series-x", amd16.DisplayName);
            string temporaryRoot = Path.Combine(Path.GetTempPath(), "LarpHelperSelfTest-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(temporaryRoot);
                string gameDirFile = Path.Combine(temporaryRoot, "game-dir.txt");
                File.WriteAllText(gameDirFile, "D:\\OldGame\n", Encoding.UTF8);
                string expectedGame = Path.Combine(Path.GetPathRoot(temporaryRoot), "Games", "SelfTest Game");
                ProcessTools.SaveGameDir(temporaryRoot, expectedGame);
                byte[] savedBytes = File.ReadAllBytes(gameDirFile);
                bool noBom = savedBytes.Length < 3 || savedBytes[0] != 0xEF || savedBytes[1] != 0xBB || savedBytes[2] != 0xBF;
                Check(results, "game directory is saved without BOM", noBom && ProcessTools.ReadGameDir(temporaryRoot) == expectedGame, expectedGame);
                Check(results, "existing game directory is backed up", File.Exists(gameDirFile + ".larphelper-backup"), gameDirFile + ".larphelper-backup");
                ProcessTools.AssertPortablePath(temporaryRoot, "test");
                Check(results, "local ASCII path accepted", true, temporaryRoot);
                bool rejected = false;
                try { ProcessTools.AssertPortablePath("C:\\Games\\游戏", "test"); }
                catch (InvalidOperationException) { rejected = true; }
                Check(results, "non-ASCII path rejected", rejected, "C:\\Games\\游戏");
            }
            catch (Exception ex)
            {
                Check(results, "isolated game directory and path tests", false, ex.GetType().Name + ": " + ex.Message);
            }
            finally
            {
                try { if (Directory.Exists(temporaryRoot)) Directory.Delete(temporaryRoot, true); } catch { }
            }
            try
            {
                List<GpuInfo> adapters = HardwareScanner.DetectGpus();
                bool namesValid = true;
                foreach (GpuInfo adapter in adapters) if (string.IsNullOrWhiteSpace(adapter.Name)) namesValid = false;
                Check(results, "DXGI enumeration and descriptor layout", adapters.Count > 0 && namesValid, adapters.Count + " adapter(s) detected");
            }
            catch (Exception ex)
            {
                Check(results, "DXGI enumeration and descriptor layout", false, ex.GetType().Name + ": " + ex.Message);
            }

            string fullPath = Path.GetFullPath(outputPath);
            string parent = Path.GetDirectoryName(fullPath);
            if (!Directory.Exists(parent)) Directory.CreateDirectory(parent);
            File.WriteAllText(fullPath, new JavaScriptSerializer().Serialize(results), new UTF8Encoding(false));
            foreach (SelfTestResult result in results) if (!result.Passed) return 1;
            return 0;
        }

        private static GpuInfo RecommendedGpu(string vendor, string name, int vramMB)
        {
            GpuInfo gpu = new GpuInfo { Vendor = vendor, Name = name, VramMB = vramMB, VramReliable = true };
            HardwareScanner.ApplyRecommendation(gpu);
            return gpu;
        }

        private static void ExpectLookup(List<SelfTestResult> results, string name, string query, string expectedId)
        {
            IList<DiagnosticEntry> matches = DiagnosticsCatalog.Lookup(query);
            string actual = matches.Count == 0 ? null : matches[0].Id;
            Check(results, name, actual == expectedId, query + " => " + (actual ?? "no match"));
        }

        private static void Check(List<SelfTestResult> results, string name, bool passed, string detail)
        {
            results.Add(new SelfTestResult { Name = name, Passed = passed, Detail = detail });
        }
    }
}
