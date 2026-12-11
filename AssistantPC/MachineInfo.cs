using ArvordAI.Protocol;
using Microsoft.Win32;
using System.Reflection;

namespace ArvordAI
{
    /// <summary>What this computer is: its name, memory, graphics cards, free disk - what the server shows and suggests models by.</summary>
    internal static class MachineInfo
    {
        // Windows' class of display adapters: one subkey per adapter, with its name and its memory.
        private const string DisplayAdapters = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";
        private const double Gb = 1024d * 1024 * 1024;

        public static string AppVersion
        {
            get
            {
                var version = Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";
                var plus = version.IndexOf('+');
                return plus < 0 ? version : version[..plus];
            }
        }

        public static MachineHello Hello() =>
            new(AppVersion, Environment.MachineName, Round(GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / Gb), Gpus(), DiskFreeGb());

        public static double DiskFreeGb()
        {
            try
            {
                return Round(new DriveInfo(Path.GetPathRoot(Places.Data) ?? "C:\\").AvailableFreeSpace / Gb);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
            {
                return 0;
            }
        }

        /// <summary>The graphics cards (not Windows' basic or remote adapters), with their memory when Windows says it.</summary>
        public static List<MachineGpu> Gpus()
        {
            var gpus = new List<MachineGpu>();
            try
            {
                using var adapters = Registry.LocalMachine.OpenSubKey(DisplayAdapters);
                foreach (var name in adapters?.GetSubKeyNames() ?? [])
                {
                    if (!int.TryParse(name, out _))
                        continue; // "Properties" and the like
                    using var adapter = adapters!.OpenSubKey(name);
                    if (adapter?.GetValue("DriverDesc") is not string description
                        || description.Contains("Microsoft Basic", StringComparison.OrdinalIgnoreCase)
                        || description.Contains("Remote", StringComparison.OrdinalIgnoreCase)
                        || gpus.Any(g => g.Name == description))
                        continue;
                    gpus.Add(new MachineGpu(description, MemoryOf(adapter)));
                }
            }
            catch (Exception e) when (e is System.Security.SecurityException or UnauthorizedAccessException or IOException)
            {
                Log.Write($"The graphics cards could not be read: {e.Message}");
            }
            return gpus;
        }

        public static bool HasAmdGraphics() =>
            Gpus().Any(g => g.Name.Contains("AMD", StringComparison.OrdinalIgnoreCase) || g.Name.Contains("Radeon", StringComparison.OrdinalIgnoreCase));

        // The adapter's memory: the 64-bit value newer drivers write, else the older 32-bit one (which stops at 4 GB).
        private static double? MemoryOf(RegistryKey adapter)
        {
            var value = adapter.GetValue("HardwareInformation.qwMemorySize") ?? adapter.GetValue("HardwareInformation.MemorySize");
            long bytes = value switch
            {
                long l => l,
                int i => (uint)i,
                byte[] b when b.Length >= 8 => BitConverter.ToInt64(b, 0),
                byte[] b when b.Length >= 4 => BitConverter.ToUInt32(b, 0),
                _ => 0
            };
            return bytes > 0 ? Round(bytes / Gb) : null;
        }

        private static double Round(double value) => Math.Round(value, 1);
    }
}
