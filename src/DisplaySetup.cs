using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace DesktopLayouts
{
    internal sealed class DisplaySetup
    {
        public int Count { get { return Names.Length; } }
        public string Signature { get; private set; }
        public string Key { get; private set; }
        public string[] Names { get; private set; }
        public Rectangle Bounds { get; private set; }

        public static DisplaySetup Read()
        {
            var screens = new List<ScreenInfo>();
            MonitorCallback callback = delegate(IntPtr monitor, IntPtr dc, IntPtr rect, IntPtr data)
            {
                var info = new MonitorInfo { Size = Marshal.SizeOf(typeof(MonitorInfo)) };
                int scale;
                if (!GetMonitorInfo(monitor, ref info) || GetScaleFactorForMonitor(monitor, out scale) < 0)
                    return false;

                string id;
                string name;
                ReadMonitorIdentity(info.DeviceName, out id, out name);
                screens.Add(new ScreenInfo
                {
                    Geometry = string.Format(CultureInfo.InvariantCulture, "{0},{1},{2},{3}/{4},{5},{6},{7}/{8}/{9}",
                        info.Bounds.Left, info.Bounds.Top, info.Bounds.Right, info.Bounds.Bottom,
                        info.WorkArea.Left, info.WorkArea.Top, info.WorkArea.Right, info.WorkArea.Bottom, info.Flags, scale),
                    Bounds = Rectangle.FromLTRB(info.Bounds.Left, info.Bounds.Top, info.Bounds.Right, info.Bounds.Bottom),
                    Id = id,
                    Name = name ?? ""
                });
                return true;
            };
            if (!EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, callback, IntPtr.Zero) || screens.Count == 0)
                throw new InvalidOperationException(Localization.Text("无法读取当前显示器配置。请在 Windows 桌面会话里运行。", "Could not read the displays. Run the app in a Windows desktop session."));

            var sorted = screens.OrderBy(screen => screen.Geometry, StringComparer.Ordinal).ToArray();
            return new DisplaySetup
            {
                Signature = string.Join(";", sorted.Select(screen => screen.Geometry)),
                Key = ConfigurationKey(sorted),
                Names = sorted.Select(screen => screen.Name).ToArray(),
                Bounds = sorted.Select(screen => screen.Bounds).Aggregate(Rectangle.Union)
            };
        }

        public void VerifyUnchanged()
        {
            DisplaySetup current = Read();
            if (current.Signature != Signature || current.Key != Key)
                throw new InvalidOperationException(Localization.Text("显示器设置正在变化。等画面稳定后再试。", "The display configuration is changing. Wait for it to settle and try again."));
        }

        private static string ConfigurationKey(ScreenInfo[] screens)
        {
            if (screens.Any(screen => string.IsNullOrEmpty(screen.Id))
                || screens.Select(screen => screen.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count() != screens.Length)
                return null;

            // Pair each monitor ID with its geometry, even when two monitors use the same resolution.
            string identity = string.Join("\n", screens.Select(screen => screen.Id.ToUpperInvariant() + "\t" + screen.Geometry));
            using (var sha = SHA256.Create())
                return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(identity)));
        }

        private static void ReadMonitorIdentity(string source, out string id, out string name)
        {
            const uint ActiveMonitor = 1;
            const uint GetDeviceInterfaceName = 1;
            id = null;
            name = null;
            for (uint index = 0; ; index++)
            {
                var monitor = new DisplayDevice { Size = Marshal.SizeOf(typeof(DisplayDevice)) };
                if (!EnumDisplayDevices(source, index, ref monitor, GetDeviceInterfaceName))
                    return;
                if ((monitor.Flags & ActiveMonitor) == 0)
                    continue;

                if (name != null)
                {
                    // Multiple active targets on one desktop surface means mirrored output.
                    id = null;
                    return;
                }
                id = monitor.Id;
                name = monitor.Name ?? "";
            }
        }

        private sealed class ScreenInfo
        {
            public Rectangle Bounds;
            public string Geometry;
            public string Id;
            public string Name;
        }

        private delegate bool MonitorCallback(IntPtr monitor, IntPtr dc, IntPtr rect, IntPtr data);

        [StructLayout(LayoutKind.Sequential)]
        private struct Rect
        {
            public int Left, Top, Right, Bottom;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct MonitorInfo
        {
            public int Size;
            public Rect Bounds, WorkArea;
            public uint Flags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DisplayDevice
        {
            public int Size;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Name;
            public uint Flags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Id;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Key;
        }

        [DllImport("user32.dll")]
        private static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonitorCallback callback, IntPtr data);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool EnumDisplayDevices(string device, uint index, ref DisplayDevice display, uint flags);

        [DllImport("shcore.dll")]
        private static extern int GetScaleFactorForMonitor(IntPtr monitor, out int scale);
    }

    internal sealed class DisplayTransitions
    {
        private string active;
        private string candidate;
        private int consecutive;

        public void UseCurrent(string key)
        {
            active = key;
            ForgetCandidate();
        }

        public void ForgetCandidate()
        {
            candidate = null;
            consecutive = 0;
        }

        public bool Observe(string key)
        {
            if (key == null || key == active)
            {
                ForgetCandidate();
                return false;
            }
            if (key != candidate)
            {
                candidate = key;
                consecutive = 0;
            }
            if (++consecutive < 4)
                return false;

            bool changed = active != null;
            UseCurrent(key);
            return changed;
        }
    }
}
