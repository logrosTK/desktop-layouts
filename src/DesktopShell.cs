using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace DesktopLayouts
{
    internal sealed class DesktopShell : IDisposable
    {
        private const uint AllViewItems = 2;
        private const uint PositionItem = 0x80;
        private const uint DesktopAbsoluteParsingName = 0x80028000;
        private readonly List<object> comObjects = new List<object>();
        private readonly List<DesktopIcon> icons = new List<DesktopIcon>();
        private IFolderView view;
        private object shellView;

        public static DesktopShell Open()
        {
            var desktop = new DesktopShell();
            try
            {
                desktop.Connect();
                desktop.ReadIcons();
                return desktop;
            }
            catch
            {
                desktop.Dispose();
                throw;
            }
        }

        public List<IconPosition> Capture(bool includePreview)
        {
            return icons.Select(icon => new IconPosition
            {
                Identity = icon.Identity,
                X = icon.Position.X,
                Y = icon.Position.Y,
                DisplayName = includePreview ? ReadName(icon.Pidl, 0) : null,
                PreviewImage = includePreview ? ReadIconImage(icon.Pidl) : null
            }).ToList();
        }

        public Point GetPreviewOrigin(Rectangle virtualBounds)
        {
            IntPtr window;
            if (NativeMethods.IUnknown_GetWindow(shellView, out window) != 0 || window == IntPtr.Zero)
                return virtualBounds.Location;

            // Shell icon positions are relative to the desktop view. Its origin can
            // differ from the primary monitor's origin on an extended desktop.
            IntPtr listView = NativeMethods.FindWindowEx(window, IntPtr.Zero, "SysListView32", null);
            var origin = new IconPoint();
            if (!NativeMethods.ClientToScreen(listView == IntPtr.Zero ? window : listView, ref origin))
                return virtualBounds.Location;

            return new Point(origin.X, origin.Y);
        }

        public IconPoint GetSpacing()
        {
            IconPoint spacing;
            int result = view.GetSpacing(out spacing);
            Marshal.ThrowExceptionForHR(result);
            return spacing;
        }

        public string Restore(Layout layout, DisplaySetup displays)
        {
            int autoArrange = view.GetAutoArrange();
            Marshal.ThrowExceptionForHR(autoArrange);
            if (autoArrange == 0)
                throw new InvalidOperationException(Localization.Text("请先在桌面右键 → 查看，取消勾选「自动排列图标」。", "Right-click the desktop, open View and turn off Auto arrange icons."));

            IconPoint spacing = GetSpacing();
            if (spacing.X != layout.SpacingX || spacing.Y != layout.SpacingY)
                throw new InvalidOperationException(Localization.Text("桌面图标间距与保存时不同。请切回保存时的图标大小，再恢复布局。", "The icon spacing differs from this layout. Use the saved icon size and try again."));

            var saved = layout.Icons.ToDictionary(icon => icon.Identity, StringComparer.OrdinalIgnoreCase);
            var matched = icons.Where(icon => saved.ContainsKey(icon.Identity)).ToList();
            var moves = matched.Where(icon => !AtSavedPosition(icon.Position, saved[icon.Identity])).ToList();

            displays.VerifyUnchanged();
            if (moves.Count > 0)
            {
                IntPtr[] ids = moves.Select(icon => icon.Pidl).ToArray();
                IconPoint[] positions = moves.Select(icon => new IconPoint
                {
                    X = saved[icon.Identity].X,
                    Y = saved[icon.Identity].Y
                }).ToArray();
                int result = view.SelectAndPositionItems((uint)ids.Length, ids, positions, PositionItem);
                if (result < 0)
                    throw new InvalidOperationException(Localization.Text("Windows 未能完成图标摆放。请等桌面稳定后重试所选布局。", "Windows could not finish moving icons. Wait for the desktop to settle and try again."),
                        Marshal.GetExceptionForHR(result));
            }

            int aligned = 0;
            foreach (DesktopIcon icon in matched)
            {
                IconPoint actual;
                if (view.GetItemPosition(icon.Pidl, out actual) == 0 && AtSavedPosition(actual, saved[icon.Identity]))
                    aligned++;
            }

            return string.Format(
                Localization.Text("已对齐 {0}/{1} 个匹配图标。桌面有 {2} 个未记录图标，存档有 {3} 个图标已找不到。", "Positioned {0}/{1} matching icons. {2} unsaved desktop icons and {3} missing saved icons."),
                aligned, matched.Count, icons.Count - matched.Count, saved.Count - matched.Count);
        }

        private static bool AtSavedPosition(IconPoint actual, IconPosition saved)
        {
            return actual.X == saved.X && actual.Y == saved.Y;
        }

        private void Connect()
        {
            if (NativeMethods.GetShellWindow() == IntPtr.Zero)
                throw new InvalidOperationException(Localization.Text("找不到资源管理器的桌面。请登录 Windows 并等桌面加载后再试。", "The Explorer desktop is unavailable. Sign in to Windows and wait for the desktop to load."));

            var shellClass = new Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39");
            var windows = (IShellWindows)Track(Activator.CreateInstance(Type.GetTypeFromCLSID(shellClass, true)));
            object location = 0; // CSIDL_DESKTOP
            object root = null;
            int windowHandle;
            object desktopWindow;
            int result = windows.FindWindowSW(ref location, ref root, 8, out windowHandle, 1, out desktopWindow);
            Marshal.ThrowExceptionForHR(result);
            if (desktopWindow == null)
                throw new InvalidOperationException(Localization.Text("找不到资源管理器的桌面视图。请等桌面加载后再试。", "Could not open the Explorer desktop view. Wait for the desktop to load and try again."));

            var provider = (IComServiceProvider)Track(desktopWindow);
            var desktopBrowserService = new Guid("4C96BE40-915C-11CF-99D3-00AA004AE837");
            Guid browserId = typeof(IShellBrowser).GUID;
            object browser;
            Marshal.ThrowExceptionForHR(provider.QueryService(ref desktopBrowserService, ref browserId, out browser));
            Marshal.ThrowExceptionForHR(((IShellBrowser)Track(browser)).QueryActiveShellView(out shellView));
            view = (IFolderView)Track(shellView);
        }

        private void ReadIcons()
        {
            var identities = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Guid enumId = typeof(IEnumIdList).GUID;
            object enumerator;
            int result = view.Items(AllViewItems, ref enumId, out enumerator);
            Marshal.ThrowExceptionForHR(result);
            if (enumerator == null)
                return;

            var items = (IEnumIdList)Track(enumerator);
            while (true)
            {
                IntPtr pidl;
                uint fetched;
                result = items.Next(1, out pidl, out fetched);
                Marshal.ThrowExceptionForHR(result);
                if (fetched == 0)
                    break;

                var icon = new DesktopIcon { Pidl = pidl };
                icons.Add(icon);
                icon.Identity = GetIdentity(pidl);
                if (!identities.Add(icon.Identity))
                    throw new InvalidOperationException(Localization.Text("桌面有多个无法区分的图标。为避免摆错位置，本次操作已停止。", "Some desktop icons have the same identifier. The operation stopped to avoid moving the wrong icon."));

                IconPoint position;
                if (view.GetItemPosition(pidl, out position) != 0)
                    throw new InvalidOperationException(Localization.Text("读取图标位置失败。请等桌面加载完毕后再试。", "Could not read an icon position. Wait for the desktop to load and try again."));

                icon.Position = position;
            }
        }

        private static string GetIdentity(IntPtr pidl)
        {
            // Items in the virtual desktop folder are relative to the Shell namespace root.
            string parsingName = ReadName(pidl, DesktopAbsoluteParsingName);
            if (!string.IsNullOrEmpty(parsingName))
                return "name:" + parsingName;

            int size = checked((int)NativeMethods.ILGetSize(pidl));
            var bytes = new byte[size];
            Marshal.Copy(pidl, bytes, 0, size);
            // Hex preserves byte identity with the same case-insensitive comparer used for paths.
            return "pidl:" + BitConverter.ToString(bytes);
        }

        private static string ReadName(IntPtr pidl, uint kind)
        {
            IntPtr name;
            int result = NativeMethods.SHGetNameFromIDList(pidl, kind, out name);
            try
            {
                return result == 0 && name != IntPtr.Zero ? Marshal.PtrToStringUni(name) : null;
            }
            finally
            {
                Marshal.FreeCoTaskMem(name);
            }
        }

        private static byte[] ReadIconImage(IntPtr pidl)
        {
            const uint flags = 0x100 | 0x8 | 0x1; // SHGFI_ICON | SHGFI_PIDL | SHGFI_SMALLICON
            NativeMethods.ShellFileInfo info;
            if (NativeMethods.SHGetFileInfo(pidl, 0, out info, (uint)Marshal.SizeOf(typeof(NativeMethods.ShellFileInfo)), flags)
                == IntPtr.Zero || info.Icon == IntPtr.Zero)
                return null;

            try
            {
                using (var icon = Icon.FromHandle(info.Icon))
                using (var bitmap = icon.ToBitmap())
                using (var buffer = new MemoryStream())
                {
                    bitmap.Save(buffer, ImageFormat.Png);
                    return buffer.ToArray();
                }
            }
            catch (ExternalException)
            {
                return null;
            }
            catch (ArgumentException)
            {
                return null;
            }
            finally
            {
                NativeMethods.DestroyIcon(info.Icon);
            }
        }

        private object Track(object value)
        {
            comObjects.Add(value);
            return value;
        }

        public void Dispose()
        {
            foreach (DesktopIcon icon in icons)
                Marshal.FreeCoTaskMem(icon.Pidl);
            icons.Clear();
            for (int index = comObjects.Count - 1; index >= 0; index--)
            {
                if (comObjects[index] != null)
                    Marshal.ReleaseComObject(comObjects[index]);
            }
            comObjects.Clear();
        }

        private sealed class DesktopIcon
        {
            public IntPtr Pidl;
            public string Identity;
            public IconPoint Position;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct IconPoint
    {
        public int X;
        public int Y;
    }

    internal static class NativeMethods
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        internal struct ShellFileInfo
        {
            public IntPtr Icon;
            public int IconIndex;
            public uint Attributes;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string DisplayName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string TypeName;
        }

        [DllImport("user32.dll")]
        internal static extern IntPtr GetShellWindow();

        [DllImport("shell32.dll")]
        internal static extern int SHGetNameFromIDList(IntPtr pidl, uint nameType, out IntPtr name);

        [DllImport("shell32.dll")]
        internal static extern uint ILGetSize(IntPtr pidl);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        internal static extern IntPtr SHGetFileInfo(IntPtr path, uint attributes, out ShellFileInfo info, uint size, uint flags);

        [DllImport("user32.dll")]
        internal static extern bool DestroyIcon(IntPtr icon);

        [DllImport("shlwapi.dll")]
        internal static extern int IUnknown_GetWindow([MarshalAs(UnmanagedType.IUnknown)] object unknown, out IntPtr window);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        internal static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string className, string title);

        [DllImport("user32.dll")]
        internal static extern bool ClientToScreen(IntPtr window, ref IconPoint point);
    }

    [ComImport, Guid("85CB6900-4D95-11CF-960C-0080C7F4EE85"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
    internal interface IShellWindows
    {
        void GetCount();
        void Item();
        void NewEnum();
        void Register();
        void RegisterPending();
        void Revoke();
        void OnNavigate();
        void OnActivated();
        [PreserveSig] int FindWindowSW([In, MarshalAs(UnmanagedType.Struct)] ref object location,
            [In, MarshalAs(UnmanagedType.Struct)] ref object root, int category, out int hwnd, int flags,
            [MarshalAs(UnmanagedType.IDispatch)] out object result);
    }

    [ComImport, Guid("6D5140C1-7436-11CE-8034-00AA006009FA"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IComServiceProvider
    {
        [PreserveSig] int QueryService(ref Guid service, ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object result);
    }

    [ComImport, Guid("000214E2-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IShellBrowser
    {
        void GetWindow();
        void ContextSensitiveHelp();
        void InsertMenusSB();
        void SetMenuSB();
        void RemoveMenusSB();
        void SetStatusTextSB();
        void EnableModelessSB();
        void TranslateAcceleratorSB();
        void BrowseObject();
        void GetViewStateStream();
        void GetControlWindow();
        void SendControlMsg();
        [PreserveSig] int QueryActiveShellView([MarshalAs(UnmanagedType.IUnknown)] out object view);
    }

    [ComImport, Guid("CDE725B0-CCC9-4519-917E-325D72FAB4CE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IFolderView
    {
        void GetCurrentViewMode();
        void SetCurrentViewMode();
        void GetFolder();
        void Item();
        void ItemCount();
        [PreserveSig] int Items(uint flags, ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object items);
        void GetSelectionMarkedItem();
        void GetFocusedItem();
        [PreserveSig] int GetItemPosition(IntPtr pidl, out IconPoint position);
        [PreserveSig] int GetSpacing(out IconPoint spacing);
        void GetDefaultSpacing();
        [PreserveSig] int GetAutoArrange();
        void SelectItem();
        [PreserveSig] int SelectAndPositionItems(uint count,
            [In, MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 0)] IntPtr[] items,
            [In, MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 0)] IconPoint[] positions, uint flags);
    }

    [ComImport, Guid("000214F2-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IEnumIdList
    {
        [PreserveSig] int Next(uint count, out IntPtr pidl, out uint fetched);
    }
}
