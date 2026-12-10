using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace LarpHelper
{
    public sealed class GpuInfo
    {
        public string Name { get; set; }
        public string Vendor { get; set; }
        public uint VendorId { get; set; }
        public uint DeviceId { get; set; }
        public long VramMB { get; set; }
        public string DriverVersion { get; set; }
        public bool VramReliable { get; set; }
        public bool IsIntegrated { get; set; }
        public bool IsSoftware { get; set; }
        public int HeapMB { get; set; }
        public string Profile { get; set; }
        public int StreamBudgetMB { get; set; }

        public string DisplayName
        {
            get
            {
                string vendor = string.IsNullOrEmpty(Vendor) ? "Unknown" : Vendor;
                return string.Format("{0} | {1} | {2} MiB{3}", Name, vendor, VramMB, IsIntegrated ? " | integrated" : "");
            }
        }

        public override string ToString() { return DisplayName; }
    }

    public sealed class RuntimePackageInfo
    {
        public string Channel { get; set; }
        public string Version { get; set; }
        public string Source { get; set; }
        public string Sha256 { get; set; }

        public string DisplayName
        {
            get { return string.Format("{0} | {1} | {2}", Channel ?? "Unknown", Version ?? "Unknown", Source ?? "Unverified"); }
        }
    }

    public sealed class SystemReport
    {
        public string Windows { get; set; }
        public string Cpu { get; set; }
        public long RamMB { get; set; }
        public long CommitLimitMB { get; set; }
        public long PagefileMB { get; set; }
        public bool AutomaticPagefile { get; set; }
        public double LarpFreeGB { get; set; }
        public double GameFreeGB { get; set; }

        public string Summary
        {
            get
            {
                return string.Format("{0} | RAM {1:0.#} GB | commit {2:0.#} GB | Larp drive free {3:0.#} GB",
                    Windows ?? "Windows", RamMB / 1024.0, CommitLimitMB / 1024.0, LarpFreeGB);
            }
        }
    }

    internal static class HardwareScanner
    {
        private const uint DxgiErrorNotFound = 0x887A0002;

        [StructLayout(LayoutKind.Sequential)]
        private struct Luid
        {
            public uint LowPart;
            public int HighPart;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DxgiAdapterDesc1
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string Description;
            public uint VendorId;
            public uint DeviceId;
            public uint SubSysId;
            public uint Revision;
            public UIntPtr DedicatedVideoMemory;
            public UIntPtr DedicatedSystemMemory;
            public UIntPtr SharedSystemMemory;
            public Luid AdapterLuid;
            public uint Flags;
        }

        [ComImport]
        [Guid("29038f61-3839-4626-91fd-086879011a05")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IDXGIAdapter1
        {
            void SetPrivateData(ref Guid name, uint dataSize, IntPtr data);
            void SetPrivateDataInterface(ref Guid name, IntPtr unknown);
            void GetPrivateData(ref Guid name, ref uint dataSize, IntPtr data);
            void GetParent(ref Guid riid, out IntPtr parent);
            void EnumOutputs(uint output, out IntPtr adapterOutput);
            void GetDesc(IntPtr description);
            void CheckInterfaceSupport(ref Guid interfaceName, out long userModeDriverVersion);
            [PreserveSig]
            int GetDesc1(out DxgiAdapterDesc1 description);
        }

        [ComImport]
        [Guid("7b7166ec-21c7-44ae-b21a-c9ae321ae369")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IDXGIFactory1
        {
            void SetPrivateData(ref Guid name, uint dataSize, IntPtr data);
            void SetPrivateDataInterface(ref Guid name, IntPtr unknown);
            void GetPrivateData(ref Guid name, ref uint dataSize, IntPtr data);
            void GetParent(ref Guid riid, out IntPtr parent);
            void EnumAdapters(uint adapter, out IntPtr adapterOutput);
            void MakeWindowAssociation(IntPtr windowHandle, uint flags);
            void GetWindowAssociation(out IntPtr windowHandle);
            void CreateSwapChain(IntPtr device, IntPtr description, out IntPtr swapChain);
            void CreateSoftwareAdapter(IntPtr module, out IntPtr adapter);
            [PreserveSig]
            int EnumAdapters1(uint adapter, out IDXGIAdapter1 adapterOutput);
        }

        [DllImport("dxgi.dll", PreserveSig = true)]
        private static extern int CreateDXGIFactory1(ref Guid riid, out IDXGIFactory1 factory);

        public static List<GpuInfo> DetectGpus()
        {
            List<GpuInfo> result = new List<GpuInfo>();
            Exception dxgiFailure = null;
            try { result.AddRange(EnumerateDxgi()); }
            catch (Exception ex) { dxgiFailure = ex; }
            AddWmiDetails(result);
            if (result.Count == 0) result.AddRange(WmiFallback());
            foreach (GpuInfo gpu in result) ApplyRecommendation(gpu);
            if (result.Count == 0 && dxgiFailure != null)
                throw new InvalidOperationException(I18n.T("noGpu"), dxgiFailure);
            return result;
        }

        private static IEnumerable<GpuInfo> EnumerateDxgi()
        {
            List<GpuInfo> result = new List<GpuInfo>();
            Guid factoryGuid = new Guid("7b7166ec-21c7-44ae-b21a-c9ae321ae369");
            IDXGIFactory1 factory = null;
            int created = CreateDXGIFactory1(ref factoryGuid, out factory);
            if (created < 0 || factory == null) throw new InvalidOperationException("CreateDXGIFactory1 HRESULT 0x" + created.ToString("X8"));
            try
            {
                for (uint index = 0; index < 64; index++)
                {
                    IDXGIAdapter1 adapter = null;
                    int enumerated = factory.EnumAdapters1(index, out adapter);
                    if (enumerated == unchecked((int)DxgiErrorNotFound)) break;
                    if (enumerated < 0 || adapter == null) break;
                    try
                    {
                        DxgiAdapterDesc1 description;
                        int queried = adapter.GetDesc1(out description);
                        if (queried < 0) continue;
                        ulong bytes = description.DedicatedVideoMemory.ToUInt64();
                        string name = description.Description ?? "Unknown GPU";
                        bool software = (description.Flags & 2U) != 0 || name.IndexOf("Basic Render", StringComparison.OrdinalIgnoreCase) >= 0;
                        result.Add(new GpuInfo
                        {
                            Name = name.Trim(),
                            VendorId = description.VendorId,
                            DeviceId = description.DeviceId,
                            Vendor = VendorName(description.VendorId, name),
                            VramMB = bytes > long.MaxValue ? long.MaxValue : (long)(bytes / 1048576UL),
                            VramReliable = true,
                            IsSoftware = software,
                            IsIntegrated = DetectIntegrated(description.VendorId, name),
                            DriverVersion = "Unknown"
                        });
                    }
                    finally
                    {
                        if (adapter != null) Marshal.ReleaseComObject(adapter);
                    }
                }
            }
            finally
            {
                Marshal.ReleaseComObject(factory);
            }
            return result;
        }

        private static string VendorName(uint vendorId, string name)
        {
            if (vendorId == 0x10DE || name.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) >= 0) return "NVIDIA";
            if (vendorId == 0x1002 || name.IndexOf("AMD", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("Radeon", StringComparison.OrdinalIgnoreCase) >= 0) return "AMD";
            if (vendorId == 0x8086 || name.IndexOf("Intel", StringComparison.OrdinalIgnoreCase) >= 0) return "Intel";
            if (vendorId == 0x1414 || name.IndexOf("Microsoft", StringComparison.OrdinalIgnoreCase) >= 0) return "Microsoft";
            return "Unknown";
        }

        private static bool DetectIntegrated(uint vendorId, string name)
        {
            if (vendorId == 0x8086) return true;
            if (vendorId == 0x1002 && name.IndexOf("RX", StringComparison.OrdinalIgnoreCase) < 0
                && Regex.IsMatch(name, "Radeon.*Graphics", RegexOptions.IgnoreCase)) return true;
            return false;
        }

        private static void AddWmiDetails(List<GpuInfo> gpus)
        {
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher("SELECT Name, DriverVersion FROM Win32_VideoController"))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementObject item in results)
                    {
                        string name = Convert.ToString(item["Name"]);
                        string driver = Convert.ToString(item["DriverVersion"]);
                        GpuInfo match = gpus.FirstOrDefault(g => string.Equals(g.Name, name, StringComparison.OrdinalIgnoreCase));
                        if (match != null && !string.IsNullOrWhiteSpace(driver)) match.DriverVersion = driver;
                    }
                }
            }
            catch { }
        }

        private static IEnumerable<GpuInfo> WmiFallback()
        {
            List<GpuInfo> result = new List<GpuInfo>();
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher("SELECT Name, AdapterRAM, DriverVersion FROM Win32_VideoController"))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementObject item in results)
                    {
                        string name = Convert.ToString(item["Name"]);
                        ulong bytes = item["AdapterRAM"] == null ? 0UL : Convert.ToUInt64(item["AdapterRAM"]);
                        result.Add(new GpuInfo
                        {
                            Name = name,
                            Vendor = VendorName(0, name ?? ""),
                            VramMB = (long)(bytes / 1048576UL),
                            VramReliable = false,
                            IsIntegrated = Regex.IsMatch(name ?? "", "Intel|Radeon.*Graphics", RegexOptions.IgnoreCase) && (name ?? "").IndexOf("RX", StringComparison.OrdinalIgnoreCase) < 0,
                            IsSoftware = (name ?? "").IndexOf("Basic", StringComparison.OrdinalIgnoreCase) >= 0,
                            DriverVersion = Convert.ToString(item["DriverVersion"])
                        });
                    }
                }
            }
            catch { }
            return result;
        }

        internal static void ApplyRecommendation(GpuInfo gpu)
        {
            gpu.Profile = gpu.VramMB >= 16384 ? "series-x" : "series-s";
            gpu.HeapMB = gpu.Vendor == "NVIDIA" ? (gpu.VramMB >= 12288 ? 2048 : 1024) : 0;
            if (gpu.VramMB <= 6144) gpu.StreamBudgetMB = 1500;
            else if (gpu.VramMB <= 10240) gpu.StreamBudgetMB = 2500;
            else if (gpu.VramMB <= 12288 && gpu.Profile == "series-x") gpu.StreamBudgetMB = 3000;
            else gpu.StreamBudgetMB = 0;
        }

        public static GpuInfo SelectDefault(IEnumerable<GpuInfo> source)
        {
            List<GpuInfo> gpus = source.ToList();
            GpuInfo selected = gpus.Where(g => !g.IsSoftware && !g.IsIntegrated && (g.Vendor == "NVIDIA" || g.Vendor == "AMD"))
                .OrderByDescending(g => g.VramMB).FirstOrDefault();
            return selected ?? gpus.Where(g => !g.IsSoftware).OrderByDescending(g => g.VramMB).FirstOrDefault() ?? gpus.FirstOrDefault();
        }

        public static string UnsupportedReason(GpuInfo gpu)
        {
            if (gpu == null) return I18n.T("noGpu");
            if (gpu.IsSoftware || gpu.Vendor == "Intel" || gpu.Vendor == "Microsoft" || gpu.Vendor == "Unknown" || gpu.IsIntegrated)
                return I18n.F("unsupportedVendor", gpu.Name);
            if (gpu.VramReliable && gpu.VramMB < 6144)
                return I18n.F("lowVram", (gpu.VramMB / 1024.0).ToString("0.#"));
            if (gpu.Vendor == "NVIDIA" && Regex.IsMatch(gpu.Name, "GTX\\s*(9\\d{2}|10\\d{2}|16\\d{2})\\b", RegexOptions.IgnoreCase))
                return I18n.F("unsupportedDxr", gpu.Name);
            if (gpu.Vendor == "AMD" && (Regex.IsMatch(gpu.Name, "RX\\s*5\\d{3}\\b", RegexOptions.IgnoreCase)
                || Regex.IsMatch(gpu.Name, "RX\\s*[2-5]\\d{2}\\b|Vega", RegexOptions.IgnoreCase)))
                return I18n.F("unsupportedDxr", gpu.Name);
            return null;
        }

        public static RuntimePackageInfo InspectPackage(string larpRoot)
        {
            RuntimePackageInfo info = new RuntimePackageInfo { Channel = "Unknown", Version = "Unknown", Source = "Unverified" };
            string buildPath = Path.Combine(larpRoot, "BUILD.txt");
            string build = File.Exists(buildPath) ? File.ReadAllText(buildPath, Encoding.UTF8) : "";
            Match version = Regex.Match(build, "v?\\d+\\.\\d+\\.\\d+(?:-[A-Za-z0-9.]+)?", RegexOptions.IgnoreCase);
            if (version.Success) info.Version = version.Value;
            if (Regex.IsMatch(build, "v\\d+\\.\\d+\\.\\d+-amd|AMD build|windows-amd", RegexOptions.IgnoreCase))
            {
                info.Channel = "AMD";
                info.Source = "BUILD.txt";
            }
            else if (Regex.IsMatch(build, "NVIDIA build|windows-nvidia|windows-FULL", RegexOptions.IgnoreCase))
            {
                info.Channel = "NVIDIA";
                info.Source = "BUILD.txt";
            }

            string exe = Path.Combine(larpRoot, "bin", "larp.exe");
            using (SHA256 sha = SHA256.Create())
            using (FileStream stream = new FileStream(exe, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                info.Sha256 = BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
            }
            if (info.Sha256 == "486050ec3b81a4688138f298db549116249ffe67e558eeb55b51638903c4115c")
            {
                info.Channel = "NVIDIA";
                info.Version = "v1.3.0";
                info.Source = "SHA-256 verified";
            }
            else if (info.Sha256 == "31dc46a7a7c46732b7b8bca0a7e2efe91008fc9c763eca566b15e85564d41e4b")
            {
                info.Channel = "AMD";
                info.Version = "v1.3.0";
                info.Source = "SHA-256 verified";
            }
            return info;
        }

        public static SystemReport GetSystemReport(string larpRoot, string gameDir)
        {
            SystemReport report = new SystemReport { Windows = "Windows", Cpu = "Unknown", LarpFreeGB = -1, GameFreeGB = -1 };
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher("SELECT Caption, Version, TotalVirtualMemorySize FROM Win32_OperatingSystem"))
                using (ManagementObjectCollection results = searcher.Get())
                    foreach (ManagementObject item in results)
                    {
                        report.Windows = Convert.ToString(item["Caption"]) + " (" + Convert.ToString(item["Version"]) + ")";
                        report.CommitLimitMB = Convert.ToInt64(item["TotalVirtualMemorySize"]) / 1024;
                    }
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher("SELECT Name FROM Win32_Processor"))
                using (ManagementObjectCollection results = searcher.Get())
                    foreach (ManagementObject item in results) report.Cpu = Convert.ToString(item["Name"]);
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher("SELECT TotalPhysicalMemory, AutomaticManagedPagefile FROM Win32_ComputerSystem"))
                using (ManagementObjectCollection results = searcher.Get())
                    foreach (ManagementObject item in results)
                    {
                        report.RamMB = Convert.ToInt64(item["TotalPhysicalMemory"]) / 1048576;
                        report.AutomaticPagefile = item["AutomaticManagedPagefile"] != null && Convert.ToBoolean(item["AutomaticManagedPagefile"]);
                    }
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher("SELECT AllocatedBaseSize FROM Win32_PageFileUsage"))
                using (ManagementObjectCollection results = searcher.Get())
                    foreach (ManagementObject item in results) report.PagefileMB += Convert.ToInt64(item["AllocatedBaseSize"]);
            }
            catch { }
            try { report.LarpFreeGB = Math.Round(new DriveInfo(Path.GetPathRoot(larpRoot)).AvailableFreeSpace / 1073741824.0, 1); } catch { }
            try { report.GameFreeGB = Math.Round(new DriveInfo(Path.GetPathRoot(gameDir)).AvailableFreeSpace / 1073741824.0, 1); } catch { }
            return report;
        }
    }
}
