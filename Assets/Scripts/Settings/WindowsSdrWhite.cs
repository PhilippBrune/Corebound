using System;
using System.Runtime.InteropServices;

namespace Heartforge.Settings
{
    // Windows' "SDR content brightness" for the monitor the game window is on, in nits. In a window the
    // desktop draws the game at this level; in HDR output the game must use it as its paper white or
    // fullscreen looks darker than the same picture windowed (playtest 0.2.0, 280 nits on the owner's
    // display against Unity's own default). Read through the DisplayConfig API.
    public static class WindowsSdrWhite
    {
        public static bool TryGetNits(out float nits)
        {
            nits = 0f;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            try
            {
                return TryRead(out nits);
            }
            catch (Exception)
            {
                // An old Windows without the call, or a driver that refuses it: the caller keeps
                // Unity's detection.
                return false;
            }
#else
            return false;
#endif
        }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        private const uint QdcOnlyActivePaths = 2;
        private const int GetSourceName = 1;
        private const int GetSdrWhiteLevel = 11;
        private const uint MonitorDefaultToNearest = 2;

        [StructLayout(LayoutKind.Sequential)]
        private struct Luid { public uint Low; public int High; }

        [StructLayout(LayoutKind.Sequential)]
        private struct PathSource { public Luid AdapterId; public uint Id; public uint ModeInfoIdx; public uint StatusFlags; }

        [StructLayout(LayoutKind.Sequential)]
        private struct Rational { public uint Numerator; public uint Denominator; }

        [StructLayout(LayoutKind.Sequential)]
        private struct PathTarget
        {
            public Luid AdapterId; public uint Id; public uint ModeInfoIdx; public uint OutputTechnology; public uint Rotation;
            public uint Scaling; public Rational RefreshRate; public uint ScanLineOrdering; public int TargetAvailable; public uint StatusFlags;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PathInfo { public PathSource Source; public PathTarget Target; public uint Flags; }

        [StructLayout(LayoutKind.Sequential, Size = 64)]
        private struct ModeInfo { public uint InfoType; public uint Id; public Luid AdapterId; }

        [StructLayout(LayoutKind.Sequential)]
        private struct Header { public int Type; public uint Size; public Luid AdapterId; public uint Id; }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct SourceName { public Header Header; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string GdiDeviceName; }

        [StructLayout(LayoutKind.Sequential)]
        private struct SdrWhite { public Header Header; public uint Level; }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct MonitorInfoEx
        {
            public uint Size; public int MonitorLeft, MonitorTop, MonitorRight, MonitorBottom;
            public int WorkLeft, WorkTop, WorkRight, WorkBottom; public uint Flags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Device;
        }

        [DllImport("user32.dll")] private static extern int GetDisplayConfigBufferSizes(uint flags, out uint pathCount, out uint modeCount);
        [DllImport("user32.dll")] private static extern int QueryDisplayConfig(uint flags, ref uint pathCount, [Out] PathInfo[] paths, ref uint modeCount, [Out] ModeInfo[] modes, IntPtr topology);
        [DllImport("user32.dll")] private static extern int DisplayConfigGetDeviceInfo(ref SourceName request);
        [DllImport("user32.dll")] private static extern int DisplayConfigGetDeviceInfo(ref SdrWhite request);
        [DllImport("user32.dll")] private static extern IntPtr GetActiveWindow();
        [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfoEx info);

        private static bool TryRead(out float nits)
        {
            nits = 0f;
            var monitorInfo = new MonitorInfoEx { Size = (uint)Marshal.SizeOf(typeof(MonitorInfoEx)) };
            var monitor = MonitorFromWindow(GetActiveWindow(), MonitorDefaultToNearest);
            var device = monitor != IntPtr.Zero && GetMonitorInfo(monitor, ref monitorInfo) ? monitorInfo.Device : null;

            if (GetDisplayConfigBufferSizes(QdcOnlyActivePaths, out var pathCount, out var modeCount) != 0)
            {
                return false;
            }

            var paths = new PathInfo[pathCount];
            var modes = new ModeInfo[modeCount];

            if (QueryDisplayConfig(QdcOnlyActivePaths, ref pathCount, paths, ref modeCount, modes, IntPtr.Zero) != 0)
            {
                return false;
            }

            for (var index = 0; index < pathCount; index++)
            {
                var source = new SourceName();
                source.Header.Type = GetSourceName;
                source.Header.Size = (uint)Marshal.SizeOf(typeof(SourceName));
                source.Header.AdapterId = paths[index].Source.AdapterId;
                source.Header.Id = paths[index].Source.Id;

                // Without a window (or a monitor lookup) the first active display stands in.
                if (device != null && (DisplayConfigGetDeviceInfo(ref source) != 0 || source.GdiDeviceName != device))
                {
                    continue;
                }

                var white = new SdrWhite();
                white.Header.Type = GetSdrWhiteLevel;
                white.Header.Size = (uint)Marshal.SizeOf(typeof(SdrWhite));
                white.Header.AdapterId = paths[index].Target.AdapterId;
                white.Header.Id = paths[index].Target.Id;

                if (DisplayConfigGetDeviceInfo(ref white) != 0 || white.Level == 0)
                {
                    return false;
                }

                // The level is given in thousandths of 80 nits.
                nits = white.Level * 80f / 1000f;
                return true;
            }

            return false;
        }
#endif
    }
}
