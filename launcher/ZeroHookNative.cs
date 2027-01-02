// ZeroHook Native Helpers - Pre-compiled P/Invoke & COM helpers for ZeroHook.exe
// Copyright (C) 2026 GS-ZeroHook and contributors
// SPDX-License-Identifier: GPL-3.0-only
//
// ZeroHook is free software: you can redistribute it and/or modify it under the terms of the GNU General Public
// License, version 3, as published by the Free Software Foundation. It is distributed in the hope that it will be
// useful, but WITHOUT ANY WARRANTY; without even the implied warranty of MERCHANTABILITY or FITNESS FOR A
// PARTICULAR PURPOSE. See the GNU General Public License for more details: the LICENSE file at
// https://github.com/GS-ZeroHook/ZeroHook, or https://www.gnu.org/licenses/gpl-3.0.html
//
// Pre-compiling these helpers into ZeroHook.exe avoids spawning csc.exe at runtime (Add-Type) when opening
// Live DLL Hooks, PC Health Check, FPS & Latency Check, taskbar identity, or GPO fallback. Standalone
// ZeroHook.ps1 keeps the same definitions as lazy Add-Type fallbacks.

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

// --- 1. StoreNative (junction target resolution) ---
namespace ZeroHook {
    public static class StoreNative {
        public const uint GENERIC_READ = 0x80000000;
        public const uint FILE_SHARE_READ = 0x00000001;
        public const uint FILE_SHARE_WRITE = 0x00000002;
        public const uint FILE_SHARE_DELETE = 0x00000004;
        public const uint OPEN_EXISTING = 3;
        public const uint FILE_FLAG_BACKUP_SEMANTICS = 0x02000000;
        public const uint FILE_FLAG_OPEN_REPARSE_POINT = 0x00200000;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern SafeFileHandle CreateFileW(
            string lpFileName,
            uint dwDesiredAccess,
            uint dwShareMode,
            IntPtr lpSecurityAttributes,
            uint dwCreationDisposition,
            uint dwFlagsAndAttributes,
            IntPtr hTemplateFile
        );

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern uint GetFinalPathNameByHandleW(
            SafeFileHandle hFile,
            StringBuilder lpszFilePath,
            uint cchFilePath,
            uint dwFlags
        );

        public static string ResolveFinalPath(string path) {
            if (string.IsNullOrWhiteSpace(path)) return path;
            try {
                using (SafeFileHandle h = CreateFileW(
                    path,
                    0,
                    FILE_SHARE_READ | FILE_SHARE_WRITE | FILE_SHARE_DELETE,
                    IntPtr.Zero,
                    OPEN_EXISTING,
                    FILE_FLAG_BACKUP_SEMANTICS,
                    IntPtr.Zero)) {
                    if (h.IsInvalid) return path;
                    StringBuilder sb = new StringBuilder(1024);
                    uint len = GetFinalPathNameByHandleW(h, sb, (uint)sb.Capacity, 0);
                    if (len == 0) return path;
                    if (len >= (uint)sb.Capacity) {
                        if (len > 32768u) return path;
                        sb.Clear();
                        sb.EnsureCapacity((int)len + 2);
                        len = GetFinalPathNameByHandleW(h, sb, (uint)sb.Capacity, 0);
                        if (len == 0 || len >= (uint)sb.Capacity) return path;
                    }
                    string resolved = sb.ToString();
                    if (resolved.StartsWith(@"\\?\UNC\", StringComparison.OrdinalIgnoreCase)) {
                        resolved = @"\\" + resolved.Substring(8);
                    } else if (resolved.StartsWith(@"\\?\", StringComparison.Ordinal)) {
                        resolved = resolved.Substring(4);
                    }
                    return string.IsNullOrWhiteSpace(resolved) ? path : resolved;
                }
            } catch {
                return path;
            }
        }

        // Where a file of an Xbox app game really is. Windows runs such a game from its package's folder in Program Files\WindowsApps, and that
        // folder is only a link to the game's own one (XboxGames\<game>\Content). Any other path comes back as it is, also that of a Store app
        // that really lies there. No other folder of that name counts: into this one, nobody but Windows can put a link. What a package's
        // folder leads to is kept for 30 seconds, because a watch asks for every file of the game every 2 seconds. A game on another drive has
        // two links in a row (to <drive>\WindowsApps\<package>, and from there to its own folder); Windows starts it from Program Files all the same.
        static string packages = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles) + @"\WindowsApps\";
        static readonly System.Collections.Generic.Dictionary<string, string> gameFolders = new System.Collections.Generic.Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        static int gameFoldersSince;
        public static string GameFile(string path) {
            if (path == null) return null;
            string file = path.StartsWith(@"\\?\", StringComparison.Ordinal) ? path.Substring(4) : path;
            int end = file.StartsWith(packages, StringComparison.OrdinalIgnoreCase) ? file.IndexOf('\\', packages.Length) : -1;
            // Only a plain name of a package: a program can write anything into its own list of files
            if (end <= packages.Length || file[end - 1] == '.' || file.IndexOf('/', packages.Length, end - packages.Length) >= 0) return path;
            string package = file.Substring(0, end), folder;
            lock (gameFolders) {
                if (unchecked((uint)(Environment.TickCount - gameFoldersSince)) >= 30000u) { gameFolders.Clear(); gameFoldersSince = Environment.TickCount; }
                gameFolders.TryGetValue(package, out folder);
            }
            if (folder == null) {
                folder = "";
                try {
                    if ((File.GetAttributes(package) & FileAttributes.ReparsePoint) != 0) {
                        folder = ResolveFinalPath(package).TrimEnd('\\');
                        // It couldn't be followed right now: asked again the next time
                        if (folder.Equals(package, StringComparison.OrdinalIgnoreCase)) return path;
                        if (folder.Length < 4 || folder[1] != ':' || (folder + "\\").IndexOf(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase) >= 0) folder = "";
                    }
                } catch { return path; }
                lock (gameFolders) gameFolders[package] = folder;
            }
            return folder.Length == 0 ? path : folder + file.Substring(end);
        }
    }
}

// --- 2. LocalMachinePolicy (IGroupPolicyObject fallback) ---
namespace ZeroHook {
    [ComImport, Guid("EA502723-A23D-11D1-A7D3-0000F87571E3"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface ILocalGroupPolicyObject {
        void New([MarshalAs(UnmanagedType.LPWStr)] string domain, [MarshalAs(UnmanagedType.LPWStr)] string displayName, uint flags);
        void OpenDSGPO([MarshalAs(UnmanagedType.LPWStr)] string path, uint flags);
        void OpenLocalMachineGPO(uint flags);
        void OpenRemoteMachineGPO([MarshalAs(UnmanagedType.LPWStr)] string computer, uint flags);
        void Save([MarshalAs(UnmanagedType.Bool)] bool machine, [MarshalAs(UnmanagedType.Bool)] bool add, ref Guid extension, ref Guid editor);
        void Delete();
        void GetName(IntPtr name, int length);
        void GetDisplayName(IntPtr name, int length);
        void SetDisplayName([MarshalAs(UnmanagedType.LPWStr)] string name);
        void GetPath(IntPtr path, int length);
        void GetDSPath(uint section, IntPtr path, int length);
        void GetFileSysPath(uint section, IntPtr path, int length);
        void GetRegistryKey(uint section, out IntPtr key);
    }
    public static class LocalMachinePolicy {
        public static void ApplyDword(string subKey, string name, int value, bool deleteValue) {
            if (String.IsNullOrWhiteSpace(subKey) || !subKey.StartsWith("SOFTWARE\\Policies\\", StringComparison.OrdinalIgnoreCase) || subKey.Contains("..") || subKey.IndexOf('\0') >= 0)
                throw new ArgumentException("Local machine policy requires a SOFTWARE\\Policies subkey.");
            if (String.IsNullOrWhiteSpace(name) || name.IndexOf('\0') >= 0)
                throw new ArgumentException("Invalid policy value name.");
            Exception failure = null;
            Thread worker = new Thread(delegate() {
                ILocalGroupPolicyObject policy = null;
                try {
                    Type gpoType = Type.GetTypeFromCLSID(new Guid("EA502722-A23D-11D1-A7D3-0000F87571E3"), true);
                    policy = (ILocalGroupPolicyObject)Activator.CreateInstance(gpoType);
                    policy.OpenLocalMachineGPO(1);
                    IntPtr handle;
                    policy.GetRegistryKey(2, out handle);
                    using (SafeRegistryHandle safeHandle = new SafeRegistryHandle(handle, true))
                    using (RegistryKey root = RegistryKey.FromHandle(safeHandle)) {
                        if (deleteValue) {
                            using (RegistryKey key = root.OpenSubKey(subKey, true)) {
                                if (key != null) key.DeleteValue(name, false);
                            }
                            // A key with nothing left in it would stay in the policy as an entry of its own
                            string path = subKey;
                            while (path != null) {
                                using (RegistryKey key = root.OpenSubKey(path)) {
                                    if (key != null && (key.ValueCount > 0 || key.SubKeyCount > 0)) break;
                                }
                                root.DeleteSubKey(path, false);
                                int cut = path.LastIndexOf('\\');
                                path = cut > 0 ? path.Substring(0, cut) : null;
                            }
                        } else {
                            using (RegistryKey key = root.CreateSubKey(subKey)) {
                                if (key == null) throw new System.IO.IOException("Failed to create local GPO registry subkey.");
                                key.SetValue(name, value, RegistryValueKind.DWord);
                            }
                        }
                    }
                    Guid regExt = new Guid("35378EAC-683F-11D2-A89A-00C04FBBCFA2");
                    Guid editor = new Guid("EA502722-A23D-11D1-A7D3-0000F87571E3");
                    policy.Save(true, true, ref regExt, ref editor);
                } catch (Exception ex) { failure = ex; }
                finally {
                    try { if (policy != null) Marshal.FinalReleaseComObject(policy); } catch { }
                }
            });
            worker.IsBackground = true;
            worker.SetApartmentState(ApartmentState.STA);
            worker.Start();
            worker.Join();
            if (failure != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
        }
    }
}

// --- 3. LiveHookNative (Win32Foreground, PowerModeNative, ModuleNative, ProcessEnvNative) ---
namespace ZeroHook {
    public static class Win32Foreground {
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out int lpdwProcessId);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindowExW(IntPtr parent, IntPtr after, string className, string title);
        public static int GetForegroundPid() { return GetWindowPid(GetForegroundWindow()); }
        // A Store app's window belongs to Windows' frame host; the app's own window is inside it
        public static int GetWindowPid(IntPtr hwnd) {
            int pid = 0;
            if (hwnd == IntPtr.Zero) return 0;
            IntPtr inner = FindWindowExW(hwnd, IntPtr.Zero, "Windows.UI.Core.CoreWindow", null);
            uint tid = GetWindowThreadProcessId(inner != IntPtr.Zero ? inner : hwnd, out pid);
            return tid != 0 ? pid : 0;
        }
    }

    // [exe only]
    public static class DwmNative {
        [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);
        public static int EnableDarkTitleBar(IntPtr hwnd) {
            if (hwnd == IntPtr.Zero) return -1;
            int on = 1;
            int hr = DwmSetWindowAttribute(hwnd, 20, ref on, 4);
            if (hr != 0) hr = DwmSetWindowAttribute(hwnd, 19, ref on, 4);
            // Windows 11 22H2+: match title bar to true OLED black (#000000) and frame to #2D2D3A (COLORREF 0x00BBGGRR)
            int caption = 0x00000000;
            DwmSetWindowAttribute(hwnd, 35, ref caption, 4);
            int border = 0x003A2D2D;
            DwmSetWindowAttribute(hwnd, 34, ref border, 4);
            return hr;
        }
    }
    // [/exe only]

    public static class PowerModeNative {
        public delegate void ModeCallback(int mode, IntPtr context);
        [DllImport("powrprof.dll")] private static extern int PowerRegisterForEffectivePowerModeNotifications(uint version, ModeCallback callback, IntPtr context, out IntPtr handle);
        [DllImport("powrprof.dll")] private static extern int PowerUnregisterFromEffectivePowerModeNotifications(IntPtr handle);
        // Kept in a static field so the callback isn't collected while Windows still calls it
        private static readonly object sync = new object();
        private static readonly ModeCallback Keep = OnModeChanged;
        private static volatile int mode = -1;
        private static IntPtr handle = IntPtr.Zero;
        private static void OnModeChanged(int newMode, IntPtr context) { mode = newMode; }
        // -1 until Windows has reported once
        public static int Mode { get { return mode; } }
        public static int Start() {
            lock (sync) {
                if (handle != IntPtr.Zero) return 0;
                // 2 = EFFECTIVE_POWER_MODE_V2, the version that also reports Game Mode
                IntPtr h = IntPtr.Zero;
                int hr = PowerRegisterForEffectivePowerModeNotifications(2, Keep, IntPtr.Zero, out h);
                if (hr == 0) handle = h;
                return hr;
            }
        }
        public static void Stop() {
            lock (sync) {
                if (handle != IntPtr.Zero) {
                    PowerUnregisterFromEffectivePowerModeNotifications(handle);
                    handle = IntPtr.Zero;
                }
                mode = -1;
            }
        }
    }

    public class ModuleEntry {
        public string Name;
        public string Path;
    }

    public sealed class ProcessRuntimeHealth {
        public bool ProcessReadable;
        public uint PriorityClass;
        public string PriorityName;
        public bool EcoQoS;
        public bool TimerReadable;
        public double TimerResMs;
        public double TimerMinMs;
        public double TimerMaxMs;
    }

    public static class ModuleNative {
        const uint TH32CS_SNAPMODULE = 0x00000008;
        const uint TH32CS_SNAPMODULE32 = 0x00000010;
        const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
        const uint PROCESS_VM_READ = 0x0010;
        const uint LIST_MODULES_ALL = 0x03;
        const int ERROR_BAD_LENGTH = 24;
        const int ERROR_PARTIAL_COPY = 299;
        static readonly IntPtr INVALID_HANDLE_VALUE = new IntPtr(-1);
        static volatile Dictionary<string, string> driveMap;
        static readonly string cachedSystemRoot = (Environment.GetEnvironmentVariable("SystemRoot") ?? @"C:\Windows").TrimEnd('\\');

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct MODULEENTRY32W {
            public uint dwSize;
            public uint th32ModuleID;
            public uint th32ProcessID;
            public uint GlblcntUsage;
            public uint ProccntUsage;
            public IntPtr modBaseAddr;
            public uint modBaseSize;
            public IntPtr hModule;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string szModule;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szExePath;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern IntPtr CreateToolhelp32Snapshot(uint dwFlags, uint th32ProcessID);
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern bool Module32FirstW(IntPtr hSnapshot, ref MODULEENTRY32W lpme);
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern bool Module32NextW(IntPtr hSnapshot, ref MODULEENTRY32W lpme);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool CloseHandle(IntPtr hObject);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, uint dwProcessId);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool IsWow64Process(IntPtr hProcess, out bool wow64Process);
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern uint QueryDosDeviceW(string lpDeviceName, StringBuilder lpTargetPath, uint ucchMax);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern uint GetPriorityClass(IntPtr hProcess);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool GetProcessInformation(IntPtr hProcess, int ProcessInformationClass, ref PROCESS_POWER_THROTTLING_STATE ProcessInformation, uint ProcessInformationSize);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool K32EnumProcessModulesEx(IntPtr hProcess, [Out] IntPtr[] lphModule, uint cb, out uint lpcbNeeded, uint dwFilterFlag);
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern uint K32GetModuleFileNameExW(IntPtr hProcess, IntPtr hModule, StringBuilder lpFilename, uint nSize);
        [DllImport("ntdll.dll")]
        static extern int NtQueryTimerResolution(out uint max, out uint min, out uint cur);

        [StructLayout(LayoutKind.Sequential)]
        struct PROCESS_POWER_THROTTLING_STATE {
            public uint Version;
            public uint ControlMask;
            public uint StateMask;
        }

        public static ProcessRuntimeHealth GetProcessRuntimeHealth(int pid) {
            ProcessRuntimeHealth res = new ProcessRuntimeHealth();
            res.PriorityName = "Unknown";
            try {
                uint tMax, tMin, tCur;
                if (NtQueryTimerResolution(out tMax, out tMin, out tCur) == 0 && tCur > 0) {
                    res.TimerReadable = true;
                    res.TimerResMs = tCur / 10000.0;
                    res.TimerMinMs = tMin / 10000.0;
                    res.TimerMaxMs = tMax / 10000.0;
                }
            } catch { }
            if (pid <= 0) return res;
            IntPtr h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, (uint)pid);
            if (h == IntPtr.Zero) return res;
            try {
                uint prio = GetPriorityClass(h);
                if (prio != 0) {
                    res.ProcessReadable = true;
                    res.PriorityClass = prio;
                    switch (prio) {
                        case 0x00000040: res.PriorityName = "Idle"; break;
                        case 0x00004000: res.PriorityName = "BelowNormal"; break;
                        case 0x00000020: res.PriorityName = "Normal"; break;
                        case 0x00008000: res.PriorityName = "AboveNormal"; break;
                        case 0x00000080: res.PriorityName = "High"; break;
                        case 0x00000100: res.PriorityName = "Realtime"; break;
                        default: res.PriorityName = "0x" + prio.ToString("X"); break;
                    }
                }
                try {
                    PROCESS_POWER_THROTTLING_STATE pts = new PROCESS_POWER_THROTTLING_STATE();
                    pts.Version = 1;
                    if (GetProcessInformation(h, 4, ref pts, (uint)Marshal.SizeOf(typeof(PROCESS_POWER_THROTTLING_STATE)))) {
                        res.ProcessReadable = true;
                        res.EcoQoS = ((pts.ControlMask & 1u) != 0) && ((pts.StateMask & 1u) != 0);
                    }
                } catch { }
            } finally {
                CloseHandle(h);
            }
            return res;
        }

        static List<ModuleEntry> GetModulesViaEnumEx(int pid) {
            IntPtr h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION | PROCESS_VM_READ, false, (uint)pid);
            if (h == IntPtr.Zero) return null;
            try {
                uint needed = 0;
                IntPtr[] mods = new IntPtr[256];
                for (int attempt = 0; attempt < 4; attempt++) {
                    if (K32EnumProcessModulesEx(h, mods, (uint)(mods.Length * IntPtr.Size), out needed, LIST_MODULES_ALL)) {
                        int count = (int)(needed / (uint)IntPtr.Size);
                        if (count <= mods.Length) {
                            List<ModuleEntry> list = new List<ModuleEntry>(count);
                            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                            StringBuilder sb = new StringBuilder(1024);
                            for (int i = 0; i < count; i++) {
                                sb.Clear();
                                uint n = K32GetModuleFileNameExW(h, mods[i], sb, (uint)sb.Capacity);
                                if (n == 0) continue;
                                string path = sb.ToString();
                                if (seen.Add(path)) {
                                    ModuleEntry m = new ModuleEntry();
                                    m.Path = path;
                                    int sl = path.LastIndexOf('\\');
                                    m.Name = (sl >= 0 && sl + 1 < path.Length) ? path.Substring(sl + 1) : path;
                                    list.Add(m);
                                }
                            }
                            return list.Count > 0 ? list : null;
                        }
                        if (count > 8192) count = 8192;
                        mods = new IntPtr[count + 64];
                        continue;
                    }
                    int e = Marshal.GetLastWin32Error();
                    if (e != ERROR_PARTIAL_COPY && e != ERROR_BAD_LENGTH) return null;
                    System.Threading.Thread.Sleep(25);
                }
                return null;
            } finally {
                CloseHandle(h);
            }
        }

        public static List<ModuleEntry> GetModules(int pid) {
            if (pid <= 0) throw new ArgumentOutOfRangeException("pid");
            IntPtr snap = INVALID_HANDLE_VALUE;
            int err = 0;
            // ERROR_BAD_LENGTH (24) / ERROR_PARTIAL_COPY (299): module list or WOW64 loader is changing; retry
            for (int i = 0; i < 8; i++) {
                snap = CreateToolhelp32Snapshot(TH32CS_SNAPMODULE | TH32CS_SNAPMODULE32, (uint)pid);
                if (snap != INVALID_HANDLE_VALUE) break;
                err = Marshal.GetLastWin32Error();
                if (err != ERROR_BAD_LENGTH && err != ERROR_PARTIAL_COPY) break;
                System.Threading.Thread.Sleep(25);
            }
            if (snap == INVALID_HANDLE_VALUE) {
                if (err == ERROR_BAD_LENGTH || err == ERROR_PARTIAL_COPY) {
                    List<ModuleEntry> exList = GetModulesViaEnumEx(pid);
                    if (exList != null && exList.Count > 0) return exList;
                }
                throw new Win32Exception(err);
            }

            List<ModuleEntry> list = new List<ModuleEntry>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try {
                MODULEENTRY32W entry = new MODULEENTRY32W();
                entry.dwSize = (uint)Marshal.SizeOf(typeof(MODULEENTRY32W));
                if (!Module32FirstW(snap, ref entry)) throw new Win32Exception(Marshal.GetLastWin32Error());
                do {
                    string path = entry.szExePath ?? "";
                    string key = path.Length > 0 ? path : (entry.szModule ?? "");
                    if (seen.Add(key)) {
                        ModuleEntry m = new ModuleEntry();
                        m.Name = entry.szModule ?? "";
                        m.Path = path;
                        list.Add(m);
                    }
                } while (Module32NextW(snap, ref entry));
            } finally {
                CloseHandle(snap);
            }
            return list;
        }

        // 32 = 32-bit process on 64-bit Windows, 64 = 64-bit process, 0 = could not tell
        public static int GetBitness(int pid) {
            if (pid <= 0) return 0;
            if (!Environment.Is64BitOperatingSystem) return 32;
            IntPtr h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, (uint)pid);
            if (h == IntPtr.Zero) return 0;
            try {
                bool wow64;
                if (!IsWow64Process(h, out wow64)) return 0;
                return wow64 ? 32 : 64;
            } finally {
                CloseHandle(h);
            }
        }

        public static void RefreshDriveMap() {
            Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            StringBuilder sb = new StringBuilder(1024);
            foreach (string drive in Environment.GetLogicalDrives()) {
                string letter = drive.Substring(0, 2);
                sb.Clear();
                if (QueryDosDeviceW(letter, sb, (uint)sb.Capacity) > 0) {
                    string dev = sb.ToString();
                    if (!dev.EndsWith(@"\", StringComparison.Ordinal)) dev += @"\";
                    map[dev] = letter + @"\";
                }
            }
            driveMap = map;
        }

        // Kernel events report \Device\HarddiskVolume3\... paths; turn them into C:\... paths
        public static string DevicePathToDosPath(string devicePath) {
            if (string.IsNullOrEmpty(devicePath)) return devicePath;
            if (devicePath.StartsWith(@"\??\", StringComparison.Ordinal)) {
                devicePath = devicePath.Substring(4);
            }
            if (devicePath.StartsWith(@"\SystemRoot\", StringComparison.OrdinalIgnoreCase)) {
                return cachedSystemRoot + devicePath.Substring(11);
            }
            if (!devicePath.StartsWith(@"\Device\", StringComparison.OrdinalIgnoreCase)) return devicePath;
            Dictionary<string, string> map = driveMap;
            if (map == null) { RefreshDriveMap(); map = driveMap; }
            if (map == null) return devicePath;
            foreach (KeyValuePair<string, string> kv in map) {
                if (devicePath.StartsWith(kv.Key, StringComparison.OrdinalIgnoreCase)) {
                    return kv.Value + devicePath.Substring(kv.Key.Length);
                }
            }
            return devicePath;
        }
    }

    public static class ProcessEnvNative {
        const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
        const uint PROCESS_VM_READ = 0x0010;
        const int ProcessBasicInformation = 0;
        const int ProcessWow64Information = 26;
        const long MaxEnvBytes = 4L * 1024 * 1024;

        [StructLayout(LayoutKind.Sequential)]
        struct PROCESS_BASIC_INFORMATION {
            public IntPtr ExitStatus;
            public IntPtr PebBaseAddress;
            public IntPtr AffinityMask;
            public IntPtr BasePriority;
            public IntPtr UniqueProcessId;
            public IntPtr InheritedFromUniqueProcessId;
        }

        [DllImport("ntdll.dll")]
        static extern int NtQueryInformationProcess(IntPtr hProcess, int infoClass, ref PROCESS_BASIC_INFORMATION info, int length, out int returnLength);
        [DllImport("ntdll.dll")]
        static extern int NtQueryInformationProcess(IntPtr hProcess, int infoClass, out IntPtr info, int length, out int returnLength);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, uint dwProcessId);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool CloseHandle(IntPtr hObject);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool ReadProcessMemory(IntPtr hProcess, IntPtr lpBaseAddress, [Out] byte[] lpBuffer, IntPtr nSize, out IntPtr lpNumberOfBytesRead);

        static byte[] Read(IntPtr h, long address, int size) {
            if (address == 0 || size <= 0) return null;
            byte[] buffer = new byte[size];
            IntPtr read;
            if (!ReadProcessMemory(h, new IntPtr(address), buffer, new IntPtr(size), out read)) return null;
            return read.ToInt64() == size ? buffer : null;
        }

        static long ReadPointer(IntPtr h, long address, bool is32) {
            byte[] b = Read(h, address, is32 ? 4 : 8);
            if (b == null) return 0;
            return is32 ? (long)BitConverter.ToUInt32(b, 0) : BitConverter.ToInt64(b, 0);
        }

        static byte[] ReadPartial(IntPtr h, long address, int size, out int gotBytes) {
            gotBytes = 0;
            if (address == 0 || size <= 0) return null;
            byte[] buffer = new byte[size];
            IntPtr read;
            bool ok = ReadProcessMemory(h, new IntPtr(address), buffer, new IntPtr(size), out read);
            long got = read.ToInt64();
            if (!ok && got <= 0) return null;
            if (got <= 0 || got > size) return null;
            gotBytes = (int)got;
            return buffer;
        }

        // "NAME=value" strings, or null when the process cannot be opened or read
        public static string[] GetEnvironment(int pid) {
            if (pid <= 0 || IntPtr.Size != 8) return null;
            IntPtr h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION | PROCESS_VM_READ, false, (uint)pid);
            if (h == IntPtr.Zero) return null;
            try {
                int returnLength;
                IntPtr peb32;
                bool is32 = false;
                long peb;
                if (NtQueryInformationProcess(h, ProcessWow64Information, out peb32, IntPtr.Size, out returnLength) == 0 && peb32 != IntPtr.Zero) {
                    is32 = true;
                    peb = peb32.ToInt64();
                } else {
                    PROCESS_BASIC_INFORMATION pbi = new PROCESS_BASIC_INFORMATION();
                    if (NtQueryInformationProcess(h, ProcessBasicInformation, ref pbi, Marshal.SizeOf(typeof(PROCESS_BASIC_INFORMATION)), out returnLength) != 0) return null;
                    peb = pbi.PebBaseAddress.ToInt64();
                }
                // PEB.ProcessParameters, then RTL_USER_PROCESS_PARAMETERS.Environment and .EnvironmentSize (Windows 8 and later)
                long parameters = ReadPointer(h, peb + (is32 ? 0x10 : 0x20), is32);
                if (parameters == 0) return null;
                long env = ReadPointer(h, parameters + (is32 ? 0x48 : 0x80), is32);
                long size = ReadPointer(h, parameters + (is32 ? 0x290 : 0x3F0), is32);
                if (env == 0) return null;
                if (size <= 0 || size > MaxEnvBytes) size = 32 * 1024;
                int gotBytes = 0;
                byte[] block = ReadPartial(h, env, (int)size, out gotBytes);
                // If the size field was not usable, the read can run past the block: retry smaller
                while (block == null && size > 512) {
                    size /= 2;
                    block = ReadPartial(h, env, (int)size, out gotBytes);
                }
                if (block == null || gotBytes < 2) return null;
                int limit = gotBytes & ~1;
                List<string> vars = new List<string>();
                int pos = 0;
                while (pos < limit) {
                    int start = pos;
                    while (pos < limit && (block[pos] != 0 || block[pos + 1] != 0)) pos += 2;
                    if (pos == start) break; // empty NUL-terminated string ends the block
                    vars.Add(Encoding.Unicode.GetString(block, start, pos - start));
                    pos += 2;
                }
                return vars.ToArray();
            } finally {
                CloseHandle(h);
            }
        }
    }
}

// --- 4. TaskbarNative (AppUserModelID & Jump List) ---
namespace ZeroHook {
    public static class TaskbarNative {
        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        internal struct PropertyKey {
            public Guid FormatId;
            public uint PropertyId;
        }

        // PROPVARIANT, used here only for a string (VT_LPWSTR) or nothing (VT_EMPTY)
        [StructLayout(LayoutKind.Sequential)]
        internal struct PropVariant {
            public ushort VarType;
            public ushort Reserved1;
            public ushort Reserved2;
            public ushort Reserved3;
            public IntPtr Value;
            public IntPtr Value2;
        }

        [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        internal interface IPropertyStore {
            [PreserveSig] int GetCount(out uint count);
            [PreserveSig] int GetAt(uint index, out PropertyKey key);
            [PreserveSig] int GetValue(ref PropertyKey key, out PropVariant value);
            [PreserveSig] int SetValue(ref PropertyKey key, ref PropVariant value);
            [PreserveSig] int Commit();
        }

        [DllImport("shell32.dll")]
        private static extern int SHGetPropertyStoreForWindow(IntPtr hwnd, ref Guid riid, [MarshalAs(UnmanagedType.Interface)] out IPropertyStore store);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern int SHGetPropertyStoreFromParsingName(string path, IntPtr bindContext, int flags, ref Guid riid, [MarshalAs(UnmanagedType.Interface)] out IPropertyStore store);

        [DllImport("ole32.dll")]
        private static extern int PropVariantClear(ref PropVariant value);

        private static readonly Guid AppUserModel = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3");
        private const ushort VT_LPWSTR = 31;
        private const int GPS_DEFAULT = 0;
        private const int GPS_READWRITE = 2;

        private static PropertyKey Key(uint propertyId) {
            PropertyKey key = new PropertyKey();
            key.FormatId = AppUserModel;
            key.PropertyId = propertyId;
            return key;
        }

        private static void SetString(IPropertyStore store, uint propertyId, string value) {
            PropertyKey key = Key(propertyId);
            PropVariant pv = new PropVariant();
            if (!String.IsNullOrEmpty(value)) {
                pv.VarType = VT_LPWSTR;
                pv.Value = Marshal.StringToCoTaskMemUni(value);
            }
            try {
                Marshal.ThrowExceptionForHR(store.SetValue(ref key, ref pv));
            } finally {
                PropVariantClear(ref pv);
            }
        }

        private static string GetString(IPropertyStore store, uint propertyId) {
            PropertyKey key = Key(propertyId);
            PropVariant pv;
            Marshal.ThrowExceptionForHR(store.GetValue(ref key, out pv));
            try {
                return (pv.VarType == VT_LPWSTR && pv.Value != IntPtr.Zero) ? Marshal.PtrToStringUni(pv.Value) : null;
            } finally {
                PropVariantClear(ref pv);
            }
        }

        private static IPropertyStore OpenFile(string path, int flags) {
            Guid iid = typeof(IPropertyStore).GUID;
            IPropertyStore store;
            Marshal.ThrowExceptionForHR(SHGetPropertyStoreFromParsingName(path, IntPtr.Zero, flags, ref iid, out store));
            return store;
        }

        // A window's own taskbar identity, and what a button pinned from it starts. The ID goes first: Windows reads
        // the relaunch properties only on a window with an ID of its own, and the command only with its display name.
        public static void SetWindow(IntPtr hwnd, string appId, string command, string displayName, string iconResource) {
            Guid iid = typeof(IPropertyStore).GUID;
            IPropertyStore store;
            Marshal.ThrowExceptionForHR(SHGetPropertyStoreForWindow(hwnd, ref iid, out store));
            try {
                SetString(store, 5, appId);
                SetString(store, 3, iconResource);
                SetString(store, 2, command);
                SetString(store, 4, displayName);
                store.Commit();
            } finally {
                if (store != null) Marshal.ReleaseComObject(store);
            }
        }

        // A shortcut's AppUserModelID: the windows it opens share its taskbar button, and pinning one pins the shortcut
        public static void SetShortcutAppId(string path, string appId) {
            IPropertyStore store = OpenFile(path, GPS_READWRITE);
            try {
                SetString(store, 5, appId);
                Marshal.ThrowExceptionForHR(store.Commit());
            } finally {
                if (store != null) Marshal.ReleaseComObject(store);
            }
        }

        public static string GetShortcutAppId(string path) {
            IPropertyStore store = OpenFile(path, GPS_DEFAULT);
            try {
                return GetString(store, 5);
            } finally {
                if (store != null) Marshal.ReleaseComObject(store);
            }
        }

        // The Jump List Windows keeps for an AppUserModelID (ICustomDestinationList on CLSID_DestinationList). Only
        // DeleteList is called; the other methods are declared so that it has its place in the interface.
        [ComImport, Guid("6332DEBF-87B5-4670-90C0-5E57B408A49E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        internal interface ICustomDestinationList {
            [PreserveSig] int SetAppID([MarshalAs(UnmanagedType.LPWStr)] string appId);
            [PreserveSig] int BeginList(out uint minSlots, ref Guid riid, out IntPtr list);
            [PreserveSig] int AppendCategory([MarshalAs(UnmanagedType.LPWStr)] string category, IntPtr items);
            [PreserveSig] int AppendKnownCategory(int category);
            [PreserveSig] int AddUserTasks(IntPtr items);
            [PreserveSig] int CommitList();
            [PreserveSig] int GetRemovedDestinations(ref Guid riid, out IntPtr items);
            [PreserveSig] int DeleteList([MarshalAs(UnmanagedType.LPWStr)] string appId);
            [PreserveSig] int AbortList();
        }

        [ComImport, Guid("77F10CF0-3DB5-4966-B520-B7C54FD35ED6"), ClassInterface(ClassInterfaceType.None)]
        internal class DestinationList { }

        // Removes the tasks and categories a program put in the Jump List of an AppUserModelID. Returns the HRESULT.
        public static int DeleteJumpList(string appId) {
            ICustomDestinationList list = (ICustomDestinationList)new DestinationList();
            try {
                return list.DeleteList(appId);
            } finally {
                if (list != null) Marshal.ReleaseComObject(list);
            }
        }
    }
}

// --- 5. DisplayRefreshNative (Display Hz, HAGS D3DKMT, PCI ReBAR, NVAPI/ADLX VRR) ---
namespace ZeroHook
{
    public sealed class DisplayModeInfo
    {
        public string DeviceName;
        public string MonitorName;
        public string AdapterName;
        public string AdapterId = "";   // PCI ID of the graphics chip this monitor is connected to (PCI\VEN_...)
        public string Connector = "";   // see ConnectorName; empty when not known
        public bool IsPrimary;
        public int Width;
        public int Height;
        public int CurrentHz;
        public int MaxHzAtRes;
        public int PreferredWidth;
        public int PreferredHeight;
        public int PreferredHz;
    }

    public sealed class GpuHagsInfo
    {
        public string AdapterName;
        public bool IsSoftware;
        public bool HwSchSupported;
        public bool HwSchEnabled;
        public bool HwSchEnabledByDefault;
    }

    // NVIDIA's own shader cache, from the driver's global settings. LimitMb: -1 unlimited, 0 not known.
    public sealed class NvShaderCacheInfo
    {
        public bool Read;
        public bool On;
        public bool IsDefaultSize;
        public long LimitMb;
    }

    public sealed class PciGpuBarInfo
    {
        public string Name;
        public string PnpDeviceId;
        public string PdoName;
        public double MaxBarMb;
        public bool ResourceFound;
        public uint CurrentLinkSpeed;
        public uint CurrentLinkWidth;
        public uint MaxLinkSpeed;
        public uint MaxLinkWidth;
    }

    public sealed class PciIntSupportInfo
    {
        public string PnpDeviceId;
        public uint SupportMask;
        public uint MaxMessages;
    }

    public sealed class CpuCoreTopoInfo
    {
        public int CoreIndex;
        public int PrimaryCpu;
        public int[] LogicalIds;
        public int[] SmtSiblings;
        public byte EfficiencyClass;
        public bool IsPCore;
        public int CcdIndex;
        public int L3CacheMB;
        public int SchedulingClass;
        public bool IsPreferredCore;
    }

    public sealed class CpuTopologyInfo
    {
        public bool Ok;
        public int ActiveGroupCount;
        public int PhysicalCoreCount;
        public int LogicalCpuCount;
        public int Group0LogicalCount;
        public ulong Group0Mask;
        public bool IsHybrid;
        public bool IsMultiCcd;
        public bool HasAsymmetricL3;
        public int CcdCount;
        public int PrimaryCcdIndex;
        public bool HasSchedulingClass;
        public int MaxSchedulingClass;
        public CpuCoreTopoInfo[] Cores;
    }

    public sealed class UsbControllerPeripheralInfo
    {
        public string PciPnpId;
        public bool HasMouse;
        public bool HasWiredMouse;
        public bool HasKeyboard;
        public bool HasController;
        public bool HasWiredController;
        // A mouse / controller on USB that isn't a keyboard's extra interface (UsbInputPathInfo.IsKeyboard)
        public bool HasRealMouse;
        public bool HasRealController;
        public bool HasAudio;
        public bool HasCamera;
        public bool HasDisk;
        public bool HasNetwork;
        public bool HasCapture;
        public bool SharedWithHighBandwidth;
        public string[] MouseNames;
        public string[] ControllerNames;
        public string[] DeviceLabels;
        public string SummaryText;
    }

    // One wired or Bluetooth mouse / controller and the way it is plugged in (PC Health Check)
    public sealed class UsbInputPathInfo
    {
        public string Tag;                      // "Mouse" or "Controller"
        public string Name;
        public bool IsBluetooth;
        public bool IsKeyboard;                 // a keyboard's extra mouse or (analog keys) gamepad interface, not a real one
        public int HubCount;                    // USB hubs between the device and its controller's root hub
        public string PciPnpId;                 // the USB host controller it ends up on
        public string ControllerName;
        public string ControllerService;
        public string ControllerCompatibleIds;  // ';'-joined
    }

    public sealed class PciUsbPathInfo
    {
        public string PnpDeviceId;
        public int BusNumber;
        public int PciDevice;
        public int PciFunction;
        public int PciHopCount;
        public string RootPortPnpId;
        public int RootPortBus;
        public int RootPortDevice;
        public int RootPortFunction;
        public string[] AncestorIds;
    }

    public sealed class UsbPortDeviceInfo
    {
        public int PortNumber;
        public string DeviceName;
        public string RoleTag;
        public string DriverKey;
        public string PnpInstanceId;
        public bool IsHub;
        public bool IsUserConnectable;
        public bool IsTypeC;
        public int SpeedCode;           // 0=Low, 1=Full, 2=High, 3=SuperSpeed, 4=SuperSpeedPlus
        public string SpeedLabel;
        public bool CapableSuperSpeed;
        public bool CapableSuperSpeedPlus;
        public bool SpeedDowngraded;
        public int PowerState;          // 1=D0, 2=D1, 3=D2, 4=D3, 0=Unknown
        public string PowerLabel;
        public int ConnectionStatus;    // 1=Connected, >1=error
        public string StatusWarning;
        public int HubDepth;            // 0=direct on root hub, 1+=through hub(s)
        public bool HubUnread;          // a hub whose ports couldn't be read: what is plugged into it is missing
        public int ReportLimitHz;       // most reports a second the device asks for (a mouse, keyboard or controller), 0=unknown
        public string ParentHubName;
    }

    public sealed class UsbHostControllerMapInfo
    {
        public string PciPnpId;
        public string ControllerName;
        public string ControllerService;
        public string ControllerCompatibleIds;
        public int TotalPorts;
        public int UserConnectablePorts;
        public int ConnectedCount;
        public int EmptyUserPorts;
        public int Usb3CapablePorts;
        public bool OpenFailed;
        public UsbPortDeviceInfo[] Devices;
    }

    public sealed class CoreParkingAcInfo
    {
        public bool Ok;
        public string SchemeGuid;
        public int MinCoresAc;
        public int MinCores1Ac;
    }

    public sealed class PciNvmeLinkInfo
    {
        public string Name;
        public string ControllerName;
        public string ServiceName;
        public PciUsbPathInfo BusPath;   // null when it can't be read
        public string PnpDeviceId;
        public uint CurrentLinkSpeed;
        public uint CurrentLinkWidth;
        public uint MaxLinkSpeed;
        public uint MaxLinkWidth;
    }

    public sealed class GpuVrrInfo
    {
        public bool Detected;
        public string Vendor;
        public string TechName;
        public bool MonitorSupportsVrr;
        public bool ActiveOnPrimary;
        public int NvVrrMode;
        public bool IsTrueGsync;
        public string DeviceName = "";  // the main screen, which these facts are about: \\.\DISPLAY1
        public int MinHz;               // the lowest refresh rate that variable refresh reaches there, while it's on; 0: not clear
        public bool StateUnknown;       // whether it's on isn't known: not readable, or several monitors that say different things
        public bool NotAsked;           // two AMD chips with drivers from different releases: AMD's library isn't asked then
        public string AskNote = "";     // for the log: how the process ended that asked AMD's library, when it gave no answer
    }

    public sealed class ProblemDeviceInfo
    {
        public string Name;
        public string DeviceID;
        public int ConfigManagerErrorCode;
        public string Service;
        public string PNPClass;
    }

    public sealed class PciInterruptSnapshot
    {
        public string[] PresentIds;
        public string[] ProblemIds;
        public PciIntSupportInfo[] Support;
        public PciUsbPathInfo[] UsbPaths;
    }

    public sealed class HidDeviceInfo
    {
        public string Name;
        public string DeviceID;
        public string[] HardwareID;
        public string[] CompatibleID;
    }

    public static class DisplayRefreshNative
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct DISPLAY_DEVICE
        {
            public int cb;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceString;
            public int StateFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceID;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceKey;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct DEVMODE
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
            public short dmSpecVersion;
            public short dmDriverVersion;
            public short dmSize;
            public short dmDriverExtra;
            public int dmFields;
            public int dmPositionX;
            public int dmPositionY;
            public int dmDisplayOrientation;
            public int dmDisplayFixedOutput;
            public short dmColor;
            public short dmDuplex;
            public short dmYResolution;
            public short dmTTOption;
            public short dmCollate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
            public short dmLogPixels;
            public int dmBitsPerPel;
            public int dmPelsWidth;
            public int dmPelsHeight;
            public int dmDisplayFlags;
            public int dmDisplayFrequency;
            public int dmICMMethod;
            public int dmICMIntent;
            public int dmMediaType;
            public int dmDitherType;
            public int dmReserved1;
            public int dmReserved2;
            public int dmPanningWidth;
            public int dmPanningHeight;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern bool EnumDisplayDevices(string lpDevice, uint iDevNum, ref DISPLAY_DEVICE lpDisplayDevice, uint dwFlags);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern bool EnumDisplaySettings(string lpszDeviceName, int iModeNum, ref DEVMODE lpDevMode);

        [StructLayout(LayoutKind.Sequential)]
        struct DISPLAYCONFIG_RATIONAL { public uint Numerator; public uint Denominator; }

        [StructLayout(LayoutKind.Sequential)]
        struct DISPLAYCONFIG_PATH_SOURCE_INFO
        {
            public D3DKMT_LUID adapterId;
            public uint id;
            public uint modeInfoIdx;
            public uint statusFlags;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct DISPLAYCONFIG_PATH_TARGET_INFO
        {
            public D3DKMT_LUID adapterId;
            public uint id;
            public uint modeInfoIdx;
            public uint outputTechnology;
            public uint rotation;
            public uint scaling;
            public DISPLAYCONFIG_RATIONAL refreshRate;
            public uint scanLineOrdering;
            public int targetAvailable;
            public uint statusFlags;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct DISPLAYCONFIG_PATH_INFO
        {
            public DISPLAYCONFIG_PATH_SOURCE_INFO sourceInfo;
            public DISPLAYCONFIG_PATH_TARGET_INFO targetInfo;
            public uint flags;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct DISPLAYCONFIG_MODE_INFO
        {
            public uint infoType;
            public uint id;
            public D3DKMT_LUID adapterId;
            public ulong u0, u1, u2, u3, u4, u5;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct DISPLAYCONFIG_DEVICE_INFO_HEADER
        {
            public uint type;
            public uint size;
            public D3DKMT_LUID adapterId;
            public uint id;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct DISPLAYCONFIG_SOURCE_DEVICE_NAME
        {
            public DISPLAYCONFIG_DEVICE_INFO_HEADER header;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string viewGdiDeviceName;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct DISPLAYCONFIG_VIDEO_SIGNAL_INFO
        {
            public ulong pixelRate;
            public DISPLAYCONFIG_RATIONAL hSyncFreq;
            public DISPLAYCONFIG_RATIONAL vSyncFreq;
            public uint activeWidth;
            public uint activeHeight;
            public uint totalWidth;
            public uint totalHeight;
            public uint videoStandard;
            public uint scanLineOrdering;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct DISPLAYCONFIG_TARGET_PREFERRED_MODE
        {
            public DISPLAYCONFIG_DEVICE_INFO_HEADER header;
            public uint width;
            public uint height;
            public DISPLAYCONFIG_VIDEO_SIGNAL_INFO targetVideoSignalInfo;
        }

        [DllImport("user32.dll")]
        static extern int GetDisplayConfigBufferSizes(uint flags, out uint numPathArrayElements, out uint numModeInfoArrayElements);

        [DllImport("user32.dll")]
        static extern int QueryDisplayConfig(uint flags, ref uint numPathArrayElements, [Out] DISPLAYCONFIG_PATH_INFO[] pathArray, ref uint numModeInfoArrayElements, [Out] DISPLAYCONFIG_MODE_INFO[] modeInfoArray, IntPtr currentTopologyId);

        [DllImport("user32.dll")]
        static extern int DisplayConfigGetDeviceInfo(ref DISPLAYCONFIG_SOURCE_DEVICE_NAME requestPacket);

        [DllImport("user32.dll")]
        static extern int DisplayConfigGetDeviceInfo(ref DISPLAYCONFIG_TARGET_PREFERRED_MODE requestPacket);

        // How a monitor is connected, from DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY
        static string ConnectorName(uint technology)
        {
            switch (technology)
            {
                case 0: return "VGA";
                case 4: return "DVI";
                case 5: return "HDMI";
                case 10: return "DisplayPort";
                case 18: return "USB-C";        // DisplayPort through USB4 / Thunderbolt
                case 6:                         // LVDS
                case 11:                        // embedded DisplayPort
                case 13:                        // embedded UDI
                case 0x80000000: return "Built-in";
                case 15: return "Wireless";     // Miracast
                case 16: return "USB graphics"; // a USB graphics adapter
                case 17: return "Virtual";
                default: return "";
            }
        }

        static Dictionary<string, List<int[]>> GetPreferredModesByDevice(Dictionary<string, string> connectors)
        {
            Dictionary<string, int> unusedCounts;
            bool unusedAll;
            return GetPreferredModesByDevice(connectors, out unusedCounts, out unusedAll);
        }

        static Dictionary<string, List<int[]>> GetPreferredModesByDevice(Dictionary<string, string> connectors, out Dictionary<string, int> activePathCounts, out bool allSourcesRead)
        {
            var map = new Dictionary<string, List<int[]>>(StringComparer.OrdinalIgnoreCase);
            activePathCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            allSourcesRead = true;
            try
            {
                const uint QDC_ONLY_ACTIVE_PATHS = 2;
                const int ERROR_INSUFFICIENT_BUFFER = 122;
                DISPLAYCONFIG_PATH_INFO[] paths = null;
                uint np = 0, nm = 0;
                for (int attempt = 0; attempt < 2; attempt++)
                {
                    if (GetDisplayConfigBufferSizes(QDC_ONLY_ACTIVE_PATHS, out np, out nm) != 0 || np == 0) { allSourcesRead = false; return map; }
                    paths = new DISPLAYCONFIG_PATH_INFO[np];
                    var modes = new DISPLAYCONFIG_MODE_INFO[nm];
                    int rc = QueryDisplayConfig(QDC_ONLY_ACTIVE_PATHS, ref np, paths, ref nm, modes, IntPtr.Zero);
                    if (rc == 0) break;
                    paths = null;
                    if (rc != ERROR_INSUFFICIENT_BUFFER) { allSourcesRead = false; return map; }
                }
                if (paths == null) { allSourcesRead = false; return map; }
                uint srcSize = (uint)Marshal.SizeOf(typeof(DISPLAYCONFIG_SOURCE_DEVICE_NAME));
                uint prefSize = (uint)Marshal.SizeOf(typeof(DISPLAYCONFIG_TARGET_PREFERRED_MODE));
                for (uint i = 0; i < np; i++)
                {
                    var src = new DISPLAYCONFIG_SOURCE_DEVICE_NAME();
                    src.header.type = 1; // DISPLAYCONFIG_DEVICE_INFO_GET_SOURCE_NAME
                    src.header.size = srcSize;
                    src.header.adapterId = paths[i].sourceInfo.adapterId;
                    src.header.id = paths[i].sourceInfo.id;
                    if (DisplayConfigGetDeviceInfo(ref src) != 0 || string.IsNullOrEmpty(src.viewGdiDeviceName)) { allSourcesRead = false; continue; }

                    int pCount;
                    activePathCounts.TryGetValue(src.viewGdiDeviceName, out pCount);
                    activePathCounts[src.viewGdiDeviceName] = pCount + 1;

                    // The same picture on two screens (duplicated): a monitor on a cable counts, not the built-in screen
                    string known;
                    if (!connectors.TryGetValue(src.viewGdiDeviceName, out known) || known.Length == 0 || known == "Built-in")
                        connectors[src.viewGdiDeviceName] = ConnectorName(paths[i].targetInfo.outputTechnology);

                    var pref = new DISPLAYCONFIG_TARGET_PREFERRED_MODE();
                    pref.header.type = 3; // DISPLAYCONFIG_DEVICE_INFO_GET_TARGET_PREFERRED_MODE
                    pref.header.size = prefSize;
                    pref.header.adapterId = paths[i].targetInfo.adapterId;
                    pref.header.id = paths[i].targetInfo.id;
                    if (DisplayConfigGetDeviceInfo(ref pref) != 0) continue;
                    if (pref.width == 0 || pref.height == 0 || pref.targetVideoSignalInfo.vSyncFreq.Denominator == 0) continue;

                    double hz = (double)pref.targetVideoSignalInfo.vSyncFreq.Numerator / pref.targetVideoSignalInfo.vSyncFreq.Denominator;
                    int prefHz = (int)Math.Round(hz);
                    if (prefHz < 20 || prefHz > 1000) continue;

                    List<int[]> entries;
                    if (!map.TryGetValue(src.viewGdiDeviceName, out entries))
                    {
                        entries = new List<int[]>();
                        map[src.viewGdiDeviceName] = entries;
                    }
                    entries.Add(new int[] { (int)pref.width, (int)pref.height, prefHz });
                }
            }
            catch { }
            return map;
        }

        public static DisplayModeInfo[] GetDisplays()
        {
            List<DisplayModeInfo> list = new List<DisplayModeInfo>();
            Dictionary<string, string> connectors = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, List<int[]>> prefMap = GetPreferredModesByDevice(connectors);
            for (uint i = 0; i < 32; i++)
            {
                DISPLAY_DEVICE dd = new DISPLAY_DEVICE();
                dd.cb = Marshal.SizeOf(dd);
                if (!EnumDisplayDevices(null, i, ref dd, 0)) break;
                if ((dd.StateFlags & 0x1) == 0) continue; // DISPLAY_DEVICE_ATTACHED_TO_DESKTOP
                DEVMODE cur = new DEVMODE();
                cur.dmSize = (short)Marshal.SizeOf(cur);
                if (!EnumDisplaySettings(dd.DeviceName, -1, ref cur)) continue; // ENUM_CURRENT_SETTINGS
                int maxHz = cur.dmDisplayFrequency;
                DEVMODE mode = new DEVMODE();
                mode.dmSize = (short)Marshal.SizeOf(mode);
                for (int m = 0; m < 4096; m++)
                {
                    if (!EnumDisplaySettings(dd.DeviceName, m, ref mode)) break;
                    if (mode.dmPelsWidth == cur.dmPelsWidth && mode.dmPelsHeight == cur.dmPelsHeight &&
                        (mode.dmDisplayFlags & 2) == (cur.dmDisplayFlags & 2) &&
                        (cur.dmBitsPerPel <= 0 || mode.dmBitsPerPel == cur.dmBitsPerPel) &&
                        mode.dmDisplayFrequency > maxHz)
                        maxHz = mode.dmDisplayFrequency;
                }
                string monName = dd.DeviceString;
                string fallbackMon = null;
                for (uint j = 0; j < 16; j++)
                {
                    DISPLAY_DEVICE mon = new DISPLAY_DEVICE();
                    mon.cb = Marshal.SizeOf(mon);
                    if (!EnumDisplayDevices(dd.DeviceName, j, ref mon, 0)) break;
                    if (string.IsNullOrEmpty(mon.DeviceString)) continue;
                    if (fallbackMon == null) fallbackMon = mon.DeviceString;
                    if ((mon.StateFlags & 0x1) != 0) { monName = mon.DeviceString; fallbackMon = null; break; }
                }
                if (fallbackMon != null) monName = fallbackMon;
                DisplayModeInfo info = new DisplayModeInfo();
                info.DeviceName = dd.DeviceName;
                info.MonitorName = monName;
                info.AdapterName = dd.DeviceString;
                info.AdapterId = dd.DeviceID ?? "";
                string plug;
                if (connectors.TryGetValue(dd.DeviceName, out plug)) info.Connector = plug;
                info.IsPrimary = (dd.StateFlags & 0x4) != 0;
                info.Width = cur.dmPelsWidth;
                info.Height = cur.dmPelsHeight;
                info.CurrentHz = cur.dmDisplayFrequency;
                info.MaxHzAtRes = maxHz;
                bool rot90 = ((cur.dmFields & 0x80) != 0) && (cur.dmDisplayOrientation == 1 || cur.dmDisplayOrientation == 3);
                List<int[]> prefEntries;
                if (prefMap.TryGetValue(dd.DeviceName, out prefEntries) && prefEntries.Count > 0)
                {
                    int[] best = null;
                    foreach (int[] e in prefEntries)
                    {
                        int ew = rot90 ? e[1] : e[0];
                        int eh = rot90 ? e[0] : e[1];
                        if (ew == cur.dmPelsWidth && eh == cur.dmPelsHeight)
                        {
                            if (best == null || e[2] > best[2]) best = e;
                        }
                    }
                    if (best == null) best = prefEntries[0];
                    info.PreferredWidth = rot90 ? best[1] : best[0];
                    info.PreferredHeight = rot90 ? best[0] : best[1];
                    info.PreferredHz = best[2];
                }
                list.Add(info);
            }
            return list.ToArray();
        }

        // --- Live HAGS status via D3DKMT (dxgkrnl.sys KMTQAITYPE_WDDM_2_7_CAPS) ---
        [StructLayout(LayoutKind.Sequential)]
        struct D3DKMT_LUID { public uint LowPart; public int HighPart; }

        [StructLayout(LayoutKind.Sequential)]
        struct D3DKMT_ADAPTERINFO
        {
            public uint hAdapter;
            public D3DKMT_LUID AdapterLuid;
            public uint NumOfSources;
            public int bPresentMoveRegionsPreferred;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct D3DKMT_ENUMADAPTERS2
        {
            public uint NumAdapters;
            public IntPtr pAdapters;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct D3DKMT_QUERYADAPTERINFO
        {
            public uint hAdapter;
            public uint Type;
            public IntPtr pPrivateDriverData;
            public uint PrivateDriverDataSize;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct D3DKMT_CLOSEADAPTER { public uint hAdapter; }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct D3DKMT_ADAPTERREGISTRYINFO
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string AdapterString;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string BiosString;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string DacType;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string ChipType;
        }

        [DllImport("gdi32.dll")] static extern int D3DKMTEnumAdapters2(ref D3DKMT_ENUMADAPTERS2 arg);
        [DllImport("gdi32.dll")] static extern int D3DKMTQueryAdapterInfo(ref D3DKMT_QUERYADAPTERINFO arg);
        [DllImport("gdi32.dll")] static extern int D3DKMTCloseAdapter(ref D3DKMT_CLOSEADAPTER arg);

        public static GpuHagsInfo[] GetGpuHags()
        {
            List<GpuHagsInfo> list = new List<GpuHagsInfo>();
            D3DKMT_ENUMADAPTERS2 ea = new D3DKMT_ENUMADAPTERS2();
            if (D3DKMTEnumAdapters2(ref ea) != 0 || ea.NumAdapters == 0) return list.ToArray();
            if (ea.NumAdapters > 128) ea.NumAdapters = 128;
            uint allocAdapters = ea.NumAdapters;
            int sz = Marshal.SizeOf(typeof(D3DKMT_ADAPTERINFO));
            ea.pAdapters = Marshal.AllocHGlobal(sz * (int)allocAdapters);
            try
            {
                if (D3DKMTEnumAdapters2(ref ea) != 0) return list.ToArray();
                uint count = ea.NumAdapters <= allocAdapters ? ea.NumAdapters : allocAdapters;
                int regSz = Marshal.SizeOf(typeof(D3DKMT_ADAPTERREGISTRYINFO));
                byte[] zeroReg = new byte[regSz];
                IntPtr p4 = IntPtr.Zero;
                IntPtr pReg = IntPtr.Zero;
                uint closedCount = 0;
                try
                {
                    p4 = Marshal.AllocHGlobal(4);
                    pReg = Marshal.AllocHGlobal(regSz);
                    for (uint i = 0; i < count; i++)
                    {
                        D3DKMT_ADAPTERINFO ai = (D3DKMT_ADAPTERINFO)Marshal.PtrToStructure(IntPtr.Add(ea.pAdapters, (int)i * sz), typeof(D3DKMT_ADAPTERINFO));
                        try
                        {
                            Marshal.WriteInt32(p4, 0);
                            D3DKMT_QUERYADAPTERINFO qType = new D3DKMT_QUERYADAPTERINFO { hAdapter = ai.hAdapter, Type = 15, pPrivateDriverData = p4, PrivateDriverDataSize = 4 };
                            bool isSw = false;
                            if (D3DKMTQueryAdapterInfo(ref qType) == 0)
                            {
                                uint aType = (uint)Marshal.ReadInt32(p4);
                                isSw = (aType & 4u) != 0; // SoftwareDevice
                            }

                            string name = "";
                            Marshal.Copy(zeroReg, 0, pReg, regSz);
                            D3DKMT_QUERYADAPTERINFO qReg = new D3DKMT_QUERYADAPTERINFO { hAdapter = ai.hAdapter, Type = 8, pPrivateDriverData = pReg, PrivateDriverDataSize = (uint)regSz };
                            if (D3DKMTQueryAdapterInfo(ref qReg) == 0)
                            {
                                D3DKMT_ADAPTERREGISTRYINFO ri = (D3DKMT_ADAPTERREGISTRYINFO)Marshal.PtrToStructure(pReg, typeof(D3DKMT_ADAPTERREGISTRYINFO));
                                name = ri.AdapterString ?? "";
                            }

                            Marshal.WriteInt32(p4, 0);
                            D3DKMT_QUERYADAPTERINFO q27 = new D3DKMT_QUERYADAPTERINFO { hAdapter = ai.hAdapter, Type = 70, pPrivateDriverData = p4, PrivateDriverDataSize = 4 };
                            if (D3DKMTQueryAdapterInfo(ref q27) == 0)
                            {
                                uint caps = (uint)Marshal.ReadInt32(p4);
                                GpuHagsInfo hi = new GpuHagsInfo();
                                hi.AdapterName = name.Trim();
                                hi.IsSoftware = isSw;
                                hi.HwSchSupported = (caps & 1u) != 0;
                                hi.HwSchEnabled = (caps & 2u) != 0;
                                hi.HwSchEnabledByDefault = (caps & 4u) != 0;
                                list.Add(hi);
                            }
                        }
                        finally
                        {
                            closedCount = i + 1;
                            D3DKMT_CLOSEADAPTER cl = new D3DKMT_CLOSEADAPTER { hAdapter = ai.hAdapter };
                            D3DKMTCloseAdapter(ref cl);
                        }
                    }
                }
                finally
                {
                    for (uint rem = closedCount; rem < count; rem++)
                    {
                        try
                        {
                            D3DKMT_ADAPTERINFO aiRem = (D3DKMT_ADAPTERINFO)Marshal.PtrToStructure(IntPtr.Add(ea.pAdapters, (int)rem * sz), typeof(D3DKMT_ADAPTERINFO));
                            D3DKMT_CLOSEADAPTER clRem = new D3DKMT_CLOSEADAPTER { hAdapter = aiRem.hAdapter };
                            D3DKMTCloseAdapter(ref clRem);
                        }
                        catch { }
                    }
                    if (p4 != IntPtr.Zero) Marshal.FreeHGlobal(p4);
                    if (pReg != IntPtr.Zero) Marshal.FreeHGlobal(pReg);
                }
            }
            finally
            {
                Marshal.FreeHGlobal(ea.pAdapters);
            }
            return list.ToArray();
        }

        // --- PCI GPU Memory BAR sizes via SetupAPI + kernel PnP ResourceMap (no WMI) ---
        static readonly Guid GUID_DEVCLASS_DISPLAY = new Guid("4d36e968-e325-11ce-bfc1-08002be10318");
        static readonly UIntPtr HKEY_LOCAL_MACHINE = new UIntPtr(0x80000002u);

        [StructLayout(LayoutKind.Sequential)]
        struct SP_DEVINFO_DATA
        {
            public uint cbSize;
            public Guid ClassGuid;
            public uint DevInst;
            public IntPtr Reserved;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct DEVPROPKEY
        {
            public Guid fmtid;
            public uint pid;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct SP_DEVICE_INTERFACE_DATA
        {
            public uint cbSize;
            public Guid InterfaceClassGuid;
            public uint Flags;
            public IntPtr Reserved;
        }

        static readonly Guid GUID_PCI_DEVPROP = new Guid("3ab22e31-8264-4b4e-9af5-a8d2d8e33e62");
        static readonly Guid GUID_DEVCLASS_SCSIADAPTER = new Guid("4d36e97b-e325-11ce-bfc1-08002be10318");
        static readonly Guid GUID_DEVCLASS_USB = new Guid("36fc9e60-c465-11cf-8056-444553540000");
        static readonly Guid GUID_DEVCLASS_HIDCLASS = new Guid("745a17a0-74d3-11d0-b6fe-00a0c90f57da");
        static readonly Guid GUID_DEVINTERFACE_USB_HUB = new Guid("f18a0e88-c30c-11d0-8815-00a0c906bed8");
        static readonly Guid GUID_DEVPROP_POWER_FMT = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0");

        [DllImport("cfgmgr32.dll")]
        static extern int CM_Get_Child(out uint child, uint devInst, uint flags);

        [DllImport("cfgmgr32.dll")]
        static extern int CM_Get_Sibling(out uint sibling, uint devInst, uint flags);

        [DllImport("cfgmgr32.dll")]
        static extern int CM_Get_Parent(out uint parent, uint devInst, uint flags);

        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
        static extern int CM_Get_Device_IDW(uint devInst, System.Text.StringBuilder buffer, int bufferLen, uint flags);

        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
        static extern int CM_Get_DevNode_Registry_PropertyW(uint devInst, uint property, out uint regDataType, byte[] buffer, ref uint length, uint flags);

        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
        static extern int CM_Get_DevNode_PropertyW(uint devInst, ref DEVPROPKEY propertyKey, out uint propertyType, byte[] propertyBuffer, ref uint propertyBufferSize, uint flags);

        [DllImport("cfgmgr32.dll")]
        static extern int CM_Get_DevNode_Status(out uint status, out uint problemNumber, uint devInst, uint flags);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool GetLogicalProcessorInformationEx(int relationshipType, IntPtr buffer, ref uint returnedLength);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool GetSystemCpuSetInformation(IntPtr information, uint bufferLength, out uint returnedLength, IntPtr process, uint flags);

        [DllImport("kernel32.dll")]
        static extern IntPtr LocalFree(IntPtr hMem);

        [DllImport("kernel32.dll")]
        public static extern ulong GetTickCount64();

        [DllImport("powrprof.dll")]
        static extern uint PowerGetActiveScheme(IntPtr userRootPowerKey, out IntPtr activePolicyGuid);

        [DllImport("powrprof.dll")]
        static extern uint PowerReadACValueIndex(IntPtr rootPowerKey, ref Guid schemeGuid, ref Guid subGroupOfPowerSettingsGuid, ref Guid powerSettingGuid, out uint acValueIndex);

        [DllImport("powrprof.dll")]
        static extern uint PowerGetActualOverlayScheme(out Guid mode);

        // SYSTEM_POWER_STATUS: 12 bytes, the first one is 0 on battery and 1 with mains power
        [DllImport("kernel32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool GetSystemPowerStatus([Out] byte[] status);
        static bool OnBattery() { byte[] s = new byte[12]; return GetSystemPowerStatus(s) && s[0] == 0; }

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern IntPtr SetupDiGetClassDevsW(ref Guid ClassGuid, string Enumerator, IntPtr hwndParent, uint Flags);

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern IntPtr SetupDiGetClassDevsW(IntPtr ClassGuid, string Enumerator, IntPtr hwndParent, uint Flags);

        [DllImport("setupapi.dll", SetLastError = true)]
        static extern bool SetupDiEnumDeviceInfo(IntPtr DeviceInfoSet, uint MemberIndex, ref SP_DEVINFO_DATA DeviceInfoData);

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool SetupDiGetDeviceRegistryPropertyW(IntPtr DeviceInfoSet, ref SP_DEVINFO_DATA DeviceInfoData, uint Property, out uint PropertyRegDataType, byte[] PropertyBuffer, uint PropertyBufferSize, out uint RequiredSize);

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool SetupDiGetDevicePropertyW(IntPtr DeviceInfoSet, ref SP_DEVINFO_DATA DeviceInfoData, ref DEVPROPKEY PropertyKey, out uint PropertyType, byte[] PropertyBuffer, uint PropertyBufferSize, out uint RequiredSize, uint Flags);

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool SetupDiGetDeviceInstanceIdW(IntPtr DeviceInfoSet, ref SP_DEVINFO_DATA DeviceInfoData, System.Text.StringBuilder DeviceInstanceId, uint DeviceInstanceIdSize, out uint RequiredSize);

        [DllImport("setupapi.dll", SetLastError = true)]
        static extern bool SetupDiDestroyDeviceInfoList(IntPtr DeviceInfoSet);

        [DllImport("setupapi.dll", SetLastError = true)]
        static extern bool SetupDiEnumDeviceInterfaces(IntPtr DeviceInfoSet, IntPtr DeviceInfoData, ref Guid InterfaceClassGuid, uint MemberIndex, ref SP_DEVICE_INTERFACE_DATA DeviceInterfaceData);

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool SetupDiGetDeviceInterfaceDetailW(IntPtr DeviceInfoSet, ref SP_DEVICE_INTERFACE_DATA DeviceInterfaceData, IntPtr DeviceInterfaceDetailData, uint DeviceInterfaceDetailDataSize, out uint RequiredSize, ref SP_DEVINFO_DATA DeviceInfoData);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern IntPtr CreateFileW(string lpFileName, uint dwDesiredAccess, uint dwShareMode, IntPtr lpSecurityAttributes, uint dwCreationDisposition, uint dwFlagsAndAttributes, IntPtr hTemplateFile);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool DeviceIoControl(IntPtr hDevice, uint dwIoControlCode, byte[] lpInBuffer, uint nInBufferSize, byte[] lpOutBuffer, uint nOutBufferSize, out uint lpBytesReturned, IntPtr lpOverlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool CloseHandle(IntPtr hObject);

        static uint GetPciDevUint32(IntPtr h, ref SP_DEVINFO_DATA d, uint pid)
        {
            DEVPROPKEY k = new DEVPROPKEY();
            k.fmtid = GUID_PCI_DEVPROP;
            k.pid = pid;
            uint pType = 0, req = 0;
            byte[] buf = new byte[16];
            if (SetupDiGetDevicePropertyW(h, ref d, ref k, out pType, buf, (uint)buf.Length, out req, 0) && req >= 4)
                return BitConverter.ToUInt32(buf, 0);
            return 0;
        }

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
        static extern int RegOpenKeyExW(UIntPtr hKey, string lpSubKey, uint ulOptions, uint samDesired, out IntPtr phkResult);

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
        static extern int RegQueryValueExW(IntPtr hKey, string lpValueName, IntPtr lpReserved, out uint lpType, byte[] lpData, ref uint lpcbData);

        [DllImport("advapi32.dll")]
        static extern int RegCloseKey(IntPtr hKey);

        static string GetDevStrProp(IntPtr h, ref SP_DEVINFO_DATA d, uint prop)
        {
            uint dt = 0, req = 0;
            byte[] buf = new byte[1024];
            if (SetupDiGetDeviceRegistryPropertyW(h, ref d, prop, out dt, buf, (uint)buf.Length, out req) && req >= 2)
                return System.Text.Encoding.Unicode.GetString(buf, 0, ((int)Math.Min(req, (uint)buf.Length)) & ~1).TrimEnd('\0');
            if (req > (uint)buf.Length && req <= 65536u)
            {
                buf = new byte[req];
                if (SetupDiGetDeviceRegistryPropertyW(h, ref d, prop, out dt, buf, (uint)buf.Length, out req) && req >= 2)
                    return System.Text.Encoding.Unicode.GetString(buf, 0, ((int)Math.Min(req, (uint)buf.Length)) & ~1).TrimEnd('\0');
            }
            return "";
        }

        static string[] GetDevMultiStrProp(IntPtr h, ref SP_DEVINFO_DATA d, uint prop)
        {
            uint dt = 0, req = 0;
            byte[] buf = new byte[2048];
            bool ok = SetupDiGetDeviceRegistryPropertyW(h, ref d, prop, out dt, buf, (uint)buf.Length, out req);
            if (!ok && req > (uint)buf.Length && req <= 65536u)
            {
                buf = new byte[req];
                ok = SetupDiGetDeviceRegistryPropertyW(h, ref d, prop, out dt, buf, (uint)buf.Length, out req);
            }
            if (!ok || req < 2) return new string[0];
            string raw = System.Text.Encoding.Unicode.GetString(buf, 0, ((int)Math.Min(req, (uint)buf.Length)) & ~1);
            return raw.Split(new char[] { '\0' }, StringSplitOptions.RemoveEmptyEntries);
        }

        // Fast native replacement for Win32_PnPEntity WHERE PNPClass = 'HIDClass' AND Present = TRUE (~2 ms vs 300-500 ms WMI).
        public static HidDeviceInfo[] GetPresentHidDevices()
        {
            List<HidDeviceInfo> list = new List<HidDeviceInfo>();
            Guid g = GUID_DEVCLASS_HIDCLASS;
            IntPtr h = SetupDiGetClassDevsW(ref g, null, IntPtr.Zero, 2); // DIGCF_PRESENT
            if (h == IntPtr.Zero || h == new IntPtr(-1)) return list.ToArray();
            try
            {
                SP_DEVINFO_DATA d = new SP_DEVINFO_DATA();
                d.cbSize = (uint)Marshal.SizeOf(d);
                System.Text.StringBuilder sb = new System.Text.StringBuilder(512);
                for (uint i = 0; SetupDiEnumDeviceInfo(h, i, ref d); i++)
                {
                    sb.Clear();
                    uint req;
                    if (!SetupDiGetDeviceInstanceIdW(h, ref d, sb, (uint)sb.Capacity, out req) || sb.Length == 0) continue;
                    string friendly = GetDevStrProp(h, ref d, 12).Trim(); // SPDRP_FRIENDLYNAME
                    string desc = GetDevStrProp(h, ref d, 0).Trim();      // SPDRP_DEVICEDESC
                    HidDeviceInfo item = new HidDeviceInfo();
                    item.DeviceID = sb.ToString();
                    item.Name = !string.IsNullOrEmpty(friendly) ? friendly : desc;
                    item.HardwareID = GetDevMultiStrProp(h, ref d, 1);    // SPDRP_HARDWAREID
                    item.CompatibleID = GetDevMultiStrProp(h, ref d, 2);  // SPDRP_COMPATIBLEIDS
                    list.Add(item);
                }
            }
            finally
            {
                SetupDiDestroyDeviceInfoList(h);
            }
            return list.ToArray();
        }

        static byte[] ReadRegRawBytes(IntPtr hKey, string valName)
        {
            uint typ = 0, cb = 0;
            int rc = RegQueryValueExW(hKey, valName, IntPtr.Zero, out typ, null, ref cb);
            if (rc != 0 || cb == 0 || cb > 65536) return null;
            byte[] buf = new byte[cb];
            rc = RegQueryValueExW(hKey, valName, IntPtr.Zero, out typ, buf, ref cb);
            return (rc == 0) ? buf : null;
        }

        static double ParseMaxBarMb(byte[] raw)
        {
            if (raw == null || raw.Length < 32) return 0;
            uint fullCount = BitConverter.ToUInt32(raw, 0);
            int off = 4;
            int stride = Environment.Is64BitOperatingSystem ? 20 : 16; // CM_PARTIAL_RESOURCE_DESCRIPTOR (wdm.h pshpack4)
            double maxMb = 0;
            for (uint f = 0; f < fullCount && off + 16 <= raw.Length; f++)
            {
                uint pCount = BitConverter.ToUInt32(raw, off + 12);
                off += 16;
                for (uint p = 0; p < pCount && off + stride <= raw.Length; p++)
                {
                    byte rType = raw[off];
                    ushort flags = BitConverter.ToUInt16(raw, off + 2);
                    uint len32 = BitConverter.ToUInt32(raw, off + 12);
                    ulong lenBytes = len32;
                    if (rType == 7) // CmResourceTypeMemoryLarge
                    {
                        if ((flags & 0x0200) != 0) lenBytes = (ulong)len32 << 8;       // CM_RESOURCE_MEMORY_LARGE_40
                        else if ((flags & 0x0400) != 0) lenBytes = (ulong)len32 << 16; // CM_RESOURCE_MEMORY_LARGE_48
                        else if ((flags & 0x0800) != 0) lenBytes = (ulong)len32 << 32; // CM_RESOURCE_MEMORY_LARGE_64
                    }
                    if (rType == 3 || rType == 7)
                    {
                        double mb = lenBytes / (1024.0 * 1024.0);
                        if (mb > maxMb) maxMb = mb;
                    }
                    int step = stride;
                    if (rType == 5) // CmResourceTypeDeviceSpecific: trailing DataSize bytes
                    {
                        uint extra = BitConverter.ToUInt32(raw, off + 4);
                        if (extra <= (uint)(raw.Length - off - stride)) step += (int)extra;
                        else return maxMb;
                    }
                    off += step;
                }
            }
            return maxMb;
        }

        // Radeon cards from the RX 5000 series on (and Vega) and Intel Arc have a PCIe switch of their own between the slot
        // and the graphics chip. The chip's link is the one inside the card then and says nothing about the slot: that link
        // belongs to the switch's upper port. ids: the chip and the devices above it, nearest first. Returns the index of
        // that port, 0 without such a switch (the chip's link is the slot's), -1 for a switch whose upper port isn't there.
        public static int FindCardSlotPort(string[] ids)
        {
            if (ids == null || ids.Length < 2) return 0;
            if (IsPciId(ids[0], "VEN_1002&"))
            {
                if (IsPciId(ids[1], "VEN_1002&DEV_1479")) return (ids.Length > 2 && IsPciId(ids[2], "VEN_1002&DEV_1478")) ? 2 : -1;
                if (IsPciId(ids[1], "VEN_1022&DEV_1471")) return (ids.Length > 2 && IsPciId(ids[2], "VEN_1022&DEV_1470")) ? 2 : -1;
                return 0;
            }
            // Arc's switch has other IDs with every series: two Intel ports with one more port above them. Graphics built
            // into the CPU sit right below the PC's root, and a chip without a switch below a root port.
            if (IsPciId(ids[0], "VEN_8086&") && ids.Length > 3 && IsPciId(ids[1], "VEN_8086&") && IsPciId(ids[2], "VEN_8086&") && IsPciId(ids[3], "VEN_")) return 2;
            return 0;
        }

        static bool IsPciId(string id, string start)
        {
            return id != null && id.StartsWith("PCI\\" + start, StringComparison.OrdinalIgnoreCase);
        }

        // Puts the slot's link in place of the chip's on such a card. Windows hasn't given the link of a port on the PCs seen
        // so far: all four stay 0 then, "not known", because the chip's own numbers would be wrong.
        static void UseCardSlotLink(PciGpuBarInfo info, uint devInst)
        {
            List<string> ids = new List<string>();
            List<uint> insts = new List<uint>();
            ids.Add(info.PnpDeviceId);
            insts.Add(devInst);
            System.Text.StringBuilder sb = new System.Text.StringBuilder(512);
            uint cur = devInst;
            for (int hop = 0; hop < 3; hop++)
            {
                uint par;
                if (CM_Get_Parent(out par, cur, 0) != 0) break;
                sb.Clear();
                if (CM_Get_Device_IDW(par, sb, sb.Capacity, 0) != 0) break;
                ids.Add(sb.ToString());
                insts.Add(par);
                cur = par;
            }
            int port = FindCardSlotPort(ids.ToArray());
            if (port == 0) return;
            uint curS = 0, curW = 0, maxS = 0, maxW = 0;
            if (port > 0)
            {
                curS = GetPciNodeUint32(insts[port], 9);
                curW = GetPciNodeUint32(insts[port], 10);
                maxS = GetPciNodeUint32(insts[port], 11);
                maxW = GetPciNodeUint32(insts[port], 12);
            }
            bool known = curW > 0 && maxW > 0;
            info.CurrentLinkSpeed = known ? curS : 0;
            info.CurrentLinkWidth = known ? curW : 0;
            info.MaxLinkSpeed = known ? maxS : 0;
            info.MaxLinkWidth = known ? maxW : 0;
        }

        // GetPciDevUint32 for a device that isn't in a device list
        static uint GetPciNodeUint32(uint devInst, uint pid)
        {
            DEVPROPKEY k = new DEVPROPKEY();
            k.fmtid = GUID_PCI_DEVPROP;
            k.pid = pid;
            uint pt = 0, len = 16;
            byte[] buf = new byte[16];
            if (CM_Get_DevNode_PropertyW(devInst, ref k, out pt, buf, ref len, 0) == 0 && len >= 4) return BitConverter.ToUInt32(buf, 0);
            return 0;
        }

        public static PciGpuBarInfo[] GetPciGpuBars()
        {
            List<PciGpuBarInfo> list = new List<PciGpuBarInfo>();
            Guid g = GUID_DEVCLASS_DISPLAY;
            IntPtr h = SetupDiGetClassDevsW(ref g, "PCI", IntPtr.Zero, 2); // DIGCF_PRESENT
            if (h == IntPtr.Zero || h == new IntPtr(-1)) return list.ToArray();
            IntPtr hKey = IntPtr.Zero;
            try
            {
                if (RegOpenKeyExW(HKEY_LOCAL_MACHINE, @"HARDWARE\RESOURCEMAP\PnP Manager\PnpManager", 0, 0x20019u, out hKey) != 0)
                    hKey = IntPtr.Zero;
                SP_DEVINFO_DATA d = new SP_DEVINFO_DATA();
                d.cbSize = (uint)Marshal.SizeOf(d);
                System.Text.StringBuilder sb = new System.Text.StringBuilder(512);
                for (uint i = 0; SetupDiEnumDeviceInfo(h, i, ref d); i++)
                {
                    uint dnStatus = 0, dnProblem = 0;
                    if (CM_Get_DevNode_Status(out dnStatus, out dnProblem, d.DevInst, 0) != 0 ||
                        (dnStatus & 0x00000008u) == 0 || (dnStatus & 0x00000400u) != 0) continue;
                    sb.Clear();
                    uint req;
                    string pnp = SetupDiGetDeviceInstanceIdW(h, ref d, sb, (uint)sb.Capacity, out req) ? sb.ToString() : "";
                    string desc = GetDevStrProp(h, ref d, 0); // SPDRP_DEVICEDESC
                    string pdo = GetDevStrProp(h, ref d, 14); // SPDRP_PHYSICAL_DEVICE_OBJECT_NAME
                    PciGpuBarInfo info = new PciGpuBarInfo();
                    info.Name = desc.Trim();
                    info.PnpDeviceId = pnp;
                    info.PdoName = pdo;
                    info.MaxBarMb = 0;
                    info.ResourceFound = false;
                    info.CurrentLinkSpeed = GetPciDevUint32(h, ref d, 9);
                    info.CurrentLinkWidth = GetPciDevUint32(h, ref d, 10);
                    info.MaxLinkSpeed = GetPciDevUint32(h, ref d, 11);
                    info.MaxLinkWidth = GetPciDevUint32(h, ref d, 12);
                    UseCardSlotLink(info, d.DevInst);
                    if (hKey != IntPtr.Zero && !string.IsNullOrEmpty(pdo))
                    {
                        byte[] raw = ReadRegRawBytes(hKey, pdo + ".Translated");
                        if (raw == null) raw = ReadRegRawBytes(hKey, pdo + ".Raw");
                        if (raw != null)
                        {
                            info.ResourceFound = true;
                            info.MaxBarMb = ParseMaxBarMb(raw);
                        }
                    }
                    list.Add(info);
                }
            }
            finally
            {
                if (hKey != IntPtr.Zero) RegCloseKey(hKey);
                SetupDiDestroyDeviceInfoList(h);
            }
            return list.ToArray();
        }

        public static string[] GetPresentPciIds()
        {
            return GetPresentPciIds(false);
        }

        public static string[] GetPresentPciIds(bool includeProblem)
        {
            List<string> list = new List<string>();
            IntPtr h = SetupDiGetClassDevsW(IntPtr.Zero, "PCI", IntPtr.Zero, 6); // DIGCF_PRESENT | DIGCF_ALLCLASSES
            if (h == IntPtr.Zero || h == new IntPtr(-1)) return list.ToArray();
            try
            {
                SP_DEVINFO_DATA d = new SP_DEVINFO_DATA();
                d.cbSize = (uint)Marshal.SizeOf(d);
                System.Text.StringBuilder sb = new System.Text.StringBuilder(512);
                for (uint i = 0; SetupDiEnumDeviceInfo(h, i, ref d); i++)
                {
                    if (!includeProblem)
                    {
                        uint st = 0, prob = 0;
                        if (CM_Get_DevNode_Status(out st, out prob, d.DevInst, 0) != 0 ||
                            (st & 0x00000008u) == 0 || (st & 0x00000400u) != 0) continue; // DN_STARTED && !DN_HAS_PROBLEM
                    }
                    sb.Clear();
                    uint req;
                    if (SetupDiGetDeviceInstanceIdW(h, ref d, sb, (uint)sb.Capacity, out req) && sb.Length > 0)
                        list.Add(sb.ToString());
                }
            }
            finally
            {
                SetupDiDestroyDeviceInfoList(h);
            }
            return list.ToArray();
        }

        // Single-pass PCI enumeration returning present healthy PCI IDs, present problem PCI IDs,
        // PCI interrupt support capabilities, and (optionally) USB host controller PCI paths.
        public static PciInterruptSnapshot GetPciInterruptSnapshot()
        {
            return GetPciInterruptSnapshot(true);
        }

        public static PciInterruptSnapshot GetPciInterruptSnapshot(bool includeUsbPaths)
        {
            PciInterruptSnapshot snap = new PciInterruptSnapshot();
            List<string> present = new List<string>();
            List<string> problem = new List<string>();
            List<PciIntSupportInfo> support = new List<PciIntSupportInfo>();
            List<PciUsbPathInfo> usbPaths = new List<PciUsbPathInfo>();
            IntPtr h = SetupDiGetClassDevsW(IntPtr.Zero, "PCI", IntPtr.Zero, 6); // DIGCF_PRESENT | DIGCF_ALLCLASSES
            if (h != IntPtr.Zero && h != new IntPtr(-1))
            {
                try
                {
                    SP_DEVINFO_DATA d = new SP_DEVINFO_DATA();
                    d.cbSize = (uint)Marshal.SizeOf(d);
                    System.Text.StringBuilder sb = new System.Text.StringBuilder(512);
                    for (uint i = 0; SetupDiEnumDeviceInfo(h, i, ref d); i++)
                    {
                        uint st = 0, prob = 0;
                        bool isHealthy = (CM_Get_DevNode_Status(out st, out prob, d.DevInst, 0) == 0 &&
                                          (st & 0x00000008u) != 0 && (st & 0x00000400u) == 0);
                        uint mask = GetPciDevUint32(h, ref d, 14); // DEVPKEY_PciDevice_InterruptSupport
                        sb.Clear();
                        uint req;
                        if (!SetupDiGetDeviceInstanceIdW(h, ref d, sb, (uint)sb.Capacity, out req) || sb.Length == 0) continue;
                        string id = sb.ToString();
                        if (isHealthy) present.Add(id);
                        else problem.Add(id);
                        if (mask != 0)
                        {
                            PciIntSupportInfo item = new PciIntSupportInfo();
                            item.PnpDeviceId = id;
                            item.SupportMask = mask;
                            item.MaxMessages = GetPciDevUint32(h, ref d, 15); // DEVPKEY_PciDevice_InterruptMessageMaximum
                            support.Add(item);
                        }
                        if (includeUsbPaths && d.ClassGuid == GUID_DEVCLASS_USB)
                        {
                            usbPaths.Add(BuildPciUsbPathInfo(d.DevInst, id, sb));
                        }
                    }
                }
                finally
                {
                    SetupDiDestroyDeviceInfoList(h);
                }
            }
            snap.PresentIds = present.ToArray();
            snap.ProblemIds = problem.ToArray();
            snap.Support = support.ToArray();
            snap.UsbPaths = usbPaths.ToArray();
            return snap;
        }

        // Fast native replacement for Win32_PnPEntity WHERE ConfigManagerErrorCode <> 0 (PCI and ACPI devices only).
        public static ProblemDeviceInfo[] GetProblemPciAcpiDevices()
        {
            List<ProblemDeviceInfo> list = new List<ProblemDeviceInfo>();
            string[] enums = new string[] { "PCI", "ACPI" };
            System.Text.StringBuilder sb = new System.Text.StringBuilder(512);
            for (int ei = 0; ei < enums.Length; ei++)
            {
                IntPtr h = SetupDiGetClassDevsW(IntPtr.Zero, enums[ei], IntPtr.Zero, 6); // DIGCF_PRESENT | DIGCF_ALLCLASSES
                if (h == IntPtr.Zero || h == new IntPtr(-1)) continue;
                try
                {
                    SP_DEVINFO_DATA d = new SP_DEVINFO_DATA();
                    d.cbSize = (uint)Marshal.SizeOf(d);
                    for (uint i = 0; SetupDiEnumDeviceInfo(h, i, ref d); i++)
                    {
                        uint st = 0, prob = 0;
                        if (CM_Get_DevNode_Status(out st, out prob, d.DevInst, 0) != 0) continue;
                        if ((st & 0x00000400u) == 0 || prob == 0) continue; // DN_HAS_PROBLEM
                        sb.Clear();
                        uint req;
                        string id = SetupDiGetDeviceInstanceIdW(h, ref d, sb, (uint)sb.Capacity, out req) ? sb.ToString() : "";
                        string friendly = GetDevStrProp(h, ref d, 12).Trim();
                        string desc = GetDevStrProp(h, ref d, 0).Trim();
                        string svc = GetDevStrProp(h, ref d, 4).Trim();
                        string pnpClass = GetDevStrProp(h, ref d, 7).Trim(); // SPDRP_CLASS
                        ProblemDeviceInfo item = new ProblemDeviceInfo();
                        item.Name = !string.IsNullOrEmpty(friendly) ? friendly : desc;
                        item.DeviceID = id;
                        item.ConfigManagerErrorCode = unchecked((int)prob);
                        item.Service = svc;
                        item.PNPClass = pnpClass;
                        list.Add(item);
                    }
                }
                finally
                {
                    SetupDiDestroyDeviceInfoList(h);
                }
            }
            return list.ToArray();
        }

        public static PciIntSupportInfo[] GetPciInterruptSupport()
        {
            List<PciIntSupportInfo> list = new List<PciIntSupportInfo>();
            IntPtr h = SetupDiGetClassDevsW(IntPtr.Zero, "PCI", IntPtr.Zero, 6); // DIGCF_PRESENT | DIGCF_ALLCLASSES
            if (h == IntPtr.Zero || h == new IntPtr(-1)) return list.ToArray();
            try
            {
                SP_DEVINFO_DATA d = new SP_DEVINFO_DATA();
                d.cbSize = (uint)Marshal.SizeOf(d);
                System.Text.StringBuilder sb = new System.Text.StringBuilder(512);
                for (uint i = 0; SetupDiEnumDeviceInfo(h, i, ref d); i++)
                {
                    uint mask = GetPciDevUint32(h, ref d, 14); // DEVPKEY_PciDevice_InterruptSupport
                    if (mask == 0) continue;
                    sb.Clear();
                    uint req;
                    if (SetupDiGetDeviceInstanceIdW(h, ref d, sb, (uint)sb.Capacity, out req) && sb.Length > 0)
                    {
                        PciIntSupportInfo item = new PciIntSupportInfo();
                        item.PnpDeviceId = sb.ToString();
                        item.SupportMask = mask;
                        item.MaxMessages = GetPciDevUint32(h, ref d, 15); // DEVPKEY_PciDevice_InterruptMessageMaximum
                        list.Add(item);
                    }
                }
            }
            finally
            {
                SetupDiDestroyDeviceInfoList(h);
            }
            return list.ToArray();
        }

        public static PciNvmeLinkInfo[] GetPciNvmeLinks()
        {
            List<PciNvmeLinkInfo> list = new List<PciNvmeLinkInfo>();
            Guid g = GUID_DEVCLASS_SCSIADAPTER;
            IntPtr h = SetupDiGetClassDevsW(ref g, "PCI", IntPtr.Zero, 2); // DIGCF_PRESENT
            if (h == IntPtr.Zero || h == new IntPtr(-1)) return list.ToArray();
            try
            {
                SP_DEVINFO_DATA d = new SP_DEVINFO_DATA();
                d.cbSize = (uint)Marshal.SizeOf(d);
                System.Text.StringBuilder sb = new System.Text.StringBuilder(512);
                for (uint i = 0; SetupDiEnumDeviceInfo(h, i, ref d); i++)
                {
                    uint dnStatus = 0, dnProblem = 0;
                    if (CM_Get_DevNode_Status(out dnStatus, out dnProblem, d.DevInst, 0) != 0 ||
                        (dnStatus & 0x00000008u) == 0 || (dnStatus & 0x00000400u) != 0) continue;
                    string desc = GetDevStrProp(h, ref d, 0).Trim(); // SPDRP_DEVICEDESC
                    string svc = GetDevStrProp(h, ref d, 4).Trim();  // SPDRP_SERVICE
                    bool isNvme = (svc.IndexOf("nvme", StringComparison.OrdinalIgnoreCase) >= 0) ||
                                  (desc.IndexOf("NVM Express", StringComparison.OrdinalIgnoreCase) >= 0) ||
                                  (desc.IndexOf("NVMe", StringComparison.OrdinalIgnoreCase) >= 0);
                    if (!isNvme) continue;

                    uint curW = GetPciDevUint32(h, ref d, 10);
                    uint maxW = GetPciDevUint32(h, ref d, 12);
                    if (curW == 0 || maxW == 0) continue;

                    sb.Clear();
                    uint req;
                    string pnp = SetupDiGetDeviceInstanceIdW(h, ref d, sb, (uint)sb.Capacity, out req) ? sb.ToString() : "";

                    string model = "";
                    try
                    {
                        uint child;
                        if (CM_Get_Child(out child, d.DevInst, 0) == 0)
                        {
                            uint rt, len = 512;
                            byte[] buf = new byte[512];
                            if (CM_Get_DevNode_Registry_PropertyW(child, 0x0Du, out rt, buf, ref len, 0) == 0 && len >= 2)
                                model = System.Text.Encoding.Unicode.GetString(buf, 0, ((int)Math.Min(len, (uint)buf.Length)) & ~1).TrimEnd('\0').Trim();
                        }
                    }
                    catch { }

                    PciNvmeLinkInfo info = new PciNvmeLinkInfo();
                    info.Name = !string.IsNullOrEmpty(model) ? model : (!string.IsNullOrEmpty(desc) ? desc : "NVMe SSD");
                    info.ControllerName = desc;
                    info.ServiceName = svc;
                    info.PnpDeviceId = pnp;
                    info.CurrentLinkSpeed = GetPciDevUint32(h, ref d, 9);
                    info.CurrentLinkWidth = curW;
                    info.MaxLinkSpeed = GetPciDevUint32(h, ref d, 11);
                    info.MaxLinkWidth = maxW;
                    try { info.BusPath = BuildPciUsbPathInfo(d.DevInst, pnp, sb); } catch { }
                    list.Add(info);
                }
            }
            finally
            {
                SetupDiDestroyDeviceInfoList(h);
            }
            return list.ToArray();
        }

        // --- CPU Topology (physical cores, SMT siblings, Intel P/E EfficiencyClass, AMD L3/CCD groups) ---
        static volatile CpuTopologyInfo _cachedCpuTopology;

        public static CpuTopologyInfo GetCpuTopology()
        {
            CpuTopologyInfo cached = _cachedCpuTopology;
            if (cached != null) return cached;
            CpuTopologyInfo topo = new CpuTopologyInfo();
            topo.Ok = false;
            topo.ActiveGroupCount = 1;
            topo.Cores = new CpuCoreTopoInfo[0];
            uint len = 0;
            GetLogicalProcessorInformationEx(0xFFFF, IntPtr.Zero, ref len);
            if (len == 0 || len > 16u * 1024u * 1024u) return topo;
            uint allocLen = len;
            IntPtr buf = Marshal.AllocHGlobal((int)allocLen);
            try
            {
                if (!GetLogicalProcessorInformationEx(0xFFFF, buf, ref len)) return topo;
                uint usedLen = len <= allocLen ? len : allocLen;
                List<ulong> l3Masks = new List<ulong>();
                List<int> l3SizesMb = new List<int>();
                List<CpuCoreTopoInfo> coreList = new List<CpuCoreTopoInfo>();
                int totalLogical = 0;
                int grp0Count = 0;
                ulong grp0Mask = 0;
                int ptrSz = IntPtr.Size;
                long off = buf.ToInt64();
                long end = off + usedLen;
                while (off + 8 <= end)
                {
                    int rel = Marshal.ReadInt32(new IntPtr(off));
                    int sz = Marshal.ReadInt32(new IntPtr(off + 4));
                    if (sz <= 8 || off + sz > end) break;
                    IntPtr p = new IntPtr(off + 8);
                    if (rel == 0 && sz >= 8 + 24 + ptrSz + 2) // RelationProcessorCore
                    {
                        byte eff = Marshal.ReadByte(p, 1);
                        ushort grp = (ushort)Marshal.ReadInt16(p, 24 + ptrSz);
                        ulong mask = (ptrSz == 8) ? (ulong)Marshal.ReadInt64(p, 24) : (uint)Marshal.ReadInt32(p, 24);
                        if (grp == 0 && mask != 0)
                        {
                            List<int> ids = new List<int>();
                            for (int b = 0; b < 64; b++)
                            {
                                if ((mask & (1UL << b)) != 0) ids.Add(b);
                            }
                            if (ids.Count > 0)
                            {
                                CpuCoreTopoInfo ci = new CpuCoreTopoInfo();
                                ci.PrimaryCpu = ids[0];
                                ci.LogicalIds = ids.ToArray();
                                List<int> smt = new List<int>();
                                for (int k = 1; k < ids.Count; k++) smt.Add(ids[k]);
                                ci.SmtSiblings = smt.ToArray();
                                ci.EfficiencyClass = eff;
                                ci.IsPCore = true;
                                ci.CcdIndex = 0;
                                ci.L3CacheMB = 0;
                                coreList.Add(ci);
                            }
                        }
                    }
                    else if (rel == 2 && sz >= 8 + 32 + ptrSz + 2) // RelationCache
                    {
                        byte lvl = Marshal.ReadByte(p, 0);
                        uint cBytes = (uint)Marshal.ReadInt32(p, 4);
                        if (lvl == 3)
                        {
                            ushort gc = (ushort)Marshal.ReadInt16(p, 30);
                            int gCount = (gc > 0) ? (int)gc : 1;
                            int gaStride = ptrSz + 8;
                            for (int gci = 0; gci < gCount; gci++)
                            {
                                int goff = 32 + gci * gaStride;
                                if (8 + goff + ptrSz + 2 > sz) break;
                                ulong mask = (ptrSz == 8) ? (ulong)Marshal.ReadInt64(p, goff) : (uint)Marshal.ReadInt32(p, goff);
                                ushort grp = (ushort)Marshal.ReadInt16(p, goff + ptrSz);
                                if (grp == 0 && mask != 0)
                                {
                                    bool dup = false;
                                    for (int li = 0; li < l3Masks.Count; li++)
                                    {
                                        if (l3Masks[li] == mask) { dup = true; break; }
                                    }
                                    if (!dup)
                                    {
                                        l3Masks.Add(mask);
                                        l3SizesMb.Add((int)(cBytes / (1024u * 1024u)));
                                    }
                                }
                            }
                        }
                    }
                    else if (rel == 4 && sz >= 8 + 24 + 40 + ptrSz) // RelationGroup
                    {
                        ushort actGrp = (ushort)Marshal.ReadInt16(p, 2);
                        topo.ActiveGroupCount = actGrp > 0 ? (int)actGrp : 1;
                        int gStride = 40 + ptrSz;
                        for (int gi = 0; gi < topo.ActiveGroupCount; gi++)
                        {
                            int goff = 24 + gi * gStride;
                            if (8 + goff + gStride > sz) break;
                            byte actCpus = Marshal.ReadByte(p, goff + 1);
                            totalLogical += actCpus;
                            if (gi == 0)
                            {
                                grp0Count = actCpus;
                                grp0Mask = (ptrSz == 8) ? (ulong)Marshal.ReadInt64(p, goff + 40) : (uint)Marshal.ReadInt32(p, goff + 40);
                            }
                        }
                    }
                    off += sz;
                }

                coreList.Sort(delegate(CpuCoreTopoInfo a, CpuCoreTopoInfo b) { return a.PrimaryCpu.CompareTo(b.PrimaryCpu); });
                byte minEff = 255, maxEff = 0;
                for (int i = 0; i < coreList.Count; i++)
                {
                    if (coreList[i].EfficiencyClass < minEff) minEff = coreList[i].EfficiencyClass;
                    if (coreList[i].EfficiencyClass > maxEff) maxEff = coreList[i].EfficiencyClass;
                }
                bool isHybrid = (coreList.Count > 0 && minEff != maxEff);
                if (l3Masks.Count > 1)
                {
                    List<int> l3Order = new List<int>(l3Masks.Count);
                    for (int li = 0; li < l3Masks.Count; li++) l3Order.Add(li);
                    l3Order.Sort(delegate(int a, int b)
                    {
                        int ba = 64, bb = 64;
                        for (int bit = 0; bit < 64; bit++) { if ((l3Masks[a] & (1UL << bit)) != 0) { ba = bit; break; } }
                        for (int bit = 0; bit < 64; bit++) { if ((l3Masks[b] & (1UL << bit)) != 0) { bb = bit; break; } }
                        return ba.CompareTo(bb);
                    });
                    List<ulong> sortedM = new List<ulong>(l3Masks.Count);
                    List<int> sortedS = new List<int>(l3SizesMb.Count);
                    for (int li = 0; li < l3Order.Count; li++)
                    {
                        sortedM.Add(l3Masks[l3Order[li]]);
                        sortedS.Add(l3SizesMb[l3Order[li]]);
                    }
                    l3Masks = sortedM;
                    l3SizesMb = sortedS;
                }
                int primaryCcd = 0;
                int bestL3 = -1;
                for (int li = 0; li < l3SizesMb.Count; li++)
                {
                    if (l3SizesMb[li] > bestL3) { bestL3 = l3SizesMb[li]; primaryCcd = li; }
                }
                int[] schedByLp = new int[64];
                for (int si = 0; si < 64; si++) schedByLp[si] = -1;
                try
                {
                    uint csLen = 0;
                    GetSystemCpuSetInformation(IntPtr.Zero, 0, out csLen, IntPtr.Zero, 0);
                    if (csLen >= 32 && csLen <= 16u * 1024u * 1024u)
                    {
                        uint csAlloc = csLen;
                        IntPtr csBuf = Marshal.AllocHGlobal((int)csAlloc);
                        try
                        {
                            if (GetSystemCpuSetInformation(csBuf, csAlloc, out csLen, IntPtr.Zero, 0))
                            {
                                uint csUsed = csLen <= csAlloc ? csLen : csAlloc;
                                long coff = csBuf.ToInt64();
                                long cend = coff + csUsed;
                                while (coff + 32 <= cend)
                                {
                                    uint csz = (uint)Marshal.ReadInt32(new IntPtr(coff));
                                    int ctype = Marshal.ReadInt32(new IntPtr(coff + 4));
                                    if (csz < 32 || coff + csz > cend) break;
                                    if (ctype == 0)
                                    {
                                        IntPtr cp = new IntPtr(coff + 8);
                                        ushort cgrp = (ushort)Marshal.ReadInt16(cp, 4);
                                        byte clp = Marshal.ReadByte(cp, 6);
                                        byte csched = Marshal.ReadByte(cp, 12);
                                        if (cgrp == 0 && clp < 64) schedByLp[clp] = (int)csched;
                                    }
                                    coff += csz;
                                }
                            }
                        }
                        finally { Marshal.FreeHGlobal(csBuf); }
                    }
                }
                catch { }

                int minPL3 = int.MaxValue, maxPL3 = -1, pBestCcd = -1;
                for (int i = 0; i < coreList.Count; i++)
                {
                    CpuCoreTopoInfo c = coreList[i];
                    c.CoreIndex = i;
                    c.IsPCore = isHybrid ? (c.EfficiencyClass == maxEff) : true;
                    ulong cm = 1UL << c.PrimaryCpu;
                    for (int li = 0; li < l3Masks.Count; li++)
                    {
                        if ((l3Masks[li] & cm) != 0)
                        {
                            c.CcdIndex = li;
                            c.L3CacheMB = l3SizesMb[li];
                            break;
                        }
                    }
                    if (c.IsPCore && c.L3CacheMB > 0)
                    {
                        if (c.L3CacheMB < minPL3) minPL3 = c.L3CacheMB;
                        if (c.L3CacheMB > maxPL3) { maxPL3 = c.L3CacheMB; pBestCcd = c.CcdIndex; }
                    }
                    int sc = (c.PrimaryCpu >= 0 && c.PrimaryCpu < 64) ? schedByLp[c.PrimaryCpu] : -1;
                    if (sc < 0 && c.LogicalIds != null)
                    {
                        for (int k = 0; k < c.LogicalIds.Length; k++)
                        {
                            int id = c.LogicalIds[k];
                            if (id >= 0 && id < 64 && schedByLp[id] > sc) sc = schedByLp[id];
                        }
                    }
                    c.SchedulingClass = sc;
                    c.IsPreferredCore = false;
                }
                if (pBestCcd >= 0) primaryCcd = pBestCcd;
                bool hasAsymL3 = (l3SizesMb.Count >= 2 && maxPL3 > 0 && minPL3 < maxPL3);
                int minPriSched = int.MaxValue, maxPriSched = -1;
                int minNonZeroPriSched = int.MaxValue;
                for (int i = 0; i < coreList.Count; i++)
                {
                    CpuCoreTopoInfo c = coreList[i];
                    if (c.SchedulingClass >= 0 && c.IsPCore && (!hasAsymL3 || c.CcdIndex == primaryCcd))
                    {
                        if (c.SchedulingClass < minPriSched) minPriSched = c.SchedulingClass;
                        if (c.SchedulingClass > maxPriSched) maxPriSched = c.SchedulingClass;
                        if (c.CoreIndex != 0 && c.SchedulingClass < minNonZeroPriSched) minNonZeroPriSched = c.SchedulingClass;
                    }
                }
                bool hasSchedRank = (maxPriSched >= 0 && minPriSched < maxPriSched && minNonZeroPriSched < maxPriSched);
                if (hasSchedRank)
                {
                    for (int i = 0; i < coreList.Count; i++)
                    {
                        CpuCoreTopoInfo c = coreList[i];
                        if (c.IsPCore && (!hasAsymL3 || c.CcdIndex == primaryCcd) && c.SchedulingClass == maxPriSched)
                            c.IsPreferredCore = true;
                    }
                }
                if (grp0Count == 0)
                {
                    for (int i = 0; i < coreList.Count; i++)
                    {
                        grp0Count += coreList[i].LogicalIds.Length;
                        for (int k = 0; k < coreList[i].LogicalIds.Length; k++)
                            grp0Mask |= (1UL << coreList[i].LogicalIds[k]);
                    }
                }
                if (totalLogical == 0) totalLogical = grp0Count;
                topo.Ok = (coreList.Count > 0);
                topo.PhysicalCoreCount = coreList.Count;
                topo.LogicalCpuCount = totalLogical;
                topo.Group0LogicalCount = grp0Count;
                topo.Group0Mask = grp0Mask;
                topo.IsHybrid = isHybrid;
                topo.CcdCount = l3Masks.Count > 0 ? l3Masks.Count : 1;
                topo.IsMultiCcd = (l3Masks.Count >= 2);
                topo.HasAsymmetricL3 = hasAsymL3;
                topo.PrimaryCcdIndex = primaryCcd;
                topo.HasSchedulingClass = hasSchedRank;
                topo.MaxSchedulingClass = hasSchedRank ? maxPriSched : 0;
                topo.Cores = coreList.ToArray();
            }
            catch { }
            finally
            {
                Marshal.FreeHGlobal(buf);
            }
            if (topo.Ok) _cachedCpuTopology = topo;
            return topo;
        }

        // --- Trace active/connected Mouse / Keyboard / USB Audio / Camera / USB Disk peripherals up to their PCI xHCI controller ---
        static readonly Guid GUID_DEVPROP_BUSDESC_FMT = new Guid("540b947e-8b40-45bc-a8a2-6a0b894cbda2");
        static readonly Guid GUID_DEVPROP_ISCONNECTED_FMT = new Guid("83da6326-97a6-4088-9453-a1923f573b29");

        static bool IsDevNodeActiveConnected(IntPtr h, ref SP_DEVINFO_DATA d)
        {
            uint st = 0, prob = 0;
            if (CM_Get_DevNode_Status(out st, out prob, d.DevInst, 0) != 0) return false;
            if ((st & 0x00000008u) == 0 || (st & 0x00000400u) != 0) return false;
            DEVPROPKEY k = new DEVPROPKEY();
            k.fmtid = GUID_DEVPROP_ISCONNECTED_FMT;
            k.pid = 15; // DEVPKEY_Device_IsConnected
            uint pt = 0, req = 0;
            byte[] buf = new byte[16];
            if (SetupDiGetDevicePropertyW(h, ref d, ref k, out pt, buf, (uint)buf.Length, out req, 0) && req >= 1)
            {
                if (buf[0] == 0) return false;
            }
            return true;
        }

        static bool IsGenericUsbName(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return true;
            string t = s.Trim();
            if (t.IndexOf("Root Hub", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (t.StartsWith("Generic USB", StringComparison.OrdinalIgnoreCase)) return true;
            if (t.StartsWith("Generic SuperSpeed", StringComparison.OrdinalIgnoreCase)) return true;
            if (t.IndexOf("Rate Matching Hub", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (t.IndexOf("Hub", StringComparison.OrdinalIgnoreCase) >= 0 && (
                t.IndexOf("USB", StringComparison.OrdinalIgnoreCase) >= 0 ||
                t.IndexOf("SuperSpeed", StringComparison.OrdinalIgnoreCase) >= 0)) return true;
            if (t.Equals("USB Composite Device", StringComparison.OrdinalIgnoreCase)) return true;
            if (t.Equals("USB Input Device", StringComparison.OrdinalIgnoreCase)) return true;
            if (t.Equals("HID-compliant mouse", StringComparison.OrdinalIgnoreCase)) return true;
            if (t.Equals("HID Keyboard Device", StringComparison.OrdinalIgnoreCase)) return true;
            if (t.Equals("HID-compliant game controller", StringComparison.OrdinalIgnoreCase)) return true;
            if (t.Equals("USB Audio", StringComparison.OrdinalIgnoreCase)) return true;
            if (t.Equals("USB Mass Storage Device", StringComparison.OrdinalIgnoreCase)) return true;
            if (t.Equals("Bluetooth Peripheral Device", StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        static string GetDevNodeBusDesc(uint devInst)
        {
            DEVPROPKEY k = new DEVPROPKEY();
            k.fmtid = GUID_DEVPROP_BUSDESC_FMT;
            k.pid = 4; // DEVPKEY_Device_BusReportedDeviceDesc
            uint pt = 0, len = 512;
            byte[] buf = new byte[512];
            if (CM_Get_DevNode_PropertyW(devInst, ref k, out pt, buf, ref len, 0) == 0 && len >= 2)
                return System.Text.Encoding.Unicode.GetString(buf, 0, ((int)Math.Min(len, (uint)buf.Length)) & ~1).TrimEnd('\0').Trim();
            return "";
        }

        // A REG_SZ / REG_MULTI_SZ device property by CM_DRP_* number ("" when missing); multi-strings keep their '\0' separators
        static string GetDevNodeRegString(uint devInst, uint prop)
        {
            if (devInst == 0) return "";
            uint rt, len = 1024;
            byte[] buf = new byte[1024];
            int cr = CM_Get_DevNode_Registry_PropertyW(devInst, prop, out rt, buf, ref len, 0);
            if (cr == 0x1A && len > 1024u && len <= 65536u) // CR_BUFFER_SMALL
            {
                buf = new byte[len];
                cr = CM_Get_DevNode_Registry_PropertyW(devInst, prop, out rt, buf, ref len, 0);
            }
            if (cr == 0 && len >= 2)
                return System.Text.Encoding.Unicode.GetString(buf, 0, ((int)Math.Min(len, (uint)buf.Length)) & ~1).TrimEnd('\0').Trim();
            return "";
        }

        // A USB hub between a device and its controller's root hub (in a monitor, keyboard or desk hub, or built into the PC).
        // Not the root hub, and not the Rate Matching Hub that older Intel chipsets put behind every USB 2.0 port.
        static bool IsUsbHubNode(uint devInst, string devId)
        {
            if (string.IsNullOrEmpty(devId) || devId.IndexOf("ROOT_HUB", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            if (devId.StartsWith("USB\\VID_8087&PID_0020", StringComparison.OrdinalIgnoreCase) ||
                devId.StartsWith("USB\\VID_8087&PID_0024", StringComparison.OrdinalIgnoreCase) ||
                devId.StartsWith("USB\\VID_8087&PID_8000", StringComparison.OrdinalIgnoreCase) ||
                devId.StartsWith("USB\\VID_8087&PID_8001", StringComparison.OrdinalIgnoreCase) ||
                devId.StartsWith("USB\\VID_8087&PID_8008", StringComparison.OrdinalIgnoreCase) ||
                devId.StartsWith("USB\\VID_8087&PID_8009", StringComparison.OrdinalIgnoreCase)) return false;
            if (GetDevNodeBusDesc(devInst).IndexOf("Rate Matching", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            // usbhub3 / usbhub, or a vendor USB 3 stack's own hub driver
            return GetDevNodeRegString(devInst, 0x05u).IndexOf("hub", StringComparison.OrdinalIgnoreCase) >= 0; // CM_DRP_SERVICE
        }

        // A keyboard that also reports a mouse (for mouse keys or macros): a boot keyboard interface and no boot mouse
        // interface. Mice and 2.4 GHz receivers with a keyboard interface for their extra buttons have a boot mouse one too.
        static bool IsBootKeyboardWithoutBootMouse(uint usbInst)
        {
            bool kbd = false, mouse = false;
            NoteHidBootProtocol(GetDevNodeRegString(usbInst, 0x03u), ref kbd, ref mouse); // CM_DRP_COMPATIBLEIDS
            uint child;
            if (CM_Get_Child(out child, usbInst, 0) == 0)
            {
                for (int n = 0; n < 32; n++)
                {
                    NoteHidBootProtocol(GetDevNodeRegString(child, 0x03u), ref kbd, ref mouse);
                    uint next;
                    if (CM_Get_Sibling(out next, child, 0) != 0) break;
                    child = next;
                }
            }
            return kbd && !mouse;
        }

        // A keyboard with analog keys that also reports a game controller. A few real controllers and their receivers have
        // a keyboard interface as well, for their extra buttons: their own name tells them apart.
        static bool IsKeyboardWithGamepad(uint usbInst)
        {
            if (!IsBootKeyboardWithoutBootMouse(usbInst)) return false;
            string name = GetDevNodeBusDesc(usbInst);
            string[] padWords = new string[] { "controller", "gamepad", "joystick", "xbox", "x-box", "dualsense", "dualshock", "playstation", "8bitdo",
                "gamesir", "flydigi", "gulikit", "scuf", "victrix", "wolverine", "raiju", "thrustmaster", "wheel", "pedal", "fightstick" };
            foreach (string w in padWords)
                if (name.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0) return false;
            return true;
        }

        static void NoteHidBootProtocol(string compatibleIds, ref bool kbd, ref bool mouse)
        {
            if (compatibleIds.IndexOf("Class_03&SubClass_01&Prot_01", StringComparison.OrdinalIgnoreCase) >= 0) kbd = true;
            if (compatibleIds.IndexOf("Class_03&SubClass_01&Prot_02", StringComparison.OrdinalIgnoreCase) >= 0) mouse = true;
        }

        static bool IsXboxWirelessAdapter(string devId, string friendly, string desc)
        {
            if (!string.IsNullOrEmpty(devId) && (
                devId.IndexOf("VID_045E&PID_02E6", StringComparison.OrdinalIgnoreCase) >= 0 ||
                devId.IndexOf("VID_045E&PID_02FE", StringComparison.OrdinalIgnoreCase) >= 0 ||
                devId.IndexOf("VID_045E&PID_02F0", StringComparison.OrdinalIgnoreCase) >= 0 ||
                devId.IndexOf("VID_045E&PID_02F1", StringComparison.OrdinalIgnoreCase) >= 0))
                return true;
            if (!string.IsNullOrEmpty(friendly) && (
                friendly.IndexOf("Xbox Wireless Adapter", StringComparison.OrdinalIgnoreCase) >= 0 ||
                friendly.IndexOf("Xbox ACC", StringComparison.OrdinalIgnoreCase) >= 0))
                return true;
            if (!string.IsNullOrEmpty(desc) && (
                desc.IndexOf("Xbox Wireless Adapter", StringComparison.OrdinalIgnoreCase) >= 0 ||
                desc.IndexOf("Xbox ACC", StringComparison.OrdinalIgnoreCase) >= 0))
                return true;
            return false;
        }

        static bool IsGamepadOnboardAudioId(string devId)
        {
            if (string.IsNullOrEmpty(devId)) return false;
            return devId.IndexOf("VID_054C&PID_05C4", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   devId.IndexOf("VID_054C&PID_09CC", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   devId.IndexOf("VID_054C&PID_0CE6", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   devId.IndexOf("VID_054C&PID_0DF2", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   devId.IndexOf("VID_054C&PID_0BA0", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static UsbControllerPeripheralInfo[] GetUsbPeripheralMap()
        {
            UsbInputPathInfo[] unusedPaths;
            return GetUsbPeripheralMap(out unusedPaths);
        }

        // The same walk, plus one entry per wired or Bluetooth mouse / controller: the controller it ends up on and
        // how many USB hubs sit in between (PC Health Check's Mouse & controller USB card)
        public static UsbControllerPeripheralInfo[] GetUsbPeripheralMap(out UsbInputPathInfo[] inputPaths)
        {
            List<UsbInputPathInfo> paths = new List<UsbInputPathInfo>();
            HashSet<string> seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, UsbControllerPeripheralInfo> map = new Dictionary<string, UsbControllerPeripheralInfo>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, HashSet<string>> seenLabels = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, HashSet<string>> seenMice = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, HashSet<string>> seenControllers = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> controllerUsbNodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string[] classGuids = new string[] {
                "4d36e96f-e325-11ce-bfc1-08002be10318", // Mouse
                "4d36e96b-e325-11ce-bfc1-08002be10318", // Keyboard
                "d61ca365-5af4-4486-998b-9db4734c6ca3", // Xbox 360 / XInput USB & 2.4 GHz controllers
                "05f5cfe2-4733-4950-a6bb-07aad01a3a84", // Xbox One / Series GIP controllers
                "745a17a0-74d3-11d0-b6fe-00a0c90f57da", // HIDClass (strictly filtered to HID_DEVICE_SYSTEM_GAME gamepads)
                "4d36e96c-e325-11ce-bfc1-08002be10318", // Audio/Media
                "ca3e7ab9-b4c3-4ae6-8251-579ef933890f", // Camera
                "4d36e967-e325-11ce-bfc1-08002be10318", // Disk
                "4d36e972-e325-11ce-bfc1-08002be10318", // USB Network (Ethernet/Wi-Fi dongles)
                "6bdd1fc6-810f-11d0-bec7-08002be2092f", // USB Image / Capture
                "4d36e965-e325-11ce-bfc1-08002be10318", // CD/DVD drives
                "4d36e980-e325-11ce-bfc1-08002be10318"  // Floppy drives
            };
            string[] classTags = new string[] { "Mouse", "Keyboard", "Controller", "Controller", "HidGame", "Audio", "Camera", "Disk", "Network", "Capture", "Disk", "Disk" };

            System.Text.StringBuilder sb = new System.Text.StringBuilder(512);
            Dictionary<uint, uint> parentCache = new Dictionary<uint, uint>();
            Dictionary<uint, string> devIdCache = new Dictionary<uint, string>();
            Dictionary<uint, string> busDescCache = new Dictionary<uint, string>();
            Dictionary<uint, bool> isHubCache = new Dictionary<uint, bool>();
            Dictionary<uint, string[]> pciMetaCache = new Dictionary<uint, string[]>();

            for (int ci = 0; ci < classGuids.Length; ci++)
            {
                Guid g = new Guid(classGuids[ci]);
                string rawTag = classTags[ci];
                IntPtr h = SetupDiGetClassDevsW(ref g, null, IntPtr.Zero, 2); // DIGCF_PRESENT
                if (h == IntPtr.Zero || h == new IntPtr(-1)) continue;
                try
                {
                    SP_DEVINFO_DATA d = new SP_DEVINFO_DATA();
                    d.cbSize = (uint)Marshal.SizeOf(d);
                    for (uint i = 0; SetupDiEnumDeviceInfo(h, i, ref d); i++)
                    {
                        if (!IsDevNodeActiveConnected(h, ref d)) continue;
                        string tag = rawTag;
                        sb.Clear();
                        string startId = (CM_Get_Device_IDW(d.DevInst, sb, sb.Capacity, 0) == 0) ? sb.ToString() : "";
                        if (tag == "HidGame")
                        {
                            if (startId.StartsWith("ROOT\\", StringComparison.OrdinalIgnoreCase) ||
                                startId.IndexOf("VIGEM", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                            string hwIds = GetDevStrProp(h, ref d, 1);   // SPDRP_HARDWAREID
                            bool isGameHid = (hwIds.IndexOf("HID_DEVICE_SYSTEM_GAME", StringComparison.OrdinalIgnoreCase) >= 0);
                            if (!isGameHid)
                            {
                                string compIds = GetDevStrProp(h, ref d, 2); // SPDRP_COMPATIBLEIDS
                                isGameHid = (compIds.IndexOf("HID_DEVICE_SYSTEM_GAME", StringComparison.OrdinalIgnoreCase) >= 0);
                            }
                            if (!isGameHid) continue;
                            tag = "Controller";
                        }
                        else if (tag == "Controller")
                        {
                            if (startId.StartsWith("ROOT\\", StringComparison.OrdinalIgnoreCase) ||
                                startId.IndexOf("VIGEM", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                        }
                        string friendly = GetDevStrProp(h, ref d, 12).Trim();
                        string desc = GetDevStrProp(h, ref d, 0).Trim();
                        if (tag == "Network")
                        {
                            if (!startId.StartsWith("USB\\", StringComparison.OrdinalIgnoreCase)) continue;
                            if (IsXboxWirelessAdapter(startId, friendly, desc)) continue;
                        }
                        if (tag == "Audio" && IsGamepadOnboardAudioId(startId)) continue;
                        // A scanner (most are part of a printer) is in the same class as capture devices, but only sends
                        // data while it scans
                        if (tag == "Capture" && string.Equals(GetDevStrProp(h, ref d, 4).Trim(), "usbscan", StringComparison.OrdinalIgnoreCase)) continue; // SPDRP_SERVICE
                        bool viaUsb = startId.StartsWith("USB\\", StringComparison.OrdinalIgnoreCase) ||
                                      startId.StartsWith("XUSB\\", StringComparison.OrdinalIgnoreCase) ||
                                      startId.StartsWith("BTHENUM\\", StringComparison.OrdinalIgnoreCase) ||
                                      startId.StartsWith("BTHLE\\", StringComparison.OrdinalIgnoreCase) ||
                                      startId.StartsWith("BTHLEDEVICE\\", StringComparison.OrdinalIgnoreCase) ||
                                      startId.StartsWith("USBSTOR\\", StringComparison.OrdinalIgnoreCase);
                        bool isBt = startId.StartsWith("BTHENUM\\", StringComparison.OrdinalIgnoreCase) ||
                                    startId.StartsWith("BTHLE\\", StringComparison.OrdinalIgnoreCase) ||
                                    startId.StartsWith("BTHLEDEVICE\\", StringComparison.OrdinalIgnoreCase);
                        string bestName = "";
                        string b0 = GetDevNodeBusDesc(d.DevInst);
                        if (!IsGenericUsbName(b0)) bestName = b0;
                        else if (!IsGenericUsbName(friendly)) bestName = friendly;

                        string ownUsbDevId = "";
                        uint ownUsbInst = 0;
                        if (startId.StartsWith("USB\\VID_", StringComparison.OrdinalIgnoreCase) &&
                            startId.IndexOf("&MI_", StringComparison.OrdinalIgnoreCase) < 0)
                        {
                            ownUsbDevId = startId;
                            ownUsbInst = d.DevInst;
                        }
                        bool isOwnControllerAudio = false;
                        uint cur = d.DevInst;
                        string pciId = "";
                        uint pciInst = 0;
                        int hubCount = 0;
                        bool pastBtBus = false;
                        for (int depth = 0; depth < 16; depth++)
                        {
                            uint par;
                            if (!parentCache.TryGetValue(cur, out par))
                            {
                                if (CM_Get_Parent(out par, cur, 0) != 0) par = 0;
                                parentCache[cur] = par;
                            }
                            if (par == 0) break;
                            string pid;
                            if (!devIdCache.TryGetValue(par, out pid))
                            {
                                sb.Clear();
                                pid = (CM_Get_Device_IDW(par, sb, sb.Capacity, 0) == 0) ? sb.ToString() : "";
                                devIdCache[par] = pid;
                            }
                            if (pid.Length == 0) break;
                            if (pid.StartsWith("PCI\\", StringComparison.OrdinalIgnoreCase))
                            {
                                pciId = pid;
                                pciInst = par;
                                break;
                            }
                            if (!isBt && (tag == "Mouse" || tag == "Controller"))
                            {
                                bool isHub;
                                if (!isHubCache.TryGetValue(par, out isHub))
                                {
                                    isHub = IsUsbHubNode(par, pid);
                                    isHubCache[par] = isHub;
                                }
                                if (isHub) hubCount++;
                            }
                            if (string.IsNullOrEmpty(ownUsbDevId) &&
                                pid.StartsWith("USB\\VID_", StringComparison.OrdinalIgnoreCase) &&
                                pid.IndexOf("&MI_", StringComparison.OrdinalIgnoreCase) < 0)
                            {
                                ownUsbDevId = pid;
                                ownUsbInst = par;
                            }
                            if (tag == "Audio" && (controllerUsbNodes.Contains(pid) || IsGamepadOnboardAudioId(pid)))
                            {
                                isOwnControllerAudio = true;
                            }
                            if (pid.StartsWith("USB\\", StringComparison.OrdinalIgnoreCase) ||
                                pid.StartsWith("USBSTOR\\", StringComparison.OrdinalIgnoreCase) ||
                                pid.StartsWith("XUSB\\", StringComparison.OrdinalIgnoreCase) ||
                                pid.StartsWith("IUSB3\\", StringComparison.OrdinalIgnoreCase) ||
                                pid.StartsWith("IUSB3HUB\\", StringComparison.OrdinalIgnoreCase) ||
                                pid.StartsWith("NUSB3\\", StringComparison.OrdinalIgnoreCase) ||
                                pid.StartsWith("NUSB3HUB\\", StringComparison.OrdinalIgnoreCase) ||
                                pid.StartsWith("RUSB3\\", StringComparison.OrdinalIgnoreCase) ||
                                pid.StartsWith("RUSB3HUB\\", StringComparison.OrdinalIgnoreCase) ||
                                pid.StartsWith("AMDUSB30\\", StringComparison.OrdinalIgnoreCase) ||
                                pid.StartsWith("AMDHUB30\\", StringComparison.OrdinalIgnoreCase) ||
                                pid.StartsWith("ASMEDIAUSBD_HUB\\", StringComparison.OrdinalIgnoreCase) ||
                                pid.StartsWith("ASMTHUB3\\", StringComparison.OrdinalIgnoreCase) ||
                                pid.StartsWith("ETRONUSB3\\", StringComparison.OrdinalIgnoreCase) ||
                                pid.StartsWith("ETRONHUB3\\", StringComparison.OrdinalIgnoreCase) ||
                                pid.StartsWith("FLUSB3\\", StringComparison.OrdinalIgnoreCase) ||
                                pid.StartsWith("FTHUB\\", StringComparison.OrdinalIgnoreCase) ||
                                pid.StartsWith("VUSB3HUB\\", StringComparison.OrdinalIgnoreCase) ||
                                pid.StartsWith("VIAHUB3\\", StringComparison.OrdinalIgnoreCase) ||
                                pid.StartsWith("TIUSB3\\", StringComparison.OrdinalIgnoreCase) ||
                                pid.StartsWith("BTH\\", StringComparison.OrdinalIgnoreCase) ||
                                pid.StartsWith("BTHENUM\\", StringComparison.OrdinalIgnoreCase) ||
                                pid.StartsWith("BTHLE\\", StringComparison.OrdinalIgnoreCase) ||
                                pid.StartsWith("BTHLEDEVICE\\", StringComparison.OrdinalIgnoreCase))
                            {
                                viaUsb = true;
                            }
                            if (pid.StartsWith("BTH\\", StringComparison.OrdinalIgnoreCase) ||
                                pid.StartsWith("BTHENUM\\", StringComparison.OrdinalIgnoreCase) ||
                                pid.StartsWith("BTHLE\\", StringComparison.OrdinalIgnoreCase) ||
                                pid.StartsWith("BTHLEDEVICE\\", StringComparison.OrdinalIgnoreCase))
                            {
                                isBt = true;
                            }
                            // From Windows' Bluetooth bus upward the names are the PC's Bluetooth radio's, not the device's
                            if (pid.StartsWith("BTH\\", StringComparison.OrdinalIgnoreCase)) pastBtBus = true;
                            if (string.IsNullOrEmpty(bestName) && !pastBtBus &&
                                pid.IndexOf("ROOT_HUB", StringComparison.OrdinalIgnoreCase) < 0)
                            {
                                string bn;
                                if (!busDescCache.TryGetValue(par, out bn))
                                {
                                    bn = GetDevNodeBusDesc(par);
                                    busDescCache[par] = bn;
                                }
                                if (!IsGenericUsbName(bn)) bestName = bn;
                            }
                            cur = par;
                        }
                        if (string.IsNullOrEmpty(pciId) || !viaUsb) continue;
                        if (tag == "Audio" && isOwnControllerAudio) continue;
                        // Only wired USB controllers own a dedicated USB device node; Bluetooth controllers share the
                        // PC's USB Bluetooth radio, so adding their radio node would suppress all Bluetooth audio.
                        if (tag == "Controller" && !isBt && !string.IsNullOrEmpty(ownUsbDevId))
                        {
                            controllerUsbNodes.Add(ownUsbDevId);
                        }
                        if (string.IsNullOrEmpty(bestName))
                        {
                            if (!IsGenericUsbName(friendly)) bestName = friendly;
                            else if (!IsGenericUsbName(desc)) bestName = desc;
                            else bestName = !string.IsNullOrEmpty(friendly) ? friendly : (!string.IsNullOrEmpty(desc) ? desc : tag);
                        }

                        UsbControllerPeripheralInfo entry;
                        if (!map.TryGetValue(pciId, out entry))
                        {
                            entry = new UsbControllerPeripheralInfo();
                            entry.PciPnpId = pciId;
                            map[pciId] = entry;
                            seenLabels[pciId] = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                            seenMice[pciId] = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                            seenControllers[pciId] = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                        }
                        if (tag == "Mouse")
                        {
                            entry.HasMouse = true;
                            if (!isBt)
                            {
                                entry.HasWiredMouse = true;
                                seenMice[pciId].Add(bestName);
                            }
                        }
                        else if (tag == "Keyboard") entry.HasKeyboard = true;
                        else if (tag == "Controller")
                        {
                            entry.HasController = true;
                            if (!isBt)
                            {
                                entry.HasWiredController = true;
                                seenControllers[pciId].Add(bestName);
                            }
                        }
                        else if (tag == "Audio") entry.HasAudio = true;
                        else if (tag == "Camera") entry.HasCamera = true;
                        else if (tag == "Disk") entry.HasDisk = true;
                        else if (tag == "Network") entry.HasNetwork = true;
                        else if (tag == "Capture") entry.HasCapture = true;
                        seenLabels[pciId].Add(bestName + " (" + tag + (isBt ? " [Bluetooth]" : "") + ")");
                        if (tag == "Mouse" || tag == "Controller")
                        {
                            // One entry per device: a mouse with several HID interfaces counts once. A Bluetooth device's
                            // first USB parent is the Bluetooth radio, so those are told apart by name instead.
                            string pathKey = tag + "|" + ((!isBt && !string.IsNullOrEmpty(ownUsbDevId)) ? ownUsbDevId : (bestName + "|" + pciId + "|" + (isBt ? "bt" : "")));
                            if (seenPaths.Add(pathKey))
                            {
                                UsbInputPathInfo p = new UsbInputPathInfo();
                                p.Tag = tag;
                                p.Name = bestName;
                                p.IsBluetooth = isBt;
                                p.IsKeyboard = (!isBt && ownUsbInst != 0 &&
                                    (tag == "Mouse" ? IsBootKeyboardWithoutBootMouse(ownUsbInst) : IsKeyboardWithGamepad(ownUsbInst)));
                                if (!isBt && !p.IsKeyboard)
                                {
                                    if (tag == "Mouse") entry.HasRealMouse = true; else entry.HasRealController = true;
                                }
                                p.HubCount = isBt ? 0 : hubCount;
                                p.PciPnpId = pciId;
                                string[] pm;
                                if (!pciMetaCache.TryGetValue(pciInst, out pm))
                                {
                                    string cn = GetDevNodeRegString(pciInst, 0x0Du); // CM_DRP_FRIENDLYNAME
                                    if (string.IsNullOrEmpty(cn)) cn = GetDevNodeRegString(pciInst, 0x01u); // CM_DRP_DEVICEDESC
                                    pm = new string[] {
                                        cn,
                                        GetDevNodeRegString(pciInst, 0x05u), // CM_DRP_SERVICE
                                        GetDevNodeRegString(pciInst, 0x03u).Replace('\0', ';').Trim(';') // CM_DRP_COMPATIBLEIDS
                                    };
                                    pciMetaCache[pciInst] = pm;
                                }
                                p.ControllerName = pm[0];
                                p.ControllerService = pm[1];
                                p.ControllerCompatibleIds = pm[2];
                                paths.Add(p);
                            }
                        }
                    }
                }
                finally
                {
                    SetupDiDestroyDeviceInfoList(h);
                }
            }

            List<UsbControllerPeripheralInfo> result = new List<UsbControllerPeripheralInfo>();
            foreach (KeyValuePair<string, UsbControllerPeripheralInfo> kv in map)
            {
                UsbControllerPeripheralInfo e = kv.Value;
                e.SharedWithHighBandwidth = (e.HasAudio || e.HasCamera || e.HasDisk || e.HasNetwork || e.HasCapture);
                List<string> mList = new List<string>(seenMice[kv.Key]);
                mList.Sort(StringComparer.OrdinalIgnoreCase);
                e.MouseNames = mList.ToArray();
                List<string> cList = new List<string>(seenControllers[kv.Key]);
                cList.Sort(StringComparer.OrdinalIgnoreCase);
                e.ControllerNames = cList.ToArray();
                List<string> lList = new List<string>(seenLabels[kv.Key]);
                lList.Sort(StringComparer.OrdinalIgnoreCase);
                e.DeviceLabels = lList.ToArray();
                e.SummaryText = string.Join(", ", e.DeviceLabels);
                result.Add(e);
            }
            inputPaths = paths.ToArray();
            return result.ToArray();
        }

        static bool TryGetDevNodeRegUInt32(uint devInst, uint prop, out uint val)
        {
            val = 0;
            uint rt, len = 4;
            byte[] buf = new byte[4];
            if (CM_Get_DevNode_Registry_PropertyW(devInst, prop, out rt, buf, ref len, 0) == 0 && len == 4)
            {
                val = BitConverter.ToUInt32(buf, 0);
                return true;
            }
            return false;
        }

        static PciUsbPathInfo BuildPciUsbPathInfo(uint devInst, string pnpId, System.Text.StringBuilder sb)
        {
            uint busU, addrU;
            int bus = TryGetDevNodeRegUInt32(devInst, 0x16u, out busU) ? unchecked((int)busU) : -1;
            bool hasAddr = TryGetDevNodeRegUInt32(devInst, 0x1Du, out addrU);
            List<string> ancestors = new List<string>();
            uint cur = devInst;
            uint rootInst = 0;
            string rootId = "";
            for (int hop = 0; hop < 12; hop++)
            {
                uint par;
                if (CM_Get_Parent(out par, cur, 0) != 0) break;
                sb.Clear();
                if (CM_Get_Device_IDW(par, sb, sb.Capacity, 0) != 0) break;
                string pid = sb.ToString();
                if (!pid.StartsWith("PCI\\", StringComparison.OrdinalIgnoreCase)) break;
                ancestors.Add(pid);
                rootInst = par;
                rootId = pid;
                cur = par;
            }
            uint rBusU = 0, rAddrU = 0;
            int rBus = (rootInst != 0 && TryGetDevNodeRegUInt32(rootInst, 0x16u, out rBusU)) ? unchecked((int)rBusU) : -1;
            bool hasRAddr = (rootInst != 0 && TryGetDevNodeRegUInt32(rootInst, 0x1Du, out rAddrU));
            PciUsbPathInfo item = new PciUsbPathInfo();
            item.PnpDeviceId = pnpId;
            item.BusNumber = bus;
            item.PciDevice = hasAddr ? (int)((addrU >> 16) & 0x1Fu) : -1;
            item.PciFunction = hasAddr ? (int)(addrU & 0x7u) : -1;
            item.PciHopCount = ancestors.Count;
            item.RootPortPnpId = rootId;
            item.RootPortBus = rBus;
            item.RootPortDevice = hasRAddr ? (int)((rAddrU >> 16) & 0x1Fu) : -1;
            item.RootPortFunction = hasRAddr ? (int)(rAddrU & 0x7u) : -1;
            item.AncestorIds = ancestors.ToArray();
            return item;
        }

        public static PciUsbPathInfo[] GetPciUsbPaths()
        {
            List<PciUsbPathInfo> list = new List<PciUsbPathInfo>();
            Guid g = GUID_DEVCLASS_USB;
            IntPtr h = SetupDiGetClassDevsW(ref g, "PCI", IntPtr.Zero, 2); // DIGCF_PRESENT
            if (h == IntPtr.Zero || h == new IntPtr(-1)) return list.ToArray();
            try
            {
                SP_DEVINFO_DATA d = new SP_DEVINFO_DATA();
                d.cbSize = (uint)Marshal.SizeOf(d);
                System.Text.StringBuilder sb = new System.Text.StringBuilder(512);
                for (uint i = 0; SetupDiEnumDeviceInfo(h, i, ref d); i++)
                {
                    sb.Clear();
                    uint req;
                    if (!SetupDiGetDeviceInstanceIdW(h, ref d, sb, (uint)sb.Capacity, out req) || sb.Length == 0) continue;
                    list.Add(BuildPciUsbPathInfo(d.DevInst, sb.ToString(), sb));
                }
            }
            finally
            {
                SetupDiDestroyDeviceInfoList(h);
            }
            return list.ToArray();
        }

        // --- Read-only USB Port Map via cached USB hub IOCTLs (no wire packets, no Config Descriptor wake) ---
        sealed class UsbPnpLookupEntry
        {
            public uint DevInst;
            public string PnpId;
            public string DriverKey;
            public string BusDesc;
            public string Friendly;
            public string Desc;
            public string ClassGuid;
            public string Service;
            public int PowerState;
        }

        static bool IsIntelRateMatchingHub(uint devInst, string devId)
        {
            if (string.IsNullOrEmpty(devId)) return false;
            if (devId.StartsWith("USB\\VID_8087&PID_0020", StringComparison.OrdinalIgnoreCase) ||
                devId.StartsWith("USB\\VID_8087&PID_0024", StringComparison.OrdinalIgnoreCase) ||
                devId.StartsWith("USB\\VID_8087&PID_8000", StringComparison.OrdinalIgnoreCase) ||
                devId.StartsWith("USB\\VID_8087&PID_8001", StringComparison.OrdinalIgnoreCase) ||
                devId.StartsWith("USB\\VID_8087&PID_8008", StringComparison.OrdinalIgnoreCase) ||
                devId.StartsWith("USB\\VID_8087&PID_8009", StringComparison.OrdinalIgnoreCase)) return true;
            return GetDevNodeBusDesc(devInst).IndexOf("Rate Matching", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        static int GetDevNodePowerState(uint devInst)
        {
            if (devInst == 0) return 0;
            DEVPROPKEY pk = new DEVPROPKEY();
            pk.fmtid = GUID_DEVPROP_POWER_FMT;
            pk.pid = 32; // DEVPKEY_Device_PowerData
            uint pt = 0, len = 64;
            byte[] buf = new byte[64];
            if (CM_Get_DevNode_PropertyW(devInst, ref pk, out pt, buf, ref len, 0) == 0 && len >= 8)
            {
                int st = BitConverter.ToInt32(buf, 4); // PD_MostRecentPowerState: 1=D0..4=D3
                if (st >= 1 && st <= 4) return st;
            }
            return 0;
        }

        static string FormatUsbPowerLabel(int powerState)
        {
            switch (powerState)
            {
                case 1: return "Awake (D0)";
                case 2: return "Sleeping (D1)";
                case 3: return "Suspended (D2)";
                case 4: return "Off (D3)";
                default: return "";
            }
        }

        static string FormatUsbSpeedLabel(int speedCode)
        {
            switch (speedCode)
            {
                case 0: return "Low (1.5 Mbps)";
                case 1: return "Full (12 Mbps)";
                case 2: return "High (480 Mbps)";
                case 3: return "SuperSpeed (5 Gbps)";
                case 4: return "SuperSpeed+ (10+ Gbps)";
                default: return "Unknown";
            }
        }

        static string FormatUsbStatusWarning(int status)
        {
            switch (status)
            {
                case 1: return "";
                case 2: return "Failed enumeration";
                case 3: return "Device error";
                case 4: return "Overcurrent";
                case 5: return "Not enough power";
                case 6: return "Not enough bandwidth";
                case 7: return "Hub nested too deeply";
                case 8: return "Incompatible legacy hub";
                case 9: return "Enumerating";
                case 10: return "Resetting";
                default: return "Port error (" + status.ToString() + ")";
            }
        }

        static bool ContainsWordAscii(string text, string word)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(word)) return false;
            int idx = 0;
            while ((idx = text.IndexOf(word, idx, StringComparison.Ordinal)) >= 0)
            {
                bool leftOk = (idx == 0) || !char.IsLetterOrDigit(text[idx - 1]);
                int end = idx + word.Length;
                bool rightOk = (end >= text.Length) || !char.IsLetterOrDigit(text[end]);
                if (leftOk && rightOk) return true;
                idx += word.Length;
            }
            return false;
        }

        static bool LooksLikePersonalMobileName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            string low = name.ToLowerInvariant();
            if (ContainsWordAscii(low, "iphone") ||
                ContainsWordAscii(low, "ipad") ||
                ContainsWordAscii(low, "ipod") ||
                ContainsWordAscii(low, "android") ||
                ContainsWordAscii(low, "galaxy") ||
                ContainsWordAscii(low, "pixel") ||
                ContainsWordAscii(low, "airpods")) return true;
            if (low.IndexOf("'s ", StringComparison.Ordinal) >= 0 ||
                low.IndexOf("\u2019s ", StringComparison.Ordinal) >= 0) return true;
            return false;
        }

        static string ClassifyUsbPortDevice(UsbPnpLookupEntry entry, bool isHub, byte usbClass, bool isUserConnectable, bool connectorPropsKnown, out string cleanName)
        {
            cleanName = "";
            if (isHub)
            {
                string hn = (entry != null && !IsGenericUsbName(entry.BusDesc)) ? entry.BusDesc
                    : ((entry != null && !string.IsNullOrEmpty(entry.Friendly)) ? entry.Friendly
                    : ((entry != null && !string.IsNullOrEmpty(entry.Desc)) ? entry.Desc : "USB Hub"));
                cleanName = string.IsNullOrEmpty(hn) ? "USB Hub" : hn;
                return "Hub";
            }

            string rawName = "";
            if (entry != null)
            {
                if (!IsGenericUsbName(entry.BusDesc)) rawName = entry.BusDesc;
                else if (!IsGenericUsbName(entry.Friendly)) rawName = entry.Friendly;
                else if (!IsGenericUsbName(entry.Desc)) rawName = entry.Desc;
                else if (!string.IsNullOrEmpty(entry.Friendly)) rawName = entry.Friendly;
                else rawName = entry.Desc ?? "";
            }

            bool isMtp = false, isWpd = false, isBt = (usbClass == 0xE0), isMouse = false, isKbd = false, isCtrl = false;
            bool isCapture = false, isCam = (usbClass == 0x0E), isAudio = (usbClass == 0x01), isDisk = (usbClass == 0x08), isNet = false;

            if (entry != null && entry.DevInst != 0)
            {
                string lowRaw = rawName.ToLowerInvariant();
                if (entry.PnpId.IndexOf("VID_05AC", StringComparison.OrdinalIgnoreCase) >= 0 &&
                    (lowRaw.IndexOf("apple mobile", StringComparison.Ordinal) >= 0 ||
                     ContainsWordAscii(lowRaw, "iphone") ||
                     ContainsWordAscii(lowRaw, "ipad")))
                    isMtp = true;

                Queue<uint> q = new Queue<uint>();
                q.Enqueue(entry.DevInst);
                int visited = 0;
                while (q.Count > 0 && visited < 48)
                {
                    uint inst = q.Dequeue();
                    visited++;
                    string cg = GetDevNodeRegString(inst, 0x09u).Trim('{', '}').ToLowerInvariant(); // CM_DRP_CLASSGUID
                    string svc = GetDevNodeRegString(inst, 0x05u).ToLowerInvariant(); // CM_DRP_SERVICE
                    string hw = GetDevNodeRegString(inst, 0x01u); // CM_DRP_DEVICEDESC
                    string hwid = GetDevNodeRegString(inst, 0x02u); // CM_DRP_HARDWAREID
                    string cid = GetDevNodeRegString(inst, 0x03u); // CM_DRP_COMPATIBLEIDS

                    bool nodeIsBt = (cg == "e0cbf06c-cd8b-4647-bb8a-263b43f0f974" || svc == "bthusb" || svc.StartsWith("ibtusb"));
                    if (cid.IndexOf("MS_COMP_MTP", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        hwid.IndexOf("USB\\MS_COMP_MTP", StringComparison.OrdinalIgnoreCase) >= 0)
                        isMtp = true;
                    else if (cg == "eec5ad98-8080-425f-922a-dabf3de3f69a")
                        isWpd = true;
                    else if (nodeIsBt)
                        isBt = true;
                    else if (cg == "4d36e96f-e325-11ce-bfc1-08002be10318")
                    {
                        if (!IsBootKeyboardWithoutBootMouse(entry.DevInst)) isMouse = true;
                    }
                    else if (cg == "d61ca365-5af4-4486-998b-9db4734c6ca3" || cg == "05f5cfe2-4733-4950-a6bb-07aad01a3a84")
                    {
                        if (!IsKeyboardWithGamepad(entry.DevInst)) isCtrl = true;
                    }
                    else if (cg == "745a17a0-74d3-11d0-b6fe-00a0c90f57da" &&
                             (hwid.IndexOf("HID_DEVICE_SYSTEM_GAME", StringComparison.OrdinalIgnoreCase) >= 0 ||
                              cid.IndexOf("HID_DEVICE_SYSTEM_GAME", StringComparison.OrdinalIgnoreCase) >= 0))
                    {
                        if (!IsKeyboardWithGamepad(entry.DevInst)) isCtrl = true;
                    }
                    else if (cg == "4d36e96b-e325-11ce-bfc1-08002be10318")
                        isKbd = true;
                    else if (cg == "6bdd1fc6-810f-11d0-bec7-08002be2092f" && svc != "usbscan") // not a scanner
                        isCapture = true;
                    else if (cg == "ca3e7ab9-b4c3-4ae6-8251-579ef933890f")
                        isCam = true;
                    else if (cg == "4d36e96c-e325-11ce-bfc1-08002be10318")
                    {
                        if (!IsGamepadOnboardAudioId(entry.PnpId)) isAudio = true;
                    }
                    else if (cg == "4d36e967-e325-11ce-bfc1-08002be10318" || cg == "4d36e965-e325-11ce-bfc1-08002be10318" || svc == "usbstor" || svc == "uaspstor")
                        isDisk = true;
                    else if (cg == "4d36e972-e325-11ce-bfc1-08002be10318")
                    {
                        if (!IsXboxWirelessAdapter(entry.PnpId, entry.Friendly, hw)) isNet = true;
                        else isCtrl = true;
                    }

                    // Never pull names from children of a Bluetooth radio (those children include paired personal devices)
                    if ((!isBt || inst == entry.DevInst) && (string.IsNullOrEmpty(rawName) || IsGenericUsbName(rawName)))
                    {
                        string cb = GetDevNodeBusDesc(inst);
                        if (!IsGenericUsbName(cb)) rawName = cb;
                        else
                        {
                            string cf = GetDevNodeRegString(inst, 0x0Du); // CM_DRP_FRIENDLYNAME
                            if (!IsGenericUsbName(cf)) rawName = cf;
                        }
                    }

                    // Stop walking below Bluetooth radio nodes so paired device names are never inspected
                    if (isBt || nodeIsBt) continue;

                    uint child;
                    if (CM_Get_Child(out child, inst, 0) == 0)
                    {
                        int sib = 0;
                        while (child != 0 && sib < 24)
                        {
                            q.Enqueue(child);
                            uint next;
                            if (CM_Get_Sibling(out next, child, 0) != 0) break;
                            child = next;
                            sib++;
                        }
                    }
                }
            }

            // USB flash drives also create a WPD child node; only treat WPD as a phone when it is not a USB mass-storage disk
            bool isPhone = isMtp || (isWpd && !isDisk);
            string lowFinal = (rawName ?? "").ToLowerInvariant();
            if (isPhone || LooksLikePersonalMobileName(rawName))
            {
                if (isPhone ||
                    ContainsWordAscii(lowFinal, "iphone") ||
                    ContainsWordAscii(lowFinal, "ipad") ||
                    ContainsWordAscii(lowFinal, "ipod") ||
                    ContainsWordAscii(lowFinal, "android") ||
                    ContainsWordAscii(lowFinal, "galaxy") ||
                    ContainsWordAscii(lowFinal, "pixel"))
                {
                    cleanName = "Phone / mobile device";
                    return "Phone";
                }
            }

            string role = "Other";
            if (isBt) role = "Bluetooth";
            else if (isMouse) role = "Mouse";
            else if (isCtrl) role = "Controller";
            else if (isKbd) role = "Keyboard";
            else if (isCapture) role = "Capture";
            else if (isCam) role = "Camera";
            else if (isAudio) role = "Audio";
            else if (isDisk) role = "Disk";
            else if (isNet) role = "Network";
            else if (connectorPropsKnown && !isUserConnectable) role = "Internal";

            if (role == "Bluetooth")
            {
                cleanName = (!string.IsNullOrEmpty(rawName) && !LooksLikePersonalMobileName(rawName)) ? rawName : "Bluetooth radio";
                return role;
            }
            if (LooksLikePersonalMobileName(rawName))
            {
                cleanName = role + " device";
                return role;
            }
            cleanName = string.IsNullOrEmpty(rawName) ? (role == "Internal" ? "Internal USB device" : "USB device") : rawName;
            return role;
        }

        // How often a device asks to be polled: the fastest of its open interrupt inputs, from the hub's answer about its port
        // (USB_NODE_CONNECTION_INFORMATION_EX: speed at 23, number of pipes at 27, from 35 on 11 bytes for each pipe).
        public static int GetUsbReportLimitHz(byte[] ex, int length)
        {
            if (ex == null || length > ex.Length || length < 35) return 0;
            int speed = ex[23], pipes = BitConverter.ToInt32(ex, 27), best = 0;
            for (int k = 0; k < pipes && 35 + k * 11 + 7 <= length; k++)
            {
                int o = 35 + k * 11, interval = ex[o + 6], hz = 0;
                if ((ex[o + 2] & 0x80) == 0 || (ex[o + 3] & 3) != 3 || interval == 0) continue;
                if (speed >= 2) hz = interval <= 13 ? 8000 >> (interval - 1) : 0;   // 125 us, doubled for each step
                else   // low speed (0, many simple mice and keyboards) and full speed (1)
                {
                    int ms = 1;
                    while (ms * 2 <= interval) ms *= 2;   // Windows rounds down to 1, 2, 4 ... ms
                    hz = 1000 / ms;
                }
                if (hz > best) best = hz;
            }
            return best;
        }

        static void WalkUsbHubPorts(
            string hubPath,
            int depth,
            string parentHubName,
            Dictionary<string, UsbPnpLookupEntry> drvMap,
            Dictionary<string, string> hubPathByDrvKey,
            Dictionary<string, string> hubPathByPnpId,
            HashSet<string> visitedHubs,
            List<UsbPortDeviceInfo> outDevices,
            ref int rootTotalPorts,
            ref int rootUserPorts,
            ref int rootEmptyUserPorts,
            ref int rootUsb3Ports,
            ref bool rootOpenFailed)
        {
            if (string.IsNullOrEmpty(hubPath) || depth > 6) return;
            if (!visitedHubs.Add(hubPath)) return;

            const uint IOCTL_USB_GET_NODE_INFORMATION = 0x00220408;
            const uint IOCTL_USB_GET_NODE_CONNECTION_INFORMATION_EX = 0x00220448;
            const uint IOCTL_USB_GET_NODE_CONNECTION_INFORMATION_EX_V2 = 0x0022045C;
            const uint IOCTL_USB_GET_PORT_CONNECTOR_PROPERTIES = 0x00220458;
            const uint IOCTL_USB_GET_NODE_CONNECTION_DRIVERKEY_NAME = 0x00220420;

            IntPtr hHub = CreateFileW(hubPath, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
            if (hHub == IntPtr.Zero || hHub == new IntPtr(-1))
            {
                rootOpenFailed = true;
                return;
            }
            try
            {
                byte[] ni = new byte[76];
                uint br;
                if (!DeviceIoControl(hHub, IOCTL_USB_GET_NODE_INFORMATION, ni, (uint)ni.Length, ni, (uint)ni.Length, out br, IntPtr.Zero))
                {
                    rootOpenFailed = true;
                    return;
                }
                int numPorts = ni[6];
                if (numPorts <= 0 || numPorts > 127) return;

                bool[] pUser = new bool[numPorts + 1];
                bool[] pConnPropOk = new bool[numPorts + 1];
                bool[] pTypeC = new bool[numPorts + 1];
                ushort[] pComp = new ushort[numPorts + 1];
                bool[] pConn = new bool[numPorts + 1];
                bool[] pUsb3 = new bool[numPorts + 1];
                bool[] pSkipCount = new bool[numPorts + 1];

                for (int port = 1; port <= numPorts; port++)
                {
                    byte[] cp = new byte[512];
                    BitConverter.GetBytes(port).CopyTo(cp, 0);
                    if (DeviceIoControl(hHub, IOCTL_USB_GET_PORT_CONNECTOR_PROPERTIES, cp, (uint)cp.Length, cp, (uint)cp.Length, out br, IntPtr.Zero) && br >= 16)
                    {
                        uint props = BitConverter.ToUInt32(cp, 8);
                        pConnPropOk[port] = true;
                        pUser[port] = (props & 1u) != 0;
                        pTypeC[port] = (props & 8u) != 0; // PortConnectorIsTypeC is bit 3 (0x08)
                        pComp[port] = BitConverter.ToUInt16(cp, 14);
                    }

                    byte[] v2 = new byte[16];
                    BitConverter.GetBytes(port).CopyTo(v2, 0);
                    BitConverter.GetBytes(16).CopyTo(v2, 4);
                    BitConverter.GetBytes(7).CopyTo(v2, 8);
                    uint protos = 0, v2Flags = 0;
                    if (DeviceIoControl(hHub, IOCTL_USB_GET_NODE_CONNECTION_INFORMATION_EX_V2, v2, 16, v2, 16, out br, IntPtr.Zero) && br >= 16)
                    {
                        protos = BitConverter.ToUInt32(v2, 8);
                        v2Flags = BitConverter.ToUInt32(v2, 12);
                        pUsb3[port] = (protos & 4u) != 0;
                    }

                    byte[] ex = new byte[1024];
                    BitConverter.GetBytes(port).CopyTo(ex, 0);
                    if (!DeviceIoControl(hHub, IOCTL_USB_GET_NODE_CONNECTION_INFORMATION_EX, ex, (uint)ex.Length, ex, (uint)ex.Length, out br, IntPtr.Zero) || br < 35)
                        continue;

                    int status = BitConverter.ToInt32(ex, 31);
                    if (status == 0) continue; // NoDeviceConnected
                    pConn[port] = true;

                    byte speed = ex[23];
                    bool isHub = ex[24] != 0;
                    byte usbClass = ex[8];
                    int reportLimit = GetUsbReportLimitHz(ex, (int)br);
                    bool opSS = (v2Flags & 1u) != 0;
                    bool capSS = (v2Flags & 2u) != 0;
                    bool opSSP = (v2Flags & 4u) != 0;
                    bool capSSP = (v2Flags & 8u) != 0;
                    int speedCode = opSSP ? 4 : (opSS ? 3 : (speed >= 4 ? 4 : (speed == 3 ? 3 : (speed == 2 ? 2 : (speed == 1 ? 1 : 0)))));

                    string drvKey = "";
                    byte[] dkBuf = new byte[512];
                    BitConverter.GetBytes(port).CopyTo(dkBuf, 0);
                    if (DeviceIoControl(hHub, IOCTL_USB_GET_NODE_CONNECTION_DRIVERKEY_NAME, dkBuf, (uint)dkBuf.Length, dkBuf, (uint)dkBuf.Length, out br, IntPtr.Zero) && br > 8)
                    {
                        int byteLen = ((int)br - 8) & ~1;
                        if (byteLen > 0)
                        {
                            drvKey = System.Text.Encoding.Unicode.GetString(dkBuf, 8, byteLen);
                            int zIdx = drvKey.IndexOf('\0');
                            if (zIdx >= 0) drvKey = drvKey.Substring(0, zIdx);
                            drvKey = drvKey.Trim();
                        }
                    }

                    UsbPnpLookupEntry pnp = null;
                    if (!string.IsNullOrEmpty(drvKey)) drvMap.TryGetValue(drvKey, out pnp);

                    string childHubPath = null;
                    if (isHub)
                    {
                        if (!string.IsNullOrEmpty(drvKey)) hubPathByDrvKey.TryGetValue(drvKey, out childHubPath);
                        if (string.IsNullOrEmpty(childHubPath) && pnp != null && !string.IsNullOrEmpty(pnp.PnpId))
                            hubPathByPnpId.TryGetValue(pnp.PnpId, out childHubPath);
                    }

                    // Flatten Intel Rate Matching Hubs so tree depth, hub counts, and real socket counts match PC Health Check
                    if (isHub && pnp != null && IsIntelRateMatchingHub(pnp.DevInst, pnp.PnpId))
                    {
                        if (!string.IsNullOrEmpty(childHubPath))
                        {
                            pSkipCount[port] = true;
                            WalkUsbHubPorts(childHubPath, depth, parentHubName, drvMap, hubPathByDrvKey, hubPathByPnpId, visitedHubs, outDevices,
                                ref rootTotalPorts, ref rootUserPorts, ref rootEmptyUserPorts, ref rootUsb3Ports, ref rootOpenFailed);
                        }
                        continue;
                    }

                    string cleanName;
                    string roleTag = ClassifyUsbPortDevice(pnp, isHub, usbClass, pUser[port], pConnPropOk[port], out cleanName);
                    int pwr = (pnp != null) ? pnp.PowerState : 0;

                    UsbPortDeviceInfo d = new UsbPortDeviceInfo();
                    d.PortNumber = port;
                    d.DeviceName = cleanName;
                    d.RoleTag = roleTag;
                    d.DriverKey = drvKey;
                    d.PnpInstanceId = (pnp != null) ? (pnp.PnpId ?? "") : "";
                    d.IsHub = isHub;
                    d.IsUserConnectable = pUser[port];
                    d.IsTypeC = pTypeC[port];
                    d.SpeedCode = speedCode;
                    d.SpeedLabel = FormatUsbSpeedLabel(speedCode);
                    d.ReportLimitHz = reportLimit;
                    d.CapableSuperSpeed = capSS;
                    d.CapableSuperSpeedPlus = capSSP;
                    // Exclude USB hubs: USB 2 halves of USB 3 hubs can report USB 3 capability
                    d.SpeedDowngraded = (!isHub && status == 1 && ((capSS && speedCode < 3) || (capSSP && speedCode < 4)));
                    d.PowerState = pwr;
                    d.PowerLabel = FormatUsbPowerLabel(pwr);
                    d.ConnectionStatus = status;
                    d.StatusWarning = FormatUsbStatusWarning(status);
                    d.HubDepth = depth;
                    d.ParentHubName = parentHubName ?? "";
                    outDevices.Add(d);

                    if (isHub && !string.IsNullOrEmpty(childHubPath))
                    {
                        int dummyT = 0, dummyU = 0, dummyE = 0, dummy3 = 0;
                        // Only a root hub that can't be read makes the whole controller unreadable
                        bool hubFailed = false;
                        WalkUsbHubPorts(childHubPath, depth + 1, cleanName, drvMap, hubPathByDrvKey, hubPathByPnpId, visitedHubs, outDevices,
                            ref dummyT, ref dummyU, ref dummyE, ref dummy3, ref hubFailed);
                        if (hubFailed)
                        {
                            d.HubUnread = true;
                            if (string.IsNullOrEmpty(d.StatusWarning)) d.StatusWarning = "This hub can't be read right now, so what is plugged into it is missing here";
                        }
                    }
                }

                if (depth == 0)
                {
                    // Collapse paired USB 2 + USB 3 companion ports into physical sockets where ACPI reports them
                    bool[] counted = new bool[numPorts + 1];
                    int totLocal = 0, userSocks = 0, emptyUser = 0, usb3Socks = 0;
                    for (int p = 1; p <= numPorts; p++)
                    {
                        if (pSkipCount[p]) continue;
                        totLocal++;
                        if (counted[p]) continue;
                        counted[p] = true;
                        int c = (pComp[p] >= 1 && pComp[p] <= numPorts && pComp[p] != p && !pSkipCount[pComp[p]]) ? (int)pComp[p] : 0;
                        if (c > 0) counted[c] = true;
                        bool isUserSock = pUser[p] || (c > 0 && pUser[c]);
                        bool isConnSock = pConn[p] || (c > 0 && pConn[c]);
                        bool isUsb3Sock = pUsb3[p] || (c > 0 && pUsb3[c]);
                        if (isUserSock)
                        {
                            userSocks++;
                            if (isUsb3Sock) usb3Socks++;
                            if (!isConnSock) emptyUser++;
                        }
                    }
                    rootTotalPorts += totLocal;
                    rootUserPorts += userSocks;
                    rootEmptyUserPorts += emptyUser;
                    rootUsb3Ports += usb3Socks;
                }
            }
            finally
            {
                CloseHandle(hHub);
            }
        }

        public static UsbHostControllerMapInfo[] GetUsbPortMap()
        {
            List<UsbHostControllerMapInfo> controllers = new List<UsbHostControllerMapInfo>();
            Dictionary<string, UsbHostControllerMapInfo> ctrlByPci = new Dictionary<string, UsbHostControllerMapInfo>(StringComparer.OrdinalIgnoreCase);
            System.Text.StringBuilder sb = new System.Text.StringBuilder(512);

            // 1. All present PCI USB host controllers (including empty ones)
            Guid gUsbClass = GUID_DEVCLASS_USB;
            IntPtr hPci = SetupDiGetClassDevsW(ref gUsbClass, "PCI", IntPtr.Zero, 2); // DIGCF_PRESENT
            if (hPci != IntPtr.Zero && hPci != new IntPtr(-1))
            {
                try
                {
                    SP_DEVINFO_DATA d = new SP_DEVINFO_DATA();
                    d.cbSize = (uint)Marshal.SizeOf(d);
                    for (uint i = 0; SetupDiEnumDeviceInfo(hPci, i, ref d); i++)
                    {
                        uint st, prob;
                        if (CM_Get_DevNode_Status(out st, out prob, d.DevInst, 0) != 0 || (st & 0x00000008u) == 0) continue;
                        sb.Clear();
                        uint req;
                        if (!SetupDiGetDeviceInstanceIdW(hPci, ref d, sb, (uint)sb.Capacity, out req) || sb.Length == 0) continue;
                        string pciId = sb.ToString();
                        if (ctrlByPci.ContainsKey(pciId)) continue;
                        string cn = GetDevNodeRegString(d.DevInst, 0x0Du);
                        if (string.IsNullOrEmpty(cn)) cn = GetDevNodeRegString(d.DevInst, 0x01u);
                        string cSvc = GetDevNodeRegString(d.DevInst, 0x05u);
                        string cCompat = GetDevNodeRegString(d.DevInst, 0x03u).Replace('\0', ';').Trim(';');
                        // Skip USB4 Host Routers (CC_0C0340) and USB Device endpoints (CC_0C03FE): they have no USB root hub ports of their own
                        if (string.Equals(cSvc, "Usb4HostRouter", StringComparison.OrdinalIgnoreCase) ||
                            cCompat.IndexOf("CC_0C0340", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            cCompat.IndexOf("CC_0C03FE", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                        UsbHostControllerMapInfo info = new UsbHostControllerMapInfo();
                        info.PciPnpId = pciId;
                        info.ControllerName = cn ?? "";
                        info.ControllerService = cSvc;
                        info.ControllerCompatibleIds = cCompat;
                        info.Devices = new UsbPortDeviceInfo[0];
                        ctrlByPci[pciId] = info;
                        controllers.Add(info);
                    }
                }
                finally
                {
                    SetupDiDestroyDeviceInfoList(hPci);
                }
            }
            if (controllers.Count == 0) return controllers.ToArray();

            // 2. DriverKey -> PnP lookup table for all present USB devices
            Dictionary<string, UsbPnpLookupEntry> drvMap = new Dictionary<string, UsbPnpLookupEntry>(StringComparer.OrdinalIgnoreCase);
            IntPtr hUsb = SetupDiGetClassDevsW(IntPtr.Zero, "USB", IntPtr.Zero, 6); // DIGCF_PRESENT | DIGCF_ALLCLASSES
            if (hUsb != IntPtr.Zero && hUsb != new IntPtr(-1))
            {
                try
                {
                    SP_DEVINFO_DATA d = new SP_DEVINFO_DATA();
                    d.cbSize = (uint)Marshal.SizeOf(d);
                    for (uint i = 0; SetupDiEnumDeviceInfo(hUsb, i, ref d); i++)
                    {
                        string dk = GetDevStrProp(hUsb, ref d, 9).Trim(); // SPDRP_DRIVER
                        if (string.IsNullOrEmpty(dk) || drvMap.ContainsKey(dk)) continue;
                        sb.Clear();
                        uint req;
                        string pnpId = SetupDiGetDeviceInstanceIdW(hUsb, ref d, sb, (uint)sb.Capacity, out req) ? sb.ToString() : "";
                        UsbPnpLookupEntry ent = new UsbPnpLookupEntry();
                        ent.DevInst = d.DevInst;
                        ent.PnpId = pnpId;
                        ent.DriverKey = dk;
                        ent.BusDesc = GetDevNodeBusDesc(d.DevInst);
                        ent.Friendly = GetDevStrProp(hUsb, ref d, 12).Trim();
                        ent.Desc = GetDevStrProp(hUsb, ref d, 0).Trim();
                        ent.ClassGuid = GetDevStrProp(hUsb, ref d, 8).Trim();
                        ent.Service = GetDevStrProp(hUsb, ref d, 4).Trim();
                        ent.PowerState = GetDevNodePowerState(d.DevInst);
                        drvMap[dk] = ent;
                    }
                }
                finally
                {
                    SetupDiDestroyDeviceInfoList(hUsb);
                }
            }

            // 3. Map all present USB Hub interfaces (Root Hubs -> PCI controller, external hubs -> DriverKey/PnpId)
            Dictionary<string, List<string>> rootHubsByPci = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, string> hubPathByDrvKey = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, string> hubPathByPnpId = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            Guid gHubIf = GUID_DEVINTERFACE_USB_HUB;
            IntPtr hHubs = SetupDiGetClassDevsW(ref gHubIf, null, IntPtr.Zero, 0x12u); // DIGCF_PRESENT | DIGCF_DEVICEINTERFACE
            if (hHubs != IntPtr.Zero && hHubs != new IntPtr(-1))
            {
                try
                {
                    SP_DEVICE_INTERFACE_DATA ifData = new SP_DEVICE_INTERFACE_DATA();
                    ifData.cbSize = (uint)Marshal.SizeOf(ifData);
                    for (uint idx = 0; SetupDiEnumDeviceInterfaces(hHubs, IntPtr.Zero, ref gHubIf, idx, ref ifData); idx++)
                    {
                        uint req = 0;
                        SP_DEVINFO_DATA devInfo = new SP_DEVINFO_DATA();
                        devInfo.cbSize = (uint)Marshal.SizeOf(devInfo);
                        SetupDiGetDeviceInterfaceDetailW(hHubs, ref ifData, IntPtr.Zero, 0, out req, ref devInfo);
                        if (req < 8 || req > 4096) continue;
                        IntPtr mem = Marshal.AllocHGlobal((int)req);
                        try
                        {
                            Marshal.WriteInt32(mem, IntPtr.Size == 8 ? 8 : 6);
                            if (!SetupDiGetDeviceInterfaceDetailW(hHubs, ref ifData, mem, req, out req, ref devInfo)) continue;
                            string hubPath = Marshal.PtrToStringUni(new IntPtr(mem.ToInt64() + 4));
                            if (string.IsNullOrEmpty(hubPath)) continue;
                            sb.Clear();
                            string hubPnpId = (CM_Get_Device_IDW(devInfo.DevInst, sb, sb.Capacity, 0) == 0) ? sb.ToString() : "";
                            string hubDrvKey = GetDevNodeRegString(devInfo.DevInst, 0x0Au); // CM_DRP_DRIVER
                            if (!string.IsNullOrEmpty(hubDrvKey) && !hubPathByDrvKey.ContainsKey(hubDrvKey))
                                hubPathByDrvKey[hubDrvKey] = hubPath;
                            if (!string.IsNullOrEmpty(hubPnpId) && !hubPathByPnpId.ContainsKey(hubPnpId))
                                hubPathByPnpId[hubPnpId] = hubPath;

                            if (hubPnpId.IndexOf("ROOT_HUB", StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                uint par;
                                if (CM_Get_Parent(out par, devInfo.DevInst, 0) == 0)
                                {
                                    sb.Clear();
                                    string pciId = (CM_Get_Device_IDW(par, sb, sb.Capacity, 0) == 0) ? sb.ToString() : "";
                                    if (!string.IsNullOrEmpty(pciId))
                                    {
                                        List<string> rlist;
                                        if (!rootHubsByPci.TryGetValue(pciId, out rlist))
                                        {
                                            rlist = new List<string>();
                                            rootHubsByPci[pciId] = rlist;
                                        }
                                        rlist.Add(hubPath);
                                    }
                                }
                            }
                        }
                        finally
                        {
                            Marshal.FreeHGlobal(mem);
                        }
                    }
                }
                finally
                {
                    SetupDiDestroyDeviceInfoList(hHubs);
                }
            }

            // 4. Walk each controller's root hub(s)
            foreach (UsbHostControllerMapInfo ctrl in controllers)
            {
                List<string> rlist;
                if (!rootHubsByPci.TryGetValue(ctrl.PciPnpId, out rlist) || rlist.Count == 0)
                {
                    ctrl.OpenFailed = true;
                    continue;
                }
                List<UsbPortDeviceInfo> devs = new List<UsbPortDeviceInfo>();
                HashSet<string> visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                int tot = 0, usr = 0, emp = 0, u3 = 0;
                bool openFail = false;
                foreach (string rh in rlist)
                {
                    WalkUsbHubPorts(rh, 0, "", drvMap, hubPathByDrvKey, hubPathByPnpId, visited, devs,
                        ref tot, ref usr, ref emp, ref u3, ref openFail);
                }
                ctrl.TotalPorts = tot;
                ctrl.UserConnectablePorts = usr;
                ctrl.EmptyUserPorts = emp;
                ctrl.Usb3CapablePorts = u3;
                ctrl.OpenFailed = openFail;
                ctrl.Devices = devs.ToArray();
                int connLeaf = 0;
                for (int i = 0; i < devs.Count; i++)
                {
                    if (!devs[i].IsHub) connLeaf++;
                }
                ctrl.ConnectedCount = connLeaf;
            }
            return controllers.ToArray();
        }

        // --- Core parking while plugged in, as it counts now: the active plan's numbers via powrprof.dll (no child process),
        // or those of Windows' power mode, which lies over Balanced and its copies (see PowerPlanNative.ValueInMode).
        // MinCores1Ac is for the fast cores of a CPU with two kinds of cores, and counts on no other one. ---
        public static CoreParkingAcInfo GetCoreParkingAc()
        {
            CoreParkingAcInfo info = new CoreParkingAcInfo();
            info.Ok = false;
            info.SchemeGuid = "";
            info.MinCoresAc = -1;
            info.MinCores1Ac = -1;
            IntPtr pGuid = IntPtr.Zero;
            try
            {
                if (PowerGetActiveScheme(IntPtr.Zero, out pGuid) != 0 || pGuid == IntPtr.Zero) return info;
                Guid sch = (Guid)Marshal.PtrToStructure(pGuid, typeof(Guid));
                info.SchemeGuid = sch.ToString();
                Guid sub = new Guid("54533251-82be-4824-96c1-47b60b740d00");
                Guid c0 = new Guid("0cc5b647-c1df-4637-891a-dec35c318583");
                Guid c1 = new Guid("0cc5b647-c1df-4637-891a-dec35c318584");
                Guid mode = PluggedInMode();
                if (mode != Guid.Empty)
                {
                    Guid plain = new Guid("fea3413e-7e05-4911-9a71-700331f1c294"), type = new Guid("245d8541-3943-4422-b025-13a784f679b7");
                    uint kind;   // 2: Balanced or a copy of it
                    if (PowerReadACValueIndex(IntPtr.Zero, ref sch, ref plain, ref type, out kind) != 0 || kind != 2) mode = Guid.Empty;
                }
                info.MinCoresAc = ReadParking(sch, mode, sub, c0);
                info.MinCores1Ac = ReadParking(sch, mode, sub, c1);
                info.Ok = (info.MinCoresAc >= 0 || info.MinCores1Ac >= 0);
            }
            catch { }
            finally
            {
                if (pGuid != IntPtr.Zero) LocalFree(pGuid);
            }
            return info;
        }

        // Windows' power mode for mains power, also while the PC runs on battery (see Get-PowerModeGuid): the one Windows has
        // noted. PowerGetActualOverlayScheme answers with the battery's then.
        static Guid PluggedInMode()
        {
            Guid mode;
            using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey("SYSTEM\\CurrentControlSet\\Control\\Power\\User\\PowerSchemes", false))
            {
                if (k != null && Guid.TryParse(Convert.ToString(k.GetValue("ActiveOverlayAcPowerScheme")), out mode)) return mode;
            }
            if (OnBattery()) return Guid.Empty;
            try { return PowerGetActualOverlayScheme(out mode) == 0 ? mode : Guid.Empty; } catch (EntryPointNotFoundException) { return Guid.Empty; }
        }

        static int ReadParking(Guid plan, Guid mode, Guid group, Guid setting)
        {
            uint own, over;
            if (PowerReadACValueIndex(IntPtr.Zero, ref plan, ref group, ref setting, out own) != 0) return -1;
            if (mode == Guid.Empty) return (int)own;
            foreach (string at in new string[] { "User\\PowerSchemes\\" + mode + "\\" + group + "\\" + setting, "PowerSettings\\" + group + "\\" + setting + "\\DefaultPowerSchemeValues\\" + mode })
            {
                using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey("SYSTEM\\CurrentControlSet\\Control\\Power\\" + at, false))
                {
                    if (k == null || (k.GetValue("ACSettingIndex") == null && k.GetValue("ProvAcSettingIndex") == null)) continue;
                    return PowerReadACValueIndex(IntPtr.Zero, ref mode, ref group, ref setting, out over) == 0 ? (int)over : (int)own;
                }
            }
            return (int)own;
        }

        public static int ReadPowerAcValueIndex(string schemeGuid, string subGroupGuid, string settingGuid)
        {
            uint val;
            if (TryReadPowerAcValueIndex(schemeGuid, subGroupGuid, settingGuid, out val) == 0)
                return unchecked((int)val);
            return -1;
        }

        // Returns Win32 status code (0 = ok, 2/1168 = setting not found, -1 = invalid GUID / exception).
        public static int TryReadPowerAcValueIndex(string schemeGuid, string subGroupGuid, string settingGuid, out uint value)
        {
            value = 0;
            try
            {
                Guid sch = new Guid(schemeGuid);
                Guid sub = new Guid(subGroupGuid);
                Guid set = new Guid(settingGuid);
                return unchecked((int)PowerReadACValueIndex(IntPtr.Zero, ref sch, ref sub, ref set, out value));
            }
            catch
            {
                return -1;
            }
        }
        [DllImport("nvapi64.dll", EntryPoint = "nvapi_QueryInterface", CallingConvention = CallingConvention.Cdecl)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern IntPtr NvQueryInterface(uint id);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int NvInitDel();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int NvUnloadDel();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int NvGetPriDispDel(out uint displayId);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int NvGetMonCapsDel(uint displayId, byte[] pCaps);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int NvCreateSessDel(out IntPtr hSession);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int NvDestroySessDel(IntPtr hSession);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int NvLoadSettDel(IntPtr hSession);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int NvGetBaseProfDel(IntPtr hSession, out IntPtr hProfile);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int NvGetSettDel(IntPtr hSession, IntPtr hProfile, uint settingId, byte[] pSetting);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int NvEnumValuesDel(uint settingId, ref uint maxValues, byte[] pValues);

        static bool _nvFaulted;
        static bool _amdFaulted;

        static bool IsPlausiblePtr(IntPtr p)
        {
            ulong u = unchecked((ulong)p.ToInt64());
            return u > 0x10000UL && u < 0x00007FFFFFFF0000UL;
        }

        static T GetNvFn<T>(uint id) where T : class
        {
            IntPtr p = NvQueryInterface(id);
            return !IsPlausiblePtr(p) ? null : (T)(object)Marshal.GetDelegateForFunctionPointer(p, typeof(T));
        }

        internal static void ApplyNvidiaVrrResult(GpuVrrInfo info, bool suppVrr, bool isTrue, bool curVrr, int vrrMode)
        {
            info.Detected = true;
            info.Vendor = "NVIDIA";
            info.IsTrueGsync = isTrue;
            info.TechName = isTrue ? "G-SYNC" : "G-SYNC Compatible";
            info.MonitorSupportsVrr = suppVrr;
            info.NvVrrMode = vrrMode;
            info.StateUnknown = curVrr && (vrrMode < 0);
            info.ActiveOnPrimary = curVrr && (vrrMode > 0);
        }

        internal static void ApplyAmdVrrResult(GpuVrrInfo info, bool finalSupp, int finalEnState)
        {
            info.Detected = true;
            info.Vendor = "AMD";
            info.TechName = "FreeSync";
            info.MonitorSupportsVrr = finalSupp;
            info.StateUnknown = finalEnState < 0;
            info.ActiveOnPrimary = finalSupp && (finalEnState > 0);
        }

        [System.Runtime.ExceptionServices.HandleProcessCorruptedStateExceptions]
        [System.Security.SecurityCritical]
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void QueryNvidiaVrr(GpuVrrInfo info)
        {
            if (_nvFaulted) return;
            bool faulted = false;
            bool initialized = false;
            bool sessionCreated = false;
            IntPtr hSess = IntPtr.Zero;
            NvUnloadDel nvUnload = null;
            NvDestroySessDel destroySess = null;
            try
            {
                do
                {
                    NvInitDel nvInit = GetNvFn<NvInitDel>(0x0150E828u);
                    nvUnload = GetNvFn<NvUnloadDel>(0xD22BDD7Eu);
                    NvGetPriDispDel getPri = GetNvFn<NvGetPriDispDel>(0x1E9D8A31u);
                    NvGetMonCapsDel getCaps = GetNvFn<NvGetMonCapsDel>(0x3B05C7E1u);
                    if (nvInit == null || getPri == null || getCaps == null) break;
                    if (nvInit() != 0) break;
                    initialized = true;

                    uint priId = 0;
                    if (getPri(out priId) != 0 || priId == 0) break;

                    byte[] cbuf = new byte[68];
                    BitConverter.GetBytes((uint)(68u | (1u << 16))).CopyTo(cbuf, 0);
                    BitConverter.GetBytes((ushort)68).CopyTo(cbuf, 4);
                    BitConverter.GetBytes((uint)0x1002u).CopyTo(cbuf, 8); // NV_MONITOR_CAPS_TYPE_GENERIC
                    if (getCaps(priId, cbuf) != 0 || (cbuf[16] & 0x01) == 0) break;

                    byte flags = cbuf[17];
                    bool suppVrr = (flags & 0x01) != 0;
                    bool isTrue = (flags & 0x04) != 0;
                    bool curVrr = (flags & 0x10) != 0;

                    int vrrMode = -1;
                    if (curVrr)
                    {
                        NvCreateSessDel createSess = GetNvFn<NvCreateSessDel>(0x0694D52Eu);
                        destroySess = GetNvFn<NvDestroySessDel>(0xDAD9CFF8u);
                        NvLoadSettDel loadSett = GetNvFn<NvLoadSettDel>(0x375DBD6Bu);
                        NvGetBaseProfDel getBase = GetNvFn<NvGetBaseProfDel>(0xDA8466A0u);
                        NvGetSettDel getSett = GetNvFn<NvGetSettDel>(0x73BF8338u);
                        if (createSess != null && destroySess != null && loadSett != null && getBase != null && getSett != null)
                        {
                            if (createSess(out hSess) == 0 && hSess != IntPtr.Zero)
                            {
                                sessionCreated = true;
                                IntPtr hProf = IntPtr.Zero;
                                if (loadSett(hSess) == 0 && getBase(hSess, out hProf) == 0 && hProf != IntPtr.Zero)
                                {
                                    // Nobody has set it: the driver's default counts (NVIDIA switches G-SYNC on by itself for the
                                    // monitors that it has checked). The second setting only counts when somebody has set that one.
                                    NvEnumValuesDel getValues = GetNvFn<NvEnumValuesDel>(0x2EC39F90u); // NvAPI_DRS_EnumAvailableSettingValues
                                    bool isDefault, askedIsDefault;
                                    uint? mode = ReadNvSetting(getSett, getValues, hSess, hProf, 0x1194F158u, out isDefault); // VRR_MODE_ID
                                    if (mode == null || isDefault)
                                    {
                                        uint? asked = ReadNvSetting(getSett, getValues, hSess, hProf, 0x1094F1F7u, out askedIsDefault); // VRRREQUESTSTATE_ID
                                        if (asked != null && !askedIsDefault) mode = asked;
                                    }
                                    if (mode != null && mode.Value <= 0x7FFFFFFFu) vrrMode = (int)mode.Value;
                                }
                            }
                        }
                    }

                    ApplyNvidiaVrrResult(info, suppVrr, isTrue, curVrr, vrrMode);
                } while (false);
            }
            catch (AccessViolationException)
            {
                faulted = true;
                _nvFaulted = true;
            }
            catch (SEHException)
            {
                faulted = true;
                _nvFaulted = true;
            }
            catch
            {
                faulted = true;
                _nvFaulted = true;
            }

            if (!faulted)
            {
                try
                {
                    if (sessionCreated && hSess != IntPtr.Zero && destroySess != null) destroySess(hSess);
                    if (initialized && nvUnload != null) nvUnload();
                }
                catch
                {
                    _nvFaulted = true;
                }
            }
        }

        // One of the driver's settings: the number it has now, and whether that is the driver's own default. The driver is
        // asked for its default, because it changes between versions. Null: the driver doesn't know the setting.
        static uint? ReadNvSetting(NvGetSettDel getSett, NvEnumValuesDel getValues, IntPtr hSess, IntPtr hProf, uint id, out bool isDefault)
        {
            isDefault = false;
            byte[] sbuf = new byte[12320];
            BitConverter.GetBytes((uint)0x00013020u).CopyTo(sbuf, 0); // NVDRS_SETTING_VER1
            int rc = getSett(hSess, hProf, id, sbuf);
            if (rc == 0)
            {
                isDefault = BitConverter.ToUInt32(sbuf, 4112) != 0; // isCurrentPredefined: NVIDIA's own number for the profile
                return BitConverter.ToUInt32(sbuf, 8220);
            }
            if (rc != -160 || getValues == null) return null; // NVAPI_SETTING_NOT_FOUND: nobody changed it
            byte[] vbuf = new byte[12 + 101 * 4100]; // NVDRS_SETTING_VALUES: three numbers, the default, 100 values
            BitConverter.GetBytes((uint)vbuf.Length | 0x10000u).CopyTo(vbuf, 0);
            uint count = 100;
            if (getValues(id, ref count, vbuf) != 0) return null;
            isDefault = true;
            return BitConverter.ToUInt32(vbuf, 12);
        }

        [System.Runtime.ExceptionServices.HandleProcessCorruptedStateExceptions]
        [System.Security.SecurityCritical]
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void QueryNvidiaShaderCache(NvShaderCacheInfo info)
        {
            if (_nvFaulted) return;
            bool faulted = false;
            bool initialized = false;
            bool sessionCreated = false;
            IntPtr hSess = IntPtr.Zero;
            NvUnloadDel nvUnload = null;
            NvDestroySessDel destroySess = null;
            try
            {
                do
                {
                    NvInitDel nvInit = GetNvFn<NvInitDel>(0x0150E828u);
                    nvUnload = GetNvFn<NvUnloadDel>(0xD22BDD7Eu);
                    NvCreateSessDel createSess = GetNvFn<NvCreateSessDel>(0x0694D52Eu);
                    destroySess = GetNvFn<NvDestroySessDel>(0xDAD9CFF8u);
                    NvLoadSettDel loadSett = GetNvFn<NvLoadSettDel>(0x375DBD6Bu);
                    NvGetBaseProfDel getGlobal = GetNvFn<NvGetBaseProfDel>(0x617BFF9Fu); // NvAPI_DRS_GetCurrentGlobalProfile
                    NvGetBaseProfDel getBase = GetNvFn<NvGetBaseProfDel>(0xDA8466A0u);
                    NvGetSettDel getSett = GetNvFn<NvGetSettDel>(0x73BF8338u);
                    NvEnumValuesDel getValues = GetNvFn<NvEnumValuesDel>(0x2EC39F90u); // NvAPI_DRS_EnumAvailableSettingValues
                    if (nvInit == null || createSess == null || destroySess == null || loadSett == null || getBase == null || getSett == null) break;
                    if (nvInit() != 0) break;
                    initialized = true;
                    if (createSess(out hSess) != 0 || hSess == IntPtr.Zero) break;
                    sessionCreated = true;
                    if (loadSett(hSess) != 0) break;
                    IntPtr hProf = IntPtr.Zero;
                    if (getGlobal == null || getGlobal(hSess, out hProf) != 0) hProf = IntPtr.Zero;
                    if (hProf == IntPtr.Zero && (getBase(hSess, out hProf) != 0 || hProf == IntPtr.Zero)) break;
                    bool defOn, defSize;
                    uint? on = ReadNvSetting(getSett, getValues, hSess, hProf, 0x00198FFFu, out defOn); // PS_SHADERDISKCACHE
                    if (on == null) break;
                    uint? size = ReadNvSetting(getSett, getValues, hSess, hProf, 0x00AC8497u, out defSize); // PS_SHADERDISKCACHE_MAX_SIZE, in MB
                    info.On = (on.Value != 0 && (size == null || size.Value != 0 || defSize)); // a size of 0 that somebody set: "Disabled"
                    info.IsDefaultSize = defSize;
                    info.LimitMb = (size == null) ? 0L : (size.Value == 0xFFFFFFFFu ? -1L : (long)size.Value);
                    info.Read = true;
                } while (false);
            }
            catch (AccessViolationException)
            {
                faulted = true;
                _nvFaulted = true;
            }
            catch (SEHException)
            {
                faulted = true;
                _nvFaulted = true;
            }
            catch
            {
                faulted = true;
                _nvFaulted = true;
            }

            if (!faulted)
            {
                try
                {
                    if (sessionCreated && hSess != IntPtr.Zero && destroySess != null) destroySess(hSess);
                    if (initialized && nvUnload != null) nvUnload();
                }
                catch
                {
                    _nvFaulted = true;
                }
            }
        }

        public static NvShaderCacheInfo GetNvidiaShaderCache()
        {
            NvShaderCacheInfo info = new NvShaderCacheInfo();
            if (IntPtr.Size != 8 || !File.Exists(Path.Combine(Environment.SystemDirectory, "nvapi64.dll"))) return info;
            lock (_vrrSync) { QueryNvidiaShaderCache(info); }
            return info;
        }

        [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW", SetLastError = true)]
        static extern bool MouseParametersInfo(uint action, uint param, int[] values, uint winIni);

        // What Windows uses for the mouse right now: the two thresholds and the acceleration (6, 10, 1 with "Enhance
        // pointer precision", 0, 0, 0 without). Null when it can't be read.
        public static int[] GetMouseAcceleration()
        {
            int[] v = new int[3];
            return MouseParametersInfo(0x0003u, 0, v, 0) ? v : null; // SPI_GETMOUSE
        }

        // Uses new values at once, until the next sign-in. The caller writes the registry, which Windows reads there.
        public static bool SetMouseAcceleration(int threshold1, int threshold2, int speed)
        {
            return MouseParametersInfo(0x0004u, 0, new int[] { threshold1, threshold2, speed }, 0); // SPI_SETMOUSE
        }

        [DllImport("amdadlx64.dll", EntryPoint = "ADLXQueryFullVersion", CallingConvention = CallingConvention.Cdecl)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern int AdlxQueryFullVersion(out ulong fullVersion);

        [DllImport("amdadlx64.dll", EntryPoint = "ADLXInitialize", CallingConvention = CallingConvention.Cdecl)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern int AdlxInitialize(ulong version, out IntPtr ppSystem);

        [DllImport("amdadlx64.dll", EntryPoint = "ADLXTerminate", CallingConvention = CallingConvention.Cdecl)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern int AdlxTerminate();

        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int AdlxReleaseDel(IntPtr pThis);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int AdlxGetDispSvcDel(IntPtr pThis, out IntPtr ppDispSvc);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int AdlxGetDisplaysDel(IntPtr pThis, out IntPtr ppList);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int AdlxGetFreeSyncDel(IntPtr pThis, IntPtr pDisp, out IntPtr ppFs);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate uint AdlxListUIntDel(IntPtr pThis);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int AdlxListAtDel(IntPtr pThis, uint loc, out IntPtr ppItem);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int AdlxDispResDel(IntPtr pThis, out int maxH, out int maxV);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int AdlxDispHzDel(IntPtr pThis, out double hz);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int AdlxFsBoolDel(IntPtr pThis, out byte val);

        static T GetVtblFn<T>(IntPtr pObj, int slot) where T : class
        {
            if (!IsPlausiblePtr(pObj)) return null;
            IntPtr vtbl = Marshal.ReadIntPtr(pObj);
            if (!IsPlausiblePtr(vtbl)) return null;
            IntPtr fn = Marshal.ReadIntPtr(vtbl, slot * IntPtr.Size);
            return !IsPlausiblePtr(fn) ? null : (T)(object)Marshal.GetDelegateForFunctionPointer(fn, typeof(T));
        }

        [System.Runtime.ExceptionServices.HandleProcessCorruptedStateExceptions]
        [System.Security.SecurityCritical]
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void AdlxReleaseObj(IntPtr pObj)
        {
            // A process that only asks is gone right after its answer (_endsAtOnce). The library could end it in here before it has given one
            if (_amdFaulted || _endsAtOnce || !IsPlausiblePtr(pObj)) return;
            try
            {
                AdlxReleaseDel rel = GetVtblFn<AdlxReleaseDel>(pObj, 1);
                if (rel != null) rel(pObj);
            }
            catch (AccessViolationException) { _amdFaulted = true; }
            catch (SEHException) { _amdFaulted = true; }
            catch { _amdFaulted = true; }
        }

        // Two AMD chips with drivers that don't belong together: AMD's library isn't asked then, to be on the safe side. One Adrenalin
        // release holds two drivers with different numbers (one for RDNA 1/2, which the graphics inside Ryzen 7000 and 9000 are, and
        // one for newer chips), so only the name of a release (26.11.2) says that two of them belong together. A driver without one is
        // from Windows Update or the PC's maker, and the four numbers that stand there on some PCs are the driver's own.
        static bool AreMixedAmdDrivers(string releaseA, string numberA, string releaseB, string numberB)
        {
            if (numberA.Length > 0 && string.Equals(numberA, numberB, StringComparison.OrdinalIgnoreCase)) return false;
            return releaseA.Split('.').Length != 3 || !string.Equals(releaseA, releaseB, StringComparison.OrdinalIgnoreCase);
        }

        static bool HasMixedPresentAmdDrivers()
        {
            try
            {
                const string displayClassPrefix = "{4d36e968-e325-11ce-bfc1-08002be10318}\\";
                string[] presentIds = GetPresentPciIds(true);
                List<string[]> chips = new List<string[]>(); // the release and the number of each one's driver
                for (int i = 0; i < presentIds.Length; i++)
                {
                    string id = presentIds[i];
                    if (string.IsNullOrEmpty(id) || !id.StartsWith("PCI\\VEN_1002", StringComparison.OrdinalIgnoreCase))
                        continue;
                    string driverRel = null, service = null;
                    using (Microsoft.Win32.RegistryKey enumKey = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\" + id, false))
                    {
                        if (enumKey == null) continue;
                        driverRel = enumKey.GetValue("Driver") as string;
                        service = enumKey.GetValue("Service") as string;
                    }
                    if (string.IsNullOrEmpty(driverRel) || !driverRel.StartsWith(displayClassPrefix, StringComparison.OrdinalIgnoreCase))
                        continue;
                    // One that runs on Microsoft's basic driver has nothing of AMD's
                    if (string.Equals(service, "BasicDisplay", StringComparison.OrdinalIgnoreCase)) continue;
                    string release = null, number = null;
                    using (Microsoft.Win32.RegistryKey clsKey = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\" + driverRel, false))
                    {
                        if (clsKey != null) { release = clsKey.GetValue("RadeonSoftwareVersion") as string; number = clsKey.GetValue("DriverVersion") as string; }
                    }
                    string[] chip = new string[] { (release ?? "").Trim(), (number ?? "").Trim() };
                    foreach (string[] other in chips) { if (AreMixedAmdDrivers(other[0], other[1], chip[0], chip[1])) return true; }
                    chips.Add(chip);
                }
                return false;
            }
            catch
            {
                return true;
            }
        }

        [System.Runtime.ExceptionServices.HandleProcessCorruptedStateExceptions]
        [System.Security.SecurityCritical]
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void QueryAmdVrr(GpuVrrInfo info, int priHz, int natW, int natH)
        {
            if (_amdFaulted) return;
            if (HasMixedPresentAmdDrivers()) { info.NotAsked = true; return; }
            bool initialized = false;
            bool faulted = false;
            IntPtr pDispSvc = IntPtr.Zero;
            IntPtr pDispList = IntPtr.Zero;
            IntPtr pDisp = IntPtr.Zero;
            IntPtr pFs = IntPtr.Zero;
            try
            {
                do
                {
                    ulong ver = 0;
                    if (AdlxQueryFullVersion(out ver) != 0) break;
                    // The slots below are those of ADLX 1 and 2 (major version in bits 48..63). AMD keeps an interface as it is once it is
                    // published: "the ADLX interfaces are locked, they do not change in subsequent versions of the driver"
                    ulong majorVer = (ver >> 48) & 0xFFFFUL;
                    if (majorVer < 1UL || majorVer > 2UL) break;
                    IntPtr pSys = IntPtr.Zero;
                    if (AdlxInitialize(ver, out pSys) != 0 || !IsPlausiblePtr(pSys)) break;
                    initialized = true;

                    AdlxGetDispSvcDel getSvc = GetVtblFn<AdlxGetDispSvcDel>(pSys, 3); // IADLXSystemVtbl::GetDisplaysServices
                    if (getSvc == null || getSvc(pSys, out pDispSvc) != 0 || !IsPlausiblePtr(pDispSvc)) break;

                    AdlxGetDisplaysDel getDisps = GetVtblFn<AdlxGetDisplaysDel>(pDispSvc, 4); // IADLXDisplayServicesVtbl::GetDisplays
                    AdlxGetFreeSyncDel getFs = GetVtblFn<AdlxGetFreeSyncDel>(pDispSvc, 9); // IADLXDisplayServicesVtbl::GetFreeSync
                    if (getDisps == null || getFs == null) break;
                    if (getDisps(pDispSvc, out pDispList) != 0 || !IsPlausiblePtr(pDispList)) break;

                    AdlxListUIntDel getBegin = GetVtblFn<AdlxListUIntDel>(pDispList, 5); // Begin
                    AdlxListUIntDel getEnd = GetVtblFn<AdlxListUIntDel>(pDispList, 6); // End
                    AdlxListAtDel getAt = GetVtblFn<AdlxListAtDel>(pDispList, 11); // At_DisplayList
                    if (getBegin == null || getEnd == null || getAt == null) break;

                    uint beg = getBegin(pDispList);
                    uint end = getEnd(pDispList);
                    if (end < beg) break;
                    uint dispCount = end - beg;
                    if (dispCount > 32u) dispCount = 32u;

                    bool natKnown = (natW > 0 && natH > 0);
                    int matchW = natKnown ? natW : 0;
                    int matchH = natKnown ? natH : 0;
                    bool allResRead = ((end - beg) <= 32u);
                    bool resMatchHzComplete = true;
                    int priMatchTotal = 0, priMatchValid = 0;
                    int resMatchTotal = 0, resMatchValid = 0;
                    // What the monitors say that could be the main one (by size and Hz, by size alone, all of them). Several of them are
                    // an answer, too, when they all say the same.
                    bool priSupp = false, resSupp = false, allSupp = false;
                    int priEnState = 0, resEnState = 0, allEnState = 0;
                    bool priSame = true, resSame = true, allSame = true;
                    int validCount = 0;

                    for (uint dIdx = 0; dIdx < dispCount; dIdx++)
                    {
                        uint i = beg + dIdx;
                        pDisp = IntPtr.Zero;
                        if (getAt(pDispList, i, out pDisp) != 0 || !IsPlausiblePtr(pDisp)) { allResRead = false; pDisp = IntPtr.Zero; continue; }

                        int dw = 0, dh = 0;
                        double dhz = 0;
                        int rcRes = -1, rcHz = -1;
                        AdlxDispResDel getRes = GetVtblFn<AdlxDispResDel>(pDisp, 8);
                        AdlxDispHzDel getHz = GetVtblFn<AdlxDispHzDel>(pDisp, 9);
                        if (getRes != null) rcRes = getRes(pDisp, out dw, out dh);
                        if (getHz != null) rcHz = getHz(pDisp, out dhz);
                        bool resOk = (rcRes == 0 && dw > 0 && dh > 0);
                        bool hzOk = (rcHz == 0 && dhz > 0.0 && dhz < 10000.0);
                        if (!resOk) allResRead = false;
                        bool isResMatch = (natKnown && resOk && dw == matchW && dh == matchH);
                        bool isPriMatch = false;
                        if (isResMatch)
                        {
                            resMatchTotal++;
                            if (!hzOk) resMatchHzComplete = false;
                            else if (priHz > 0 && Math.Abs(dhz - priHz) < 2.0) { isPriMatch = true; priMatchTotal++; }
                        }

                        pFs = IntPtr.Zero;
                        if (getFs(pDispSvc, pDisp, out pFs) == 0 && IsPlausiblePtr(pFs))
                        {
                            AdlxFsBoolDel isSuppFn = GetVtblFn<AdlxFsBoolDel>(pFs, 3);
                            AdlxFsBoolDel isEnFn = GetVtblFn<AdlxFsBoolDel>(pFs, 4);
                            byte bSupp = 0, bEn = 0;
                            if (isSuppFn != null && isSuppFn(pFs, out bSupp) == 0)
                            {
                                bool supp = (bSupp != 0);
                                int enState = 0;
                                if (supp)
                                {
                                    if (isEnFn != null && isEnFn(pFs, out bEn) == 0) enState = (bEn != 0) ? 1 : 0;
                                    else enState = -1;
                                }
                                validCount++;
                                if (validCount == 1) { allSupp = supp; allEnState = enState; }
                                else if (allSupp != supp || allEnState != enState) allSame = false;
                                if (isPriMatch)
                                {
                                    priMatchValid++;
                                    if (priMatchValid == 1) { priSupp = supp; priEnState = enState; }
                                    else if (priSupp != supp || priEnState != enState) priSame = false;
                                }
                                if (isResMatch)
                                {
                                    resMatchValid++;
                                    if (resMatchValid == 1) { resSupp = supp; resEnState = enState; }
                                    else if (resSupp != supp || resEnState != enState) resSame = false;
                                }
                            }
                            AdlxReleaseObj(pFs);
                            pFs = IntPtr.Zero;
                            if (_amdFaulted) { faulted = true; break; }
                        }
                        AdlxReleaseObj(pDisp);
                        pDisp = IntPtr.Zero;
                        if (_amdFaulted) { faulted = true; break; }
                    }

                    if (!faulted && validCount > 0)
                    {
                        bool allValid = ((end - beg) <= 32u && validCount == (int)(end - beg));
                        bool priMatched = (natKnown && allResRead && resMatchHzComplete && priHz > 0 && priMatchTotal > 0 && priMatchValid == priMatchTotal && priSame);
                        bool resMatched = (natKnown && allResRead && resMatchTotal > 0 && resMatchValid == resMatchTotal && resSame);
                        bool allAlike = (allValid && allSame);
                        bool finalSupp = priMatched ? priSupp : (resMatched ? resSupp : (allAlike && allSupp));
                        int finalEnState = priMatched ? priEnState : (resMatched ? resEnState : (allAlike ? allEnState : -1));
                        ApplyAmdVrrResult(info, finalSupp, finalEnState);
                    }
                } while (false);
            }
            catch (AccessViolationException)
            {
                faulted = true;
                _amdFaulted = true;
            }
            catch (SEHException)
            {
                faulted = true;
                _amdFaulted = true;
            }
            catch
            {
                faulted = true;
                _amdFaulted = true;
            }

            // Not in a process that is gone right after this: the library could still end it before it has given the answer
            if (!faulted && !_amdFaulted && !_endsAtOnce)
            {
                if (pFs != IntPtr.Zero) AdlxReleaseObj(pFs);
                if (pDisp != IntPtr.Zero) AdlxReleaseObj(pDisp);
                if (pDispList != IntPtr.Zero) AdlxReleaseObj(pDispList);
                if (pDispSvc != IntPtr.Zero) AdlxReleaseObj(pDispSvc);
                if (initialized && !_amdFaulted)
                {
                    try { AdlxTerminate(); }
                    catch { _amdFaulted = true; }
                }
            }
        }

        private static readonly object _vrrSync = new object();

        // AMD's library can end the whole program that asks it, by a fail-fast, which nothing in .NET can catch: opening PC Health Check
        // ended ZeroHook that way. So ZeroHook.exe starts itself once more for this one question (the launcher sets this), and how that
        // process ends is the answer. 0: it couldn't be started, 258: no answer in time. As a script the library is asked in here.
        public static Func<uint> AskFreeSyncOutside;
        const uint FreeSyncAnswer = 0x46530000u; // an exit code that is an answer, without its five flags
        static bool _endsAtOnce;

        // In that process: what AMD's library says, as its exit code
        public static uint AnswerFreeSync()
        {
            _endsAtOnce = true;
            GpuVrrInfo i = GetGpuVrrStatus();
            return FreeSyncAnswer | (i.Detected ? 1u : 0u) | (i.MonitorSupportsVrr ? 2u : 0u) | (i.ActiveOnPrimary ? 4u : 0u) | (i.StateUnknown ? 8u : 0u) | (i.NotAsked ? 16u : 0u);
        }

        static void AskAmdOutside(GpuVrrInfo info)
        {
            uint said = AskFreeSyncOutside();
            // The library doesn't end it every time, so it is asked once more. Not after it hung, or when no process could be started.
            if ((said & ~31u) != FreeSyncAnswer && said != 0u && said != 258u)
            {
                info.AskNote = "AMD's library ended the process that asked it (0x" + said.ToString("X8") + "), asked again";
                said = AskFreeSyncOutside();
            }
            if ((said & ~31u) != FreeSyncAnswer)
            {
                // Without an answer it isn't known, whatever the reason: asked in here, the library could end ZeroHook
                info.AskNote = (info.AskNote.Length > 0 ? info.AskNote + ": " : "") + "no answer from AMD's library (0x" + said.ToString("X8") + ")";
                ApplyAmdVrrResult(info, false, -1);
                return;
            }
            info.NotAsked = (said & 16u) != 0;
            if ((said & 1u) != 0) ApplyAmdVrrResult(info, (said & 2u) != 0, (said & 8u) != 0 ? -1 : (said & 4u) != 0 ? 1 : 0);
        }

        public static GpuVrrInfo GetGpuVrrStatus()
        {
            GpuVrrInfo info = new GpuVrrInfo();
            info.Detected = false;
            info.Vendor = "";
            info.TechName = "";
            info.NvVrrMode = -1;
            if (IntPtr.Size != 8) return info;

            string priDevId = "";
            string priName = "";
            int priHz = 0;
            for (uint i = 0; i < 32; i++)
            {
                DISPLAY_DEVICE dd = new DISPLAY_DEVICE();
                dd.cb = Marshal.SizeOf(dd);
                if (!EnumDisplayDevices(null, i, ref dd, 0)) break;
                if ((dd.StateFlags & 0x1) == 0) continue;
                bool isPri = (dd.StateFlags & 0x4) != 0;
                if (isPri || priDevId.Length == 0)
                {
                    priDevId = dd.DeviceID ?? "";
                    priName = dd.DeviceName ?? "";
                    priHz = 0;
                    DEVMODE cur = new DEVMODE();
                    cur.dmSize = (short)Marshal.SizeOf(cur);
                    if (EnumDisplaySettings(dd.DeviceName, -1, ref cur))
                    {
                        priHz = cur.dmDisplayFrequency;
                    }
                    if (isPri) break;
                }
            }

            bool outside = AskFreeSyncOutside != null && priDevId.IndexOf("VEN_1002", StringComparison.OrdinalIgnoreCase) >= 0 && File.Exists(Path.Combine(Environment.SystemDirectory, "amdadlx64.dll"));
            if (outside) AskAmdOutside(info);
            else lock (_vrrSync)
            {
                if (priDevId.IndexOf("VEN_10DE", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    if (File.Exists(Path.Combine(Environment.SystemDirectory, "nvapi64.dll")))
                        QueryNvidiaVrr(info);
                }
                else if (priDevId.IndexOf("VEN_1002", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    if (File.Exists(Path.Combine(Environment.SystemDirectory, "amdadlx64.dll")))
                    {
                        int natW = 0, natH = 0;
                        if (priName.Length > 0)
                        {
                            Dictionary<string, string> amdConnectors = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                            Dictionary<string, int> activePathCounts;
                            bool allSourcesRead;
                            Dictionary<string, List<int[]>> prefMap = GetPreferredModesByDevice(amdConnectors, out activePathCounts, out allSourcesRead);
                            int priPathCount;
                            List<int[]> priPrefs;
                            if (allSourcesRead && activePathCounts.TryGetValue(priName, out priPathCount) && priPathCount == 1 && prefMap.TryGetValue(priName, out priPrefs) && priPrefs != null && priPrefs.Count == 1 && priPrefs[0].Length >= 2)
                            {
                                natW = priPrefs[0][0];
                                natH = priPrefs[0][1];
                            }
                        }
                        QueryAmdVrr(info, priHz, natW, natH);
                    }
                }
            }
            info.DeviceName = priName;
            // A monitor with NVIDIA's G-SYNC module has a way of its own to go below its range
            if (info.ActiveOnPrimary && !info.StateUnknown && !info.IsTrueGsync) info.MinHz = ReadVrrFloor(priName, info.Vendor == "AMD", priHz);
            return info;
        }

        // The lowest refresh rate of a screen's variable refresh, from what its monitor told Windows about itself (EDID). 0 when it
        // isn't clear, also for two monitors that show the same picture.
        static int ReadVrrFloor(string device, bool amd, int hz)
        {
            try
            {
                Dictionary<string, string> plugs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                GetPreferredModesByDevice(plugs);
                string plug, path = null;
                if (!plugs.TryGetValue(device, out plug)) return 0;
                if (plug != "HDMI" && plug != "DisplayPort" && plug != "USB-C" && plug != "Built-in") return 0;
                for (uint j = 0; j < 16; j++)
                {
                    DISPLAY_DEVICE mon = new DISPLAY_DEVICE();
                    mon.cb = Marshal.SizeOf(mon);
                    if (!EnumDisplayDevices(device, j, ref mon, 1)) break; // EDD_GET_DEVICE_INTERFACE_NAME
                    if ((mon.StateFlags & 0x1) == 0) continue;
                    if (path != null) return 0;
                    path = mon.DeviceID ?? "";
                }
                string[] part = (path ?? "").Split('#'); // \\?\DISPLAY#ABC1234#5&1a2b3c&0&UID256#{...}
                if (part.Length != 4) return 0;
                using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey("SYSTEM\\CurrentControlSet\\Enum\\DISPLAY\\" + part[1] + "\\" + part[2] + "\\Device Parameters", false))
                {
                    byte[] edid = k == null ? null : k.GetValue("EDID") as byte[];
                    if (edid == null) return 0;
                    // Blocks that the monitor's driver or a tool has put in the place of the monitor's own
                    using (Microsoft.Win32.RegistryKey own = k.OpenSubKey("EDID_OVERRIDE", false))
                    {
                        for (int b = 0; own != null && b < 8; b++)
                        {
                            byte[] block = own.GetValue(b.ToString()) as byte[];
                            if (block == null || block.Length != 128) continue;
                            if (edid.Length < 128 * (b + 1)) Array.Resize(ref edid, 128 * (b + 1));
                            block.CopyTo(edid, 128 * b);
                        }
                    }
                    return VrrFloorOf(edid, plug == "HDMI", amd, hz);
                }
            }
            catch { return 0; }
        }

        // The same from the monitor's data alone, with the numbers that the graphics drivers go by: over HDMI the block of the HDMI
        // Forum (for AMD's driver also AMD's own), over DisplayPort the DisplayID block for the refresh rate in use, or without one
        // the range in the first block. 0 when the data are damaged, when they contradict each other, or when a number can't be right.
        public static int VrrFloorOf(byte[] edid, bool hdmi, bool amd, int hz)
        {
            if (edid == null || edid.Length < 128 || edid.Length % 128 != 0) return 0;
            for (int i = 0; i < 8; i++) { if (edid[i] != (i == 0 || i == 7 ? 0 : 0xFF)) return 0; }
            // The first block says how many follow. Monitors with HDMI 2.1 can name more at the start of the second one (HF-EEODB). What
            // stands behind them is left over, for example after a tool has put shorter data in their place.
            int blocks = 1 + edid[126];
            if (blocks > 1 && edid.Length >= 256 && edid[128] == 0x02 && edid[129] >= 3 && edid[130] >= 7 && edid[132] == 0xE2 && edid[133] == 0x78)
                blocks = Math.Max(blocks, 1 + edid[134]);
            List<int[]> said = new List<int[]>(), now = new List<int[]>(); // lowest and highest refresh rate; now: for the one in use
            for (int at = 0; at < edid.Length && at < 128 * blocks; at += 128)
            {
                int sum = 0;
                for (int i = 0; i < 128; i++) sum += edid[at + i];
                if ((sum & 0xFF) != 0) return 0;
                if (at == 0)
                {
                    for (int i = 54; !hdmi && i <= 108; i += 18)
                    {
                        if (edid[i] != 0 || edid[i + 1] != 0 || edid[i + 2] != 0 || edid[i + 3] != 0xFD) continue;
                        int more = edid[i + 4] & 3; // 2: the highest is 255 more than its byte says, 3: both are
                        said.Add(new int[] { edid[i + 5] + (more == 3 ? 255 : 0), edid[i + 6] + (more >= 2 ? 255 : 0) });
                    }
                }
                else if (edid[at] == 0x02) // CTA-861: blocks with a tag and a length in their first byte
                {
                    int end = at + Math.Min((int)edid[at + 2], 127);
                    for (int i = at + 4; i < end; )
                    {
                        int len = edid[i] & 0x1F, tag = edid[i] >> 5;
                        if (i + len >= end) return 0;
                        if (hdmi && len >= 10 && ((tag == 3 && edid[i + 1] == 0xD8 && edid[i + 2] == 0x5D && edid[i + 3] == 0xC4) || (tag == 7 && edid[i + 1] == 0x79)))
                            said.Add(new int[] { edid[i + 9] & 0x3F, ((edid[i + 9] & 0xC0) << 2) | edid[i + 10] });
                        else if (hdmi && amd && len >= 8 && tag == 3 && edid[i + 1] == 0x1A && edid[i + 2] == 0 && edid[i + 3] == 0)
                            said.Add(new int[] { edid[i + 6], edid[i + 4] >= 3 && len >= 15 ? edid[i + 14] | ((edid[i + 15] & 3) << 8) : edid[i + 7] });
                        i += len + 1;
                    }
                }
                else if (edid[at] == 0x70 && !hdmi && edid[at + 1] >= 0x20) // DisplayID 2: blocks with a tag, a revision and a length
                {
                    if (edid[at + 2] > 121) return 0; // two bytes with sums come behind it
                    int end = at + 5 + edid[at + 2];
                    for (int i = at + 5; i + 3 <= end && (edid[i] != 0 || edid[i + 2] != 0); )
                    {
                        int len = edid[i + 2], size = 6 + ((edid[i + 1] >> 4) & 7);
                        if (i + 3 + len > end) return 0;
                        for (int p = i + 3; edid[i] == 0x2B && p + size <= i + 3 + len; p += size) // Adaptive-Sync, one range each
                        {
                            int top = 1 + edid[p + 3] + ((edid[p + 4] & 3) << 8);
                            if (Math.Abs(top - hz) <= 1 && edid[p + 2] > 0) now.Add(new int[] { edid[p + 2], top });
                        }
                        i += 3 + len;
                    }
                }
            }
            if (now.Count > 0) said = now;
            int floor = 0;
            foreach (int[] r in said)
            {
                if (r[0] == 0) continue;
                if (floor != 0 && r[0] != floor) return 0;
                // The refresh rate in use lies above the range (255 can stand for more: the byte ends there)
                if (r[1] > 0 && r[1] != 255 && r[1] < hz - 1) return 0;
                floor = r[0];
            }
            // Under 1.1 times its lowest rate, the drivers don't use variable refresh
            return floor >= 20 && floor <= 100 && 10 * hz >= 11 * floor ? floor : 0;
        }
    }
}

// --- 6. DpcBench (ZhDpcTimer, ZhDpcSnap, ZhEtlDpcParser) ---
namespace ZeroHook.DpcBench
{
    public sealed class ZhDpcTimerResult
    {
        public int Count;
        public bool HighResolution;
        public double TimerResMs;
        public double MedianUs;
        public double P90ExtraUs;
        public double P99ExtraUs;
        public double P999ExtraUs;
        public double WorstExtraUs;
        public int Over100;
        public int Over500;
        public int Over1000;
        public int Over2000;
        public int GcSkipped;
        public int GcOver500;
        public bool EcoQosDisabled;
        // The slowest that Windows' clock was while this measured, in ms; TimerResMs is what it was before (ZhDpcTimer.AskForClock)
        public double ClockMs;
        // How long the PC slept or stood still meanwhile, 0 when it didn't
        public double SleptSec;
        // The measured seconds, without that
        public double Seconds;
        public ZhDpcTimerSpike[] WorstStalls;
        // All over 1 ms, the longest first and 32 at most (ZhEtlDpcParser.StallSpans)
        public ZhDpcTimerSpike[] LongStalls;
    }

    public sealed class ZhDpcTimerSpike
    {
        public double ExtraUs;
        public double AtSec;
    }

    public sealed class ZhDpcPowerStatus
    {
        public bool Ok;
        public bool OnBattery;
        public int BatteryPercent;
        public bool BatterySaver;
    }

    public static class ZhDpcTimer
    {
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern IntPtr CreateWaitableTimerExW(IntPtr attributes, string name, uint flags, uint access);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool SetWaitableTimer(IntPtr timer, ref long dueTime, int period, IntPtr completion, IntPtr argument, bool resume);
        [DllImport("kernel32.dll")]
        static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);
        [DllImport("kernel32.dll")]
        static extern bool CloseHandle(IntPtr handle);
        [DllImport("kernel32.dll")]
        static extern IntPtr GetCurrentThread();
        [DllImport("kernel32.dll")]
        static extern bool SetThreadPriority(IntPtr thread, int priority);
        [DllImport("winmm.dll")]
        static extern uint timeBeginPeriod(uint milliseconds);
        [DllImport("winmm.dll")]
        static extern uint timeEndPeriod(uint milliseconds);
        [DllImport("ntdll.dll")]
        static extern int NtQueryTimerResolution(out uint max, out uint min, out uint cur);
        [StructLayout(LayoutKind.Sequential)]
        struct THREAD_POWER_THROTTLING_STATE
        {
            public uint Version;
            public uint ControlMask;
            public uint StateMask;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool SetThreadInformation(IntPtr thread, int infoClass, ref THREAD_POWER_THROTTLING_STATE info, uint size);
        [DllImport("kernel32.dll")]
        static extern IntPtr GetCurrentProcess();
        // PROCESS_POWER_THROTTLING_STATE looks the same
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool SetProcessInformation(IntPtr process, int infoClass, ref THREAD_POWER_THROTTLING_STATE info, uint size);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool GetProcessInformation(IntPtr process, int infoClass, ref THREAD_POWER_THROTTLING_STATE info, uint size);
        [StructLayout(LayoutKind.Sequential)]
        struct SYSTEM_POWER_STATUS
        {
            public byte ACLineStatus;
            public byte BatteryFlag;
            public byte BatteryLifePercent;
            public byte SystemStatusFlag;
            public int BatteryLifeTime;
            public int BatteryFullLifeTime;
        }

        [DllImport("kernel32.dll")]
        static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS status);
        [DllImport("kernel32.dll")]
        static extern uint SetThreadExecutionState(uint flags);
        // Windows' time without the time it slept, in steps of 100 ns
        [DllImport("kernel32.dll")]
        static extern bool QueryUnbiasedInterruptTime(out ulong time);

        static readonly object sync = new object();
        static volatile bool cancelFlag;
        static volatile bool running;
        static Thread worker;
        public static volatile ZhDpcTimerResult LastResult;
        // The measured seconds as QueryPerformanceCounter (Stopwatch) values, from the first sample's start to the last
        // sample's end; 0 until a measurement has taken a sample. ZhEtlDpcParser.Parse counts only the kernel trace's
        // events inside them, so ZeroHook starting the trace before them and stopping it after them isn't counted.
        static long windowStartQpc;
        static long windowEndQpc;
        public static long WindowStartQpc { get { return Interlocked.Read(ref windowStartQpc); } }
        public static long WindowEndQpc { get { return Interlocked.Read(ref windowEndQpc); } }

        public static bool IsRunning { get { return running; } }

        // Windows' clock only ticks as fast as the programs ask for. When none of them does, it stands at 15.6 ms, and the
        // timer this measures with then comes one tick (0.5 ms) late now and then: the same PC shows 0.5 ms as its worst
        // delay or 0.15 ms, depending on which programs are open. Games ask for 1 ms or less, so a check without a game does
        // too while it measures. Windows 11 doesn't listen to a program whose window is minimized or covered, unless that
        // program insists on it (4: PROCESS_POWER_THROTTLING_IGNORE_TIMER_RESOLUTION, off). What else was set there stays.
        // Only one measurement runs at a time.
        static bool clockAsked, policyChanged;
        static THREAD_POWER_THROTTLING_STATE policyWas;

        static void AskForClock()
        {
            try { clockAsked = timeBeginPeriod(1) == 0; } catch { }
            if (!clockAsked || !IsWindows11OrLater()) return;
            try
            {
                uint size = (uint)Marshal.SizeOf(typeof(THREAD_POWER_THROTTLING_STATE));
                policyWas = new THREAD_POWER_THROTTLING_STATE();
                policyWas.Version = 1u;
                if (!GetProcessInformation(GetCurrentProcess(), 4, ref policyWas, size)) return;
                THREAD_POWER_THROTTLING_STATE p = policyWas;
                p.ControlMask |= 4u;
                p.StateMask &= ~4u;
                policyChanged = SetProcessInformation(GetCurrentProcess(), 4, ref p, size);
            }
            catch { }
        }

        static void GiveClockBack()
        {
            if (policyChanged)
            {
                policyChanged = false;
                try { SetProcessInformation(GetCurrentProcess(), 4, ref policyWas, (uint)Marshal.SizeOf(typeof(THREAD_POWER_THROTTLING_STATE))); } catch { }
            }
            if (clockAsked)
            {
                clockAsked = false;
                try { timeEndPeriod(1); } catch { }
            }
        }

        // Windows' clock right now, in ms; 0 when it can't be read
        static double ClockNow()
        {
            try
            {
                uint tMax, tMin, tCur;
                if (NtQueryTimerResolution(out tMax, out tMin, out tCur) == 0) return tCur / 10000.0;
            }
            catch { }
            return 0.0;
        }

        public static void Start(int seconds) { Start(seconds, false); }

        // holdClock: in a check without a game (AskForClock). In a game, the clock stays as the game has it.
        public static void Start(int seconds, bool holdClock)
        {
            if (seconds < 1) seconds = 1;
            if (seconds > 3600) seconds = 3600;
            lock (sync)
            {
                if (running) return;
                cancelFlag = false;
                LastResult = null;
                Interlocked.Exchange(ref windowStartQpc, 0L);
                Interlocked.Exchange(ref windowEndQpc, 0L);
                running = true;
                try
                {
                    Thread w = new Thread(delegate() { Run(seconds, holdClock); });
                    w.IsBackground = true;
                    worker = w;
                    w.Start();
                }
                catch
                {
                    running = false;
                    worker = null;
                    throw;
                }
            }
        }

        public static void Cancel() { cancelFlag = true; }
        public static void Join()
        {
            Thread w;
            lock (sync) { w = worker; }
            if (w != null) w.Join();
        }

        // Keeps the screen on and the PC awake while a check runs (on), or ends that (off). The request belongs to the
        // calling thread and Windows ends it when that thread ends, so it never outlasts ZeroHook; nothing is saved.
        public static bool KeepAwake(bool on)
        {
            // ES_CONTINUOUS | ES_SYSTEM_REQUIRED | ES_DISPLAY_REQUIRED, or ES_CONTINUOUS alone to end the request
            return SetThreadExecutionState(on ? 0x80000003u : 0x80000000u) != 0;
        }

        public static ZhDpcPowerStatus GetPowerStatus()
        {
            ZhDpcPowerStatus ps = new ZhDpcPowerStatus();
            ps.BatteryPercent = -1;
            try
            {
                SYSTEM_POWER_STATUS s;
                if (GetSystemPowerStatus(out s))
                {
                    ps.Ok = true;
                    ps.OnBattery = (s.ACLineStatus == 0 && (s.BatteryFlag & 128) == 0);
                    ps.BatteryPercent = (s.BatteryLifePercent <= 100) ? (int)s.BatteryLifePercent : -1;
                    ps.BatterySaver = (s.SystemStatusFlag == 1);
                }
            }
            catch { }
            return ps;
        }

        // True on Windows 11+ (build >= 22000), where background EcoQoS throttling applies.
        public static bool IsWindows11OrLater()
        {
            try
            {
                using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion", false))
                {
                    if (k != null)
                    {
                        object v = k.GetValue("CurrentBuildNumber");
                        int b;
                        if (v != null && int.TryParse(v.ToString(), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out b))
                            return b >= 22000;
                    }
                }
            }
            catch { }
            try
            {
                Version os = Environment.OSVersion.Version;
                return os.Major > 10 || (os.Major == 10 && os.Build >= 22000);
            }
            catch { }
            return false;
        }

        static double Quantile(double[] sorted, double q)
        {
            int i = (int)Math.Round(q * (sorted.Length - 1));
            if (i < 0) i = 0;
            if (i >= sorted.Length) i = sorted.Length - 1;
            return sorted[i];
        }

        public static ZhDpcTimerResult Summarize(double[] late, bool[] gc, int n, bool hiRes, double timerResMs)
        {
            return Summarize(late, gc, null, n, hiRes, timerResMs);
        }

        public static ZhDpcTimerResult Summarize(double[] late, bool[] gc, double[] atSec, int n, bool hiRes, double timerResMs)
        {
            ZhDpcTimerResult res = new ZhDpcTimerResult();
            res.HighResolution = hiRes;
            res.TimerResMs = timerResMs;
            res.WorstStalls = new ZhDpcTimerSpike[0];
            res.LongStalls = new ZhDpcTimerSpike[0];
            if (late == null || n <= 0) return res;
            if (n > late.Length) n = late.Length;
            int cleanCount = 0;
            for (int i = 0; i < n; i++)
            {
                bool isGc = (gc != null && i < gc.Length && gc[i]);
                if (!isGc) cleanCount++;
            }
            bool useCleanOnly = (cleanCount > 0);
            int useN = useCleanOnly ? cleanCount : n;
            double[] vals = new double[useN];
            int vi = 0;
            for (int i = 0; i < n; i++)
            {
                bool isGc = (gc != null && i < gc.Length && gc[i]);
                if (useCleanOnly && isGc) continue;
                vals[vi++] = late[i];
            }
            Array.Sort(vals);
            double med = Quantile(vals, 0.5);
            res.Count = useN;
            res.MedianUs = med;
            ZhDpcTimerSpike[] topStalls = new ZhDpcTimerSpike[3];
            int stallCount = 0;
            System.Collections.Generic.List<ZhDpcTimerSpike> longStalls = new System.Collections.Generic.List<ZhDpcTimerSpike>();
            for (int i = 0; i < n; i++)
            {
                bool isGc = (gc != null && i < gc.Length && gc[i]);
                double ex = late[i] - med;
                if (isGc)
                {
                    res.GcSkipped++;
                    if (ex > 500.0) res.GcOver500++;
                    if (useCleanOnly) continue;
                }
                if (ex > 100.0) res.Over100++;
                if (ex > 500.0)
                {
                    res.Over500++;
                    if (atSec != null && i < atSec.Length && (stallCount < 3 || ex > topStalls[2].ExtraUs))
                    {
                        ZhDpcTimerSpike ts = new ZhDpcTimerSpike();
                        ts.ExtraUs = ex;
                        ts.AtSec = atSec[i];
                        int pos = stallCount < 3 ? stallCount : 2;
                        if (stallCount < 3) stallCount++;
                        while (pos > 0 && topStalls[pos - 1].ExtraUs < ex)
                        {
                            topStalls[pos] = topStalls[pos - 1];
                            pos--;
                        }
                        topStalls[pos] = ts;
                    }
                }
                if (ex > 1000.0) res.Over1000++;
                if (ex > 2000.0) res.Over2000++;
                if (ex > 1000.0 && atSec != null && i < atSec.Length)
                {
                    ZhDpcTimerSpike ls = new ZhDpcTimerSpike();
                    ls.ExtraUs = ex;
                    ls.AtSec = atSec[i];
                    longStalls.Add(ls);
                }
            }
            if (stallCount > 0)
            {
                ZhDpcTimerSpike[] trimmed = new ZhDpcTimerSpike[stallCount];
                for (int k = 0; k < stallCount; k++) trimmed[k] = topStalls[k];
                res.WorstStalls = trimmed;
            }
            res.P90ExtraUs = Quantile(vals, 0.90) - med;
            res.P99ExtraUs = Quantile(vals, 0.99) - med;
            res.P999ExtraUs = Quantile(vals, 0.999) - med;
            res.WorstExtraUs = vals[useN - 1] - med;
            longStalls.Sort(delegate(ZhDpcTimerSpike x, ZhDpcTimerSpike y) { return y.ExtraUs.CompareTo(x.ExtraUs); });
            if (longStalls.Count > 32) longStalls.RemoveRange(32, longStalls.Count - 32);
            res.LongStalls = longStalls.ToArray();
            return res;
        }

        static void Run(int seconds, bool holdClock)
        {
            if (seconds < 1) seconds = 1;
            if (seconds > 3600) seconds = 3600;
            System.Runtime.GCLatencyMode prevGcMode = System.Runtime.GCSettings.LatencyMode;
            bool changedGcMode = false;
            IntPtr timer = IntPtr.Zero;
            bool beganPeriod = false;
            bool ecoQosDisabled = false;
            try
            {
                // What the other programs ask for: read before ZeroHook asks too
                double timerResMs = ClockNow();
                SetThreadPriority(GetCurrentThread(), 15);
                if (IsWindows11OrLater())
                {
                    try
                    {
                        THREAD_POWER_THROTTLING_STATE pts = new THREAD_POWER_THROTTLING_STATE();
                        pts.Version = 1u;
                        pts.ControlMask = 1u; // THREAD_POWER_THROTTLING_EXECUTION_SPEED
                        pts.StateMask = 0u;   // HighQoS: opt out of Windows 11 background EcoQoS throttling while measuring
                        ecoQosDisabled = SetThreadInformation(GetCurrentThread(), 3, ref pts, (uint)Marshal.SizeOf(typeof(THREAD_POWER_THROTTLING_STATE)));
                    }
                    catch { }
                }
                if (holdClock) AskForClock();
                timer = CreateWaitableTimerExW(IntPtr.Zero, null, 0x2, 0x1F0003);
                bool hiRes = timer != IntPtr.Zero;
                if (!hiRes)
                {
                    timer = CreateWaitableTimerExW(IntPtr.Zero, null, 0, 0x1F0003);
                    if (timer == IntPtr.Zero) return;
                    beganPeriod = (timeBeginPeriod(1) == 0);
                }
                long freq = Stopwatch.Frequency;
                int max = seconds * 1000 + 200;
                double[] late = new double[max];
                bool[] gc = new bool[max];
                double[] atSec = new double[max];
                try
                {
                    System.Runtime.GCSettings.LatencyMode = System.Runtime.GCLatencyMode.SustainedLowLatency;
                    changedGcMode = true;
                }
                catch { }
                // 1.25 ms sits mid-way between 0.500 ms / 0.507 ms / 1.000 ms clock ticks so custom
                // 0.500 ms timer resolution cannot cause a bimodal +500 us quantization split.
                long due = -12500L; // 1.25 ms
                // Discard 5 cold warm-up ticks (~6.25 ms) before anchoring WindowStartQpc so initial thread/timer
                // wake-up jitter never pollutes the first samples.
                for (int wu = 0; wu < 5 && !cancelFlag; wu++)
                {
                    if (!SetWaitableTimer(timer, ref due, 0, IntPtr.Zero, IntPtr.Zero, false)) break;
                    if (WaitForSingleObject(timer, 5000u) != 0u) break;
                }
                // Looked at again every 1.5 s or so: a game can change it, and Windows can refuse
                double clockMs = ClockNow();
                long first = Stopwatch.GetTimestamp();
                long stop = first + (long)seconds * freq;
                long lastEnd = first;
                ulong awake0 = 0, awake1 = 0;
                bool hasAwake = QueryUnbiasedInterruptTime(out awake0);
                long pause = 2 * freq, paused = 0, pausedInside = 0;
                int n = 0;
                while (n < max && !cancelFlag)
                {
                    int c0 = GC.CollectionCount(0);
                    int c1 = GC.CollectionCount(1);
                    int c2 = GC.CollectionCount(2);
                    long s = Stopwatch.GetTimestamp();
                    if (s >= stop) break;
                    if (!SetWaitableTimer(timer, ref due, 0, IntPtr.Zero, IntPtr.Zero, false)) break;
                    bool rang = WaitForSingleObject(timer, 5000u) == 0u;
                    long e = Stopwatch.GetTimestamp();
                    // Seconds instead of 1.25 ms: the PC slept or stood still, which is no delay of the timer. (Without that,
                    // a wait that ends without the timer takes the 5 s.) When the check's time was over at the end of it, the
                    // measured seconds end before it.
                    if (e - s > pause && (rang || e - s > 7 * freq))
                    {
                        paused += e - s;
                        if (e < stop) { lastEnd = e; pausedInside += e - s; }
                        continue;
                    }
                    if (!rang) break;
                    late[n] = (e - s) * 1000000.0 / freq - 1250.0;
                    gc[n] = GC.CollectionCount(0) != c0 || GC.CollectionCount(1) != c1 || GC.CollectionCount(2) != c2;
                    atSec[n] = (s - first) / (double)freq;
                    lastEnd = e;
                    n++;
                    if (n % 1000 == 0) clockMs = Math.Max(clockMs, ClockNow());
                }
                // Before the sums: a game that closes meanwhile takes its request for a faster clock with it
                clockMs = Math.Max(clockMs, ClockNow());
                double slept = paused / (double)freq;
                if (hasAwake && QueryUnbiasedInterruptTime(out awake1) && awake1 >= awake0)
                    slept = Math.Max(slept, (Stopwatch.GetTimestamp() - first) / (double)freq - (awake1 - awake0) / 1e7);
                if (n > 0)
                {
                    Interlocked.Exchange(ref windowStartQpc, first);
                    Interlocked.Exchange(ref windowEndQpc, lastEnd);
                }

                ZhDpcTimerResult summary = Summarize(late, gc, atSec, n, hiRes, timerResMs);
                summary.EcoQosDisabled = ecoQosDisabled;
                summary.ClockMs = clockMs;
                summary.SleptSec = slept >= 1.0 ? slept : 0.0;
                summary.Seconds = Math.Max(0.0, (lastEnd - first - pausedInside) / (double)freq);
                LastResult = summary;
            }
            catch { }
            finally
            {
                if (ecoQosDisabled)
                {
                    try
                    {
                        THREAD_POWER_THROTTLING_STATE resetPts = new THREAD_POWER_THROTTLING_STATE();
                        resetPts.Version = 1u;
                        resetPts.ControlMask = 0u;
                        resetPts.StateMask = 0u;
                        SetThreadInformation(GetCurrentThread(), 3, ref resetPts, (uint)Marshal.SizeOf(typeof(THREAD_POWER_THROTTLING_STATE)));
                    }
                    catch { }
                }
                if (beganPeriod) { try { timeEndPeriod(1); } catch { } }
                GiveClockBack();
                if (timer != IntPtr.Zero) { try { CloseHandle(timer); } catch { } }
                if (changedGcMode)
                {
                    try { System.Runtime.GCSettings.LatencyMode = prevGcMode; }
                    catch { }
                }
                running = false;
            }
        }
    }

    public sealed class ZhDpcCpuRow
    {
        public int Cpu;
        public double DpcPct;
        public double IrqPct;
        public double IrqPerSec;
        public double DpcPerSec;
        public double SwitchesPerSec;
    }

    public sealed class ZhDpcSnap : IDisposable
    {
        [DllImport("ntdll.dll")]
        static extern int NtQuerySystemInformation(int infoClass, [Out] byte[] info, int length, out int returnLength);

        const int CpuSize = 48;
        const int IrqSize = 24;
        const int MaxCpus = 256;

        readonly byte[] cpuBuf = new byte[CpuSize * MaxCpus];
        readonly byte[] irqBuf = new byte[IrqSize * MaxCpus];
        int cpuLen, irqLen;
        public long Tick;
        public bool Ok;

        public ZhDpcSnap() { }

        public void Take()
        {
            Tick = Stopwatch.GetTimestamp();
            Ok = NtQuerySystemInformation(8, cpuBuf, cpuBuf.Length, out cpuLen) == 0
              && NtQuerySystemInformation(23, irqBuf, irqBuf.Length, out irqLen) == 0;
        }

        public void Dispose()
        {
            Ok = false;
        }

        public static ZhDpcCpuRow[] Diff(ZhDpcSnap a, ZhDpcSnap b)
        {
            if (a == null || b == null || !a.Ok || !b.Ok)
                return new ZhDpcCpuRow[0];
            int n = Math.Min(a.cpuLen / CpuSize, b.cpuLen / CpuSize);
            int nIrq = Math.Min(a.irqLen / IrqSize, b.irqLen / IrqSize);
            if (nIrq < n) n = nIrq;
            if (n > MaxCpus) n = MaxCpus;
            double secs = (b.Tick - a.Tick) / (double)Stopwatch.Frequency;
            if (n <= 0 || secs <= 0) return new ZhDpcCpuRow[0];
            ZhDpcCpuRow[] rows = new ZhDpcCpuRow[n];
            for (int c = 0; c < n; c++)
            {
                int p = c * CpuSize;
                int q = c * IrqSize;
                ZhDpcCpuRow r = new ZhDpcCpuRow();
                r.Cpu = c;
                r.DpcPct = (BitConverter.ToInt64(b.cpuBuf, p + 24) - BitConverter.ToInt64(a.cpuBuf, p + 24)) / (secs * 1e5);
                r.IrqPct = (BitConverter.ToInt64(b.cpuBuf, p + 32) - BitConverter.ToInt64(a.cpuBuf, p + 32)) / (secs * 1e5);
                r.IrqPerSec = unchecked(BitConverter.ToUInt32(b.cpuBuf, p + 40) - BitConverter.ToUInt32(a.cpuBuf, p + 40)) / secs;
                r.DpcPerSec = unchecked(BitConverter.ToUInt32(b.irqBuf, q + 4) - BitConverter.ToUInt32(a.irqBuf, q + 4)) / secs;
                r.SwitchesPerSec = unchecked(BitConverter.ToUInt32(b.irqBuf, q) - BitConverter.ToUInt32(a.irqBuf, q)) / secs;
                rows[c] = r;
            }
            return rows;
        }
    }

    public sealed class ZhDriverDpcRow
    {
        public string Kind;
        public string Driver;
        public double CallsPerSec;
        public double AvgUs;
        public double MaxUs;
        public double TotalUs;
        public int OverLimit;
        public int Over250;
        public int Over500;
        public int Over1000;
        // The share of its calls on its main CPUs, and how long they took on each CPU, in us, without interrupts that came in between
        public string TopCpus;
        public double[] CpuUs;
    }

    public sealed class ZhDpcSpikeRow
    {
        public double Us;
        public string Kind;
        public string Driver;
        public int Cpu;
        public double AtSec;
        public double PreemptedIsrUs;
        public double ExclusiveUs;
        public string PreemptedByDriver;
    }

    // Long DPCs or ISRs of one driver that come at a fixed interval, as something that asks for them on a timer makes them
    public sealed class ZhDpcRhythm
    {
        public string Kind;      // "DPC" or "ISR"
        public string Driver;
        public double EverySec;  // the interval
        public int Count;        // how many times one came at that interval (several within 50 ms are one time)
        public double MaxUs;     // the longest of these: a longer one that came in between says nothing about the rhythm

        // The interval of a row of moments (in seconds, in time order), 0 when they have none. seconds: the measured ones.
        // Moments under 50 ms apart are one. At least 6 are needed, over at least half of the check. The interval is the
        // usual gap, from 0.2 s on; at least 5 gaps are that long (within 10%), and at least 80% of all are that long or
        // two or three times as long (one or two in between were too short to count). Random moments pass in about
        // 1 of 10,000 cases at most.
        public static double Find(IList<double> at, double seconds)
        {
            int times;
            return Find(at, seconds, new bool[at.Count], out times);
        }

        // on: which of the moments keep that interval to one next to them; times: how many of them, those under 50 ms apart as one
        static double Find(IList<double> at, double seconds, bool[] on, out int times)
        {
            times = 0;
            List<double> t = new List<double>();
            int[] own = new int[at.Count];
            for (int i = 0; i < own.Length; i++) { if (i == 0 || at[i] - at[i - 1] > 0.05) t.Add(at[i]); own[i] = t.Count - 1; }
            int n = t.Count - 1;
            if (n < 5 || t[n] - t[0] < 0.5 * seconds) return 0.0;
            double[] gap = new double[n];
            for (int i = 0; i < n; i++) gap[i] = t[i + 1] - t[i];
            double[] sorted = (double[])gap.Clone();
            Array.Sort(sorted);
            double every = sorted[n / 2], sum = 0.0;
            if (every < 0.2) return 0.0;
            int near = 0;
            foreach (double g in gap) { if (Math.Abs(g - every) <= 0.1 * every) { sum += g; near++; } }
            every = sum / near;
            int one = 0, fits = 0;
            bool[] beat = new bool[n + 1];
            for (int i = 0; i < n; i++)
            {
                double k = Math.Round(gap[i] / every);
                if (k < 1.0 || k > 3.0 || Math.Abs(gap[i] - k * every) > 0.1 * every) continue;
                fits++;
                if (k == 1.0) one++;
                beat[i] = true;
                beat[i + 1] = true;
            }
            if (one < 5 || fits < 0.8 * n) return 0.0;
            foreach (bool b in beat) { if (b) times++; }
            for (int i = 0; i < own.Length; i++) on[i] = beat[own[i]];
            return every;
        }

        // For each driver's long DPCs and ISRs: Key is the kind and the name, the values are the start in seconds and the length
        internal static ZhDpcRhythm[] From(Dictionary<string, List<KeyValuePair<double, double>>> all, double seconds)
        {
            List<ZhDpcRhythm> res = new List<ZhDpcRhythm>();
            foreach (KeyValuePair<string, List<KeyValuePair<double, double>>> kv in all)
            {
                if (kv.Value.Count < 6) continue;
                kv.Value.Sort(delegate(KeyValuePair<double, double> x, KeyValuePair<double, double> y) { return x.Key.CompareTo(y.Key); });
                List<double> at = new List<double>(kv.Value.Count);
                foreach (KeyValuePair<double, double> v in kv.Value) at.Add(v.Key);
                bool[] on = new bool[at.Count];
                int times;
                double every = Find(at, seconds, on, out times);
                if (every <= 0.0) continue;
                ZhDpcRhythm r = new ZhDpcRhythm();
                r.Kind = kv.Key.Substring(0, 3);
                r.Driver = kv.Key.Substring(3);
                r.EverySec = every;
                r.Count = times;
                for (int i = 0; i < on.Length; i++) { if (on[i] && kv.Value[i].Value > r.MaxUs) r.MaxUs = kv.Value[i].Value; }
                res.Add(r);
            }
            res.Sort(delegate(ZhDpcRhythm x, ZhDpcRhythm y) { return y.MaxUs.CompareTo(x.MaxUs); });
            return res.ToArray();
        }
    }

    public sealed class ZhEtlParseResult
    {
        public bool Ok;
        public string Error;
        public double SpanSeconds;
        public int KernelImages;
        public int TotalEvents;
        public ZhDriverDpcRow[] TopDpc;
        public ZhDriverDpcRow[] TopIsr;
        public ZhDpcSpikeRow[] WorstSpikes;
        public ZhDpcSpikeRow HighestEvent;
        // For the frame-time graph (ZhFrameGraph): the longest DPC or ISR over 250 us that began in each of its columns,
        // in time order, with AtSec counted from the measured seconds' start. Only when Windowed.
        public ZhDpcSpikeRow[] GraphSpikes;
        // Windowed: only the events inside the measured seconds were counted (see ZhDpcTimer.WindowStartQpc), and
        // SpanSeconds is their length. TraceSpanSeconds: the whole trace's, from its first event to its last.
        // WindowOffsetSec: seconds between WindowStartQpc and the effective ETL window start (0 when exact, -1 when unwindowed).
        public bool Windowed;
        public double TraceSpanSeconds;
        public double WindowOffsetSec;
        // ETW header loss counters (TRACE_LOGFILE_HEADER.EventsLost / BuffersLost) and in-window > 1.0 s outliers skipped
        public uint EventsLost;
        public uint BuffersLost;
        public int SkippedOver1s;
        // Drivers whose long DPCs or ISRs (over 250 us) come at a fixed interval, the longest first; never null
        public ZhDpcRhythm[] Rhythms;
    }

    // Native C# port of etl_dpcisr.py: parses uncompressed 64-bit Windows kernel ETL traces in milliseconds.
    public static class ZhEtlDpcParser
    {
        struct Ev { public byte Kind; public byte Cpu; public ulong EndTs; public ulong StartTs; public ulong Routine; }
        struct Img { public ulong Base; public ulong Size; public string Name; }

        class Acc
        {
            public int Count;
            public double TotalUs;
            public double MaxUs;
            public int OverLim;
            public int Over250;
            public int Over500;
            public int Over1000;
            public int[] CpuCounts = new int[256];
            public double[] CpuUs = new double[256];
        }

        internal static ushort U16(byte[] d, int o) { return (ushort)(d[o] | (d[o + 1] << 8)); }
        internal static uint U32(byte[] d, int o) { return (uint)(d[o] | (d[o + 1] << 8) | (d[o + 2] << 16) | (d[o + 3] << 24)); }
        internal static ulong U64(byte[] d, int o) { return (ulong)U32(d, o) | ((ulong)U32(d, o + 4) << 32); }

        internal static int HeaderLen(byte htype)
        {
            if (htype == 1 || htype == 2) return 32;
            if (htype == 3 || htype == 4) return 24;
            if (htype == 16 || htype == 17) return 16;
            return 0;
        }

        public static ZhEtlParseResult Parse(string etlPath)
        {
            return Parse(etlPath, 0L, 0L);
        }

        // windowStartQpc / windowEndQpc: the measured seconds as QueryPerformanceCounter values (ZhDpcTimer.WindowStartQpc
        // and WindowEndQpc). When the trace keeps QPC time stamps at this PC's QPC frequency and the window lies inside
        // it, only the DPCs and ISRs that start inside the window are counted, and spike times count from its start.
        // Otherwise, and with 0 / 0, the whole trace is counted.
        const int MaxEvents = 20000000;
        const int MaxImages = 16384;
        static readonly char[] PathSeps = new char[] { '\\', '/' };

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern SafeFileHandle CreateFileW(string lpFileName, uint dwDesiredAccess, uint dwShareMode, IntPtr lpSecurityAttributes, uint dwCreationDisposition, uint dwFlagsAndAttributes, IntPtr hTemplateFile);

        [StructLayout(LayoutKind.Sequential)]
        struct BY_HANDLE_FILE_INFORMATION_ETL
        {
            public uint dwFileAttributes;
            public uint ftCreationTimeLow, ftCreationTimeHigh;
            public uint ftLastAccessTimeLow, ftLastAccessTimeHigh;
            public uint ftLastWriteTimeLow, ftLastWriteTimeHigh;
            public uint dwVolumeSerialNumber;
            public uint nFileSizeHigh, nFileSizeLow;
            public uint nNumberOfLinks;
            public uint nFileIndexHigh, nFileIndexLow;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool GetFileInformationByHandle(SafeFileHandle hFile, out BY_HANDLE_FILE_INFORMATION_ETL lpFileInformation);

        internal static FileStream OpenRegularEtlRead(string path)
        {
            SafeFileHandle h = CreateFileW(path, 0x80000000u, 0x00000001u | 0x00000002u, IntPtr.Zero, 3u, 0x00200000u | 0x08000000u, IntPtr.Zero);
            if (h.IsInvalid)
            {
                h.Dispose();
                return null;
            }
            BY_HANDLE_FILE_INFORMATION_ETL info;
            if (!GetFileInformationByHandle(h, out info) ||
                (info.dwFileAttributes & 0x00000400u) != 0 ||
                (info.dwFileAttributes & 0x00000010u) != 0)
            {
                h.Dispose();
                throw new UnauthorizedAccessException("Refused to open reparse point or directory trace file.");
            }
            try { return new FileStream(h, FileAccess.Read, 65536); }
            catch { h.Dispose(); throw; }
        }

        public static ZhEtlParseResult Parse(string etlPath, long windowStartQpc, long windowEndQpc)
        {
            return Parse(etlPath, windowStartQpc, windowEndQpc, null);
        }

        // stutters: a game's stutters during the check (ZhFrameAnalyzer), to look up what ran inside them
        public static ZhEtlParseResult Parse(string etlPath, long windowStartQpc, long windowEndQpc, ZhFrameStutter[] stutters)
        {
            return Parse(etlPath, windowStartQpc, windowEndQpc, stutters, null);
        }

        // The timer's long stalls as spans, to look them up in the trace like a game's stutters: from when the timer's thread
        // should have run to when it did. AtSec, from windowStartQpc on, is where its wait of 1.25 ms began.
        public static ZhFrameStutter[] StallSpans(ZhDpcTimerResult r, long windowStartQpc)
        {
            List<ZhFrameStutter> l = new List<ZhFrameStutter>();
            if (r == null || r.LongStalls == null || windowStartQpc <= 0) return l.ToArray();
            double perUs = Stopwatch.Frequency / 1000000.0;
            foreach (ZhDpcTimerSpike s in r.LongStalls)
            {
                ZhFrameStutter f = new ZhFrameStutter();
                f.AtSec = s.AtSec;
                f.FrameMs = s.ExtraUs / 1000.0;
                f.EndQpc = windowStartQpc + (long)((s.AtSec * 1000000.0 + 1250.0 + r.MedianUs + s.ExtraUs) * perUs);
                f.StartQpc = f.EndQpc - (long)(s.ExtraUs * perUs);
                f.LongestKind = ""; f.LongestDriver = ""; f.BusiestDriver = "";
                f.LongestCpu = -1; f.BusiestCpu = -1;
                l.Add(f);
            }
            return l.ToArray();
        }

        // stalls: the timer's long stalls (StallSpans), for the driver work inside them
        public static ZhEtlParseResult Parse(string etlPath, long windowStartQpc, long windowEndQpc, ZhFrameStutter[] stutters, ZhFrameStutter[] stalls)
        {
            ZhEtlParseResult res = new ZhEtlParseResult();
            res.TopDpc = new ZhDriverDpcRow[0];
            res.TopIsr = new ZhDriverDpcRow[0];
            res.WorstSpikes = new ZhDpcSpikeRow[0];
            res.GraphSpikes = new ZhDpcSpikeRow[0];
            res.Rhythms = new ZhDpcRhythm[0];
            try
            {
                if (string.IsNullOrWhiteSpace(etlPath) || !File.Exists(etlPath)) { res.Error = "Trace file not found."; return res; }
                List<Ev> events;
                Dictionary<ulong, Img> imgMap = new Dictionary<ulong, Img>();
                ulong freq = 0;
                uint clockType = 0;

                using (ZhEtlFile etl = ZhEtlFile.Open(etlPath))
                {
                    if (etl == null) { res.Error = "Trace file could not be opened."; return res; }
                    int initCap = (int)Math.Min(524288L, Math.Max(65536L, etl.Size / 96L));
                    events = new List<Ev>(initCap);
                    while (etl.NextBuffer())
                    {
                        byte[] data = etl.Data;
                        byte cpu = (byte)etl.Cpu;
                        int end = etl.End;
                        int p = 0x48;
                        while (p + 8 <= end)
                        {
                            byte htype = data[p + 2];
                            byte flags = data[p + 3];
                            if ((flags & 0xC0) != 0xC0) break;
                            int hdr = HeaderLen(htype);
                            int esize;
                            if (hdr > 0)
                            {
                                esize = U16(data, p + 4);
                                if (esize < hdr || p + esize > end) break;
                                byte etype = data[p + 6];
                                byte group = data[p + 7];
                                ulong ts = U64(data, p + (hdr == 16 ? 8 : 16));
                                int plOff = p + hdr;
                                int plLen = esize - hdr;

                                if (group == 0x0F && (etype == 0x44 || etype == 0x45 || etype == 0x42) && plLen >= 16)
                                {
                                    if (events.Count < MaxEvents)
                                    {
                                        Ev ev;
                                        ev.Kind = 0; // DPC
                                        ev.Cpu = cpu;
                                        ev.EndTs = ts;
                                        ev.StartTs = U64(data, plOff);
                                        ev.Routine = U64(data, plOff + 8);
                                        events.Add(ev);
                                    }
                                }
                                else if (group == 0x0F && (etype == 0x43 || etype == 0x32) && plLen >= 16)
                                {
                                    // With VBS/HVCI off, Windows delivers an unpinned MSI interrupt to one of the last 4 CPUs
                                    // and hands it on to CPU 0 ~0.5-1 us later. Both log an ISR event for the same routine;
                                    // the handoff carries ReturnValue 2 (payload byte 16), while ReturnValue 1 (claimed) and 0
                                    // (unclaimed/shared) are real ISR work. Skip handoff events so calls/s and averages stay exact.
                                    if ((plLen < 17 || data[plOff + 16] != 2) && events.Count < MaxEvents)
                                    {
                                        Ev ev;
                                        ev.Kind = 1; // ISR
                                        ev.Cpu = cpu;
                                        ev.EndTs = ts;
                                        ev.StartTs = U64(data, plOff);
                                        ev.Routine = U64(data, plOff + 8);
                                        events.Add(ev);
                                    }
                                }
                                else if (((group == 20 && (etype == 2 || etype == 3 || etype == 4 || etype == 10)) || (group == 3 && etype == 10)) && plLen >= 58)
                                {
                                    ulong baseAddr = U64(data, plOff);
                                    ulong imgSize = U64(data, plOff + 8);
                                    if (baseAddr >= 0xFFFF800000000000UL && (imgMap.Count < MaxImages || imgMap.ContainsKey(baseAddr)))
                                    {
                                        int strOff = plOff + 56;
                                        int strMax = plLen - 56;
                                        int strBytes = 0;
                                        while (strBytes + 1 < strMax && (data[strOff + strBytes] != 0 || data[strOff + strBytes + 1] != 0))
                                            strBytes += 2;
                                        string full = Encoding.Unicode.GetString(data, strOff, strBytes);
                                        int slash = full.LastIndexOfAny(PathSeps);
                                        string leaf = slash >= 0 ? full.Substring(slash + 1) : full;
                                        if (!string.IsNullOrEmpty(leaf))
                                        {
                                            Img im; im.Base = baseAddr; im.Size = imgSize; im.Name = leaf;
                                            imgMap[baseAddr] = im;
                                        }
                                    }
                                }
                                else if (group == 0 && etype == 0 && plLen >= 264 && freq == 0)
                                {
                                    // TRACE_LOGFILE_HEADER x64 offsets: EventsLost (+48), PerfFreq (+256), ReservedFlags/ClockType (+272), BuffersLost (+276)
                                    if (plLen >= 52) res.EventsLost = U32(data, plOff + 48);
                                    freq = U64(data, plOff + 256);
                                    if (plLen >= 276) clockType = U32(data, plOff + 272);
                                    if (plLen >= 280) res.BuffersLost = U32(data, plOff + 276);
                                }
                            }
                            else
                            {
                                esize = U16(data, p);
                            }
                            if (esize < 8) break;
                            p += (esize + 7) & ~7;
                        }
                    }
                }

                res.KernelImages = imgMap.Count;
                res.TotalEvents = events.Count;
                if (events.Count == 0)
                {
                    res.Error = "No DPC/ISR events found in trace (the trace may be compressed or empty).";
                    return res;
                }
                if (freq < 1000000UL || freq > 10000000000UL) freq = 10000000UL;

                Img[] imgs = new Img[imgMap.Count];
                imgMap.Values.CopyTo(imgs, 0);
                Array.Sort(imgs, delegate(Img x, Img y) { return x.Base.CompareTo(y.Base); });
                ulong[] bases = new ulong[imgs.Length];
                for (int i = 0; i < imgs.Length; i++) bases[i] = imgs[i].Base;

                ulong firstTs = ulong.MaxValue, lastTs = 0;
                for (int i = 0; i < events.Count; i++)
                {
                    Ev ev = events[i];
                    if (ev.StartTs == 0 || ev.EndTs == 0 || ev.EndTs < ev.StartTs || (ev.EndTs - ev.StartTs) > freq) continue;
                    if (ev.EndTs < firstTs) firstTs = ev.EndTs;
                    if (ev.EndTs > lastTs) lastTs = ev.EndTs;
                }
                double span = (lastTs > firstTs) ? ((double)(lastTs - firstTs) / (double)freq) : 1.0;
                if (span <= 0) span = 1.0;
                res.TraceSpanSeconds = span;

                // The measured seconds, less the trace's first 0.25 s (its startup burst) where they overlap. A window
                // that doesn't lie mostly inside the trace means the clocks don't match: the whole trace is counted.
                ulong burstStep = freq / 4UL;
                ulong burstCut = (firstTs <= ulong.MaxValue - burstStep) ? (firstTs + burstStep) : ulong.MaxValue;
                ulong winStart = 0, winEnd = 0;
                bool windowed = false;
                if (clockType == 1 && freq == (ulong)Stopwatch.Frequency && lastTs > firstTs && windowStartQpc > 0 && windowEndQpc > windowStartQpc)
                {
                    ulong ws = (ulong)windowStartQpc, we = (ulong)windowEndQpc;
                    ulong lo = Math.Max(ws, burstCut), hi = Math.Min(we, lastTs);
                    if (hi > lo && (hi - lo) >= (we - ws) / 2)
                    {
                        winStart = lo;
                        winEnd = hi;
                        windowed = true;
                        span = (double)(hi - lo) / (double)freq;
                    }
                }
                if (!windowed && span > 0.25) span = Math.Max(0.001, span - 0.25);
                res.SpanSeconds = span;
                res.Windowed = windowed;
                res.WindowOffsetSec = windowed ? ((double)(winStart - (ulong)windowStartQpc) / (double)freq) : -1.0;

                int unknownSlot = imgs.Length;
                Acc[] dpcArr = new Acc[unknownSlot + 1];
                Acc[] isrArr = new Acc[unknownSlot + 1];
                List<ZhDpcSpikeRow> spikes = new List<ZhDpcSpikeRow>(11);
                List<ulong> spikeStarts = new List<ulong>(11);
                List<ulong> spikeEnds = new List<ulong>(11);
                double minSpikeUs = 0.0;
                ZhDpcSpikeRow highestEv = null;
                ulong highStart = 0, highEnd = 0;
                ulong[] rCacheKey = new ulong[256];
                int[] rCacheSlot = new int[256];
                for (int ci = 0; ci < 256; ci++) rCacheSlot[ci] = -1;
                int counted = 0;
                // Start and length of the long ones, for each driver and kind (ZhDpcRhythm)
                Dictionary<string, List<KeyValuePair<double, double>>> longOnes = new Dictionary<string, List<KeyValuePair<double, double>>>(StringComparer.OrdinalIgnoreCase);
                ZhDpcSpikeRow[] graphSpikes = windowed ? new ZhDpcSpikeRow[ZhFrameGraph.MaxColumns] : null;
                // The interrupts on each CPU that can lie inside a DPC or interrupt that is still to come: their start and length. Windows
                // notes an event when it ends, so the inner ones come first
                List<KeyValuePair<ulong, double>>[] inner = new List<KeyValuePair<ulong, double>>[256];

                for (int i = 0; i < events.Count; i++)
                {
                    Ev ev = events[i];
                    if (ev.StartTs > 0 && ev.EndTs > ev.StartTs && (ev.EndTs - ev.StartTs) > freq && (ev.EndTs - ev.StartTs) <= freq * 600UL)
                    {
                        bool inWin = windowed
                            ? (ev.StartTs >= winStart && ev.StartTs <= winEnd)
                            : (ev.StartTs >= burstCut && ev.StartTs <= lastTs);
                        if (inWin) res.SkippedOver1s++;
                        continue;
                    }
                    if (ev.StartTs == 0 || ev.EndTs == 0 || ev.EndTs < ev.StartTs || (ev.EndTs - ev.StartTs) > freq) continue;
                    double us = (double)(ev.EndTs - ev.StartTs) * 1000000.0 / (double)freq;
                    if (us < 0 || us > 1000000.0) continue;
                    bool isIsr = (ev.Kind == 1);
                    // Also of the ones that don't count: one of them can lie inside a DPC that does
                    double inside = 0.0;
                    List<KeyValuePair<ulong, double>> ran = inner[ev.Cpu];
                    if (ran == null) { ran = new List<KeyValuePair<ulong, double>>(); inner[ev.Cpu] = ran; }
                    while (ran.Count > 0 && ran[ran.Count - 1].Key >= ev.StartTs) { inside += ran[ran.Count - 1].Value; ran.RemoveAt(ran.Count - 1); }
                    // Nothing runs around a DPC
                    if (!isIsr) ran.Clear();
                    else
                    {
                        if (ran.Count >= 4096) ran.RemoveRange(0, 2048);
                        ran.Add(new KeyValuePair<ulong, double>(ev.StartTs, us));
                    }
                    double atSec;
                    if (windowed)
                    {
                        if (ev.StartTs < winStart || ev.StartTs > winEnd) continue;
                        atSec = (double)(ev.StartTs - winStart) / (double)freq;
                    }
                    else
                    {
                        atSec = (ev.StartTs >= firstTs) ? ((double)(ev.StartTs - firstTs) / (double)freq) : 0.0;
                        if (atSec < 0.25) continue; // skip 0.25s trace startup burst
                    }
                    counted++;

                    int rHash = (int)((ev.Routine >> 4) ^ (ev.Routine >> 12)) & 255;
                    int slot;
                    if (rCacheSlot[rHash] >= 0 && rCacheKey[rHash] == ev.Routine)
                    {
                        slot = rCacheSlot[rHash];
                    }
                    else
                    {
                        slot = unknownSlot;
                        int idx = Array.BinarySearch(bases, ev.Routine);
                        if (idx < 0) idx = (~idx) - 1;
                        if (idx >= 0 && idx < imgs.Length && ev.Routine >= imgs[idx].Base && (ev.Routine - imgs[idx].Base) < imgs[idx].Size)
                            slot = idx;
                        rCacheKey[rHash] = ev.Routine;
                        rCacheSlot[rHash] = slot;
                    }

                    Acc[] arr = isIsr ? isrArr : dpcArr;
                    Acc a = arr[slot];
                    if (a == null) { a = new Acc(); arr[slot] = a; }
                    a.Count++;
                    a.TotalUs += us;
                    if (us > a.MaxUs) a.MaxUs = us;
                    double lim = isIsr ? 25.0 : 100.0;
                    if (us > lim) a.OverLim++;
                    if (us > 250.0) a.Over250++;
                    if (us > 500.0) a.Over500++;
                    if (us > 1000.0) a.Over1000++;
                    a.CpuCounts[ev.Cpu]++;
                    a.CpuUs[ev.Cpu] += Math.Max(0.0, us - inside);

                    if (us > 250.0)
                    {
                        string whose = (isIsr ? "ISR" : "DPC") + ((slot < imgs.Length) ? imgs[slot].Name : "unknown");
                        List<KeyValuePair<double, double>> own;
                        if (!longOnes.TryGetValue(whose, out own)) { own = new List<KeyValuePair<double, double>>(); longOnes[whose] = own; }
                        if (own.Count < 20000) own.Add(new KeyValuePair<double, double>(atSec, us));
                    }
                    if (us > 250.0 && graphSpikes != null)
                    {
                        double from = (double)(ev.StartTs - (ulong)windowStartQpc);
                        int at = ZhFrameGraph.ColumnOf(from / (double)(windowEndQpc - windowStartQpc), graphSpikes.Length);
                        if (graphSpikes[at] == null || us > graphSpikes[at].Us)
                        {
                            ZhDpcSpikeRow gs = new ZhDpcSpikeRow();
                            gs.Us = us;
                            gs.Kind = isIsr ? "ISR" : "DPC";
                            gs.Driver = (slot < imgs.Length) ? imgs[slot].Name : "unknown";
                            gs.Cpu = ev.Cpu;
                            gs.AtSec = from / (double)freq;
                            gs.ExclusiveUs = us;
                            gs.PreemptedByDriver = "";
                            graphSpikes[at] = gs;
                        }
                    }

                    if (highestEv == null || us > highestEv.Us)
                    {
                        string mod = (slot < imgs.Length) ? imgs[slot].Name : "unknown";
                        highestEv = new ZhDpcSpikeRow();
                        highestEv.Us = us;
                        highestEv.Kind = isIsr ? "ISR" : "DPC";
                        highestEv.Driver = mod;
                        highestEv.Cpu = ev.Cpu;
                        highestEv.AtSec = atSec;
                        highestEv.ExclusiveUs = us;
                        highestEv.PreemptedIsrUs = 0.0;
                        highestEv.PreemptedByDriver = "";
                        highStart = ev.StartTs;
                        highEnd = ev.EndTs;
                    }

                    if (us >= lim && (spikes.Count < 10 || us > minSpikeUs))
                    {
                        string mod = (slot < imgs.Length) ? imgs[slot].Name : "unknown";
                        ZhDpcSpikeRow sp = new ZhDpcSpikeRow();
                        sp.Us = us;
                        sp.Kind = isIsr ? "ISR" : "DPC";
                        sp.Driver = mod;
                        sp.Cpu = ev.Cpu;
                        sp.AtSec = atSec;
                        sp.ExclusiveUs = us;
                        sp.PreemptedIsrUs = 0.0;
                        sp.PreemptedByDriver = "";
                        int ins = spikes.Count;
                        while (ins > 0 && spikes[ins - 1].Us < us) ins--;
                        spikes.Insert(ins, sp);
                        spikeStarts.Insert(ins, ev.StartTs);
                        spikeEnds.Insert(ins, ev.EndTs);
                        if (spikes.Count > 10)
                        {
                            spikes.RemoveAt(10);
                            spikeStarts.RemoveAt(10);
                            spikeEnds.RemoveAt(10);
                        }
                        if (spikes.Count == 10) minSpikeUs = spikes[9].Us;
                    }
                }

                AnnotateNestedIsrPreemption(events, imgs, bases, freq, spikes, spikeStarts, spikeEnds, highestEv, highStart, highEnd);
                if (stutters != null && stutters.Length > 0 && clockType == 1 && freq == (ulong)Stopwatch.Frequency)
                {
                    // An extra: a problem with it must not cost the driver tables
                    try { MatchStutters(events, imgs, bases, freq, firstTs, lastTs, winStart, winEnd, stutters); }
                    catch { }
                }
                // On their own: a stall can lie inside a stutter, and spans that overlap can't be looked up together. Not in a
                // trace with gaps: what is missing there can be the driver work inside a stall.
                if (stalls != null && stalls.Length > 0 && res.EventsLost == 0 && res.BuffersLost == 0 && events.Count < MaxEvents && clockType == 1 && freq == (ulong)Stopwatch.Frequency)
                {
                    try { MatchStutters(events, imgs, bases, freq, firstTs, lastTs, winStart, winEnd, stalls); }
                    catch { }
                }

                Dictionary<string, Acc> dpcStats = MergeAccByName(dpcArr, imgs);
                Dictionary<string, Acc> isrStats = MergeAccByName(isrArr, imgs);
                res.TopDpc = BuildRows("DPC", dpcStats, span, 100);
                res.TopIsr = BuildRows("ISR", isrStats, span, 100);
                res.WorstSpikes = spikes.ToArray();
                res.HighestEvent = highestEv;
                // An extra: a problem with it must not cost the driver tables
                try { res.Rhythms = ZhDpcRhythm.From(longOnes, span); }
                catch { }
                if (graphSpikes != null) res.GraphSpikes = Array.FindAll(graphSpikes, delegate(ZhDpcSpikeRow x) { return x != null; });
                if (windowed) res.TotalEvents = counted;
                res.Ok = true;
            }
            catch (Exception ex)
            {
                res.Error = ex.Message;
            }
            return res;
        }

        struct IsrHit { public ulong Start; public ulong End; public ulong Routine; }

        class DpcTarget
        {
            public ZhDpcSpikeRow Row;
            public int Cpu;
            public ulong StartTs;
            public ulong EndTs;
            public List<IsrHit> Hits;
        }

        static string ResolveDriver(Img[] imgs, ulong[] bases, ulong routine)
        {
            int idx = Array.BinarySearch(bases, routine);
            if (idx < 0) idx = (~idx) - 1;
            if (idx >= 0 && idx < imgs.Length && routine >= imgs[idx].Base && (routine - imgs[idx].Base) < imgs[idx].Size)
                return imgs[idx].Name;
            return "unknown";
        }

        struct StutterHit { public int Cpu; public byte Kind; public ulong Start; public ulong End; public ulong From; public ulong To; public ulong Routine; }

        // For each stutter: the DPC or ISR that overlaps it longest, and the core with the most DPC and ISR time inside it.
        // PresentMon's times and this trace's are the same clock (QPC), so a frame's span is looked up as it is. Overlap
        // alone proves nothing: ByChance is how many DPCs or ISRs that long a span of the frame's length would hold, going
        // by the measured seconds outside the stutters.
        static void MatchStutters(List<Ev> events, Img[] imgs, ulong[] bases, ulong freq, ulong firstTs, ulong lastTs, ulong winStart, ulong winEnd, ZhFrameStutter[] stutters)
        {
            List<ZhFrameStutter> st = new List<ZhFrameStutter>();
            foreach (ZhFrameStutter s in stutters)
            {
                if (s != null && s.StartQpc > 0 && s.EndQpc > s.StartQpc && (ulong)s.StartQpc >= firstTs && (ulong)s.EndQpc <= lastTs) st.Add(s);
            }
            int n = st.Count;
            if (n == 0) return;
            st.Sort(delegate(ZhFrameStutter x, ZhFrameStutter y) { return x.StartQpc.CompareTo(y.StartQpc); });
            ulong[] from = new ulong[n], to = new ulong[n];
            List<StutterHit>[] hits = new List<StutterHit>[n];
            ulong inside = 0;
            for (int i = 0; i < n; i++)
            {
                from[i] = (ulong)st[i].StartQpc;
                to[i] = (ulong)st[i].EndQpc;
                hits[i] = new List<StutterHit>();
                inside += to[i] - from[i];
            }
            ulong lo = winEnd > winStart ? winStart : firstTs, hi = winEnd > winStart ? winEnd : lastTs;
            double outsideMs = Math.Max(1.0, ((double)(hi - lo) - (double)inside) * 1000.0 / (double)freq);
            List<double> outside = new List<double>();
            for (int i = 0; i < events.Count; i++)
            {
                Ev ev = events[i];
                // Up to 600 s, like Parse's SkippedOver1s: one that holds a core for seconds does explain a frozen frame
                if (ev.StartTs == 0 || ev.EndTs <= ev.StartTs || (ev.EndTs - ev.StartTs) > freq * 600UL) continue;
                bool hit = false;
                int k = Array.BinarySearch(from, ev.StartTs);
                if (k < 0) k = Math.Max(0, (~k) - 1);
                for (; k < n && from[k] < ev.EndTs; k++)
                {
                    if (to[k] <= ev.StartTs) continue;
                    hit = true;
                    if (hits[k].Count >= 500000) continue;
                    StutterHit h;
                    h.Cpu = ev.Cpu;
                    h.Kind = ev.Kind;
                    h.Start = ev.StartTs;
                    h.End = ev.EndTs;
                    h.From = Math.Max(ev.StartTs, from[k]);
                    h.To = Math.Min(ev.EndTs, to[k]);
                    h.Routine = ev.Routine;
                    hits[k].Add(h);
                }
                if (hit || ev.StartTs < lo || ev.StartTs > hi) continue;
                double us = (double)(ev.EndTs - ev.StartTs) * 1000000.0 / (double)freq;
                if (us >= 50.0) outside.Add(us);
            }
            outside.Sort();
            for (int i = 0; i < n; i++)
            {
                ZhFrameStutter s = st[i];
                s.Matched = true;
                List<StutterHit> hs = hits[i];
                if (hs.Count == 0) continue;
                int top = 0;
                for (int k = 1; k < hs.Count; k++) { if (hs[k].To - hs[k].From > hs[top].To - hs[top].From) top = k; }
                s.LongestUs = (double)(hs[top].End - hs[top].Start) * 1000000.0 / (double)freq;
                s.LongestKind = hs[top].Kind == 1 ? "ISR" : "DPC";
                s.LongestDriver = ResolveDriver(imgs, bases, hs[top].Routine);
                s.LongestCpu = hs[top].Cpu;
                s.LongestAtSec = hs[top].Start > lo ? (double)(hs[top].Start - lo) / (double)freq : 0.0;
                int at = outside.BinarySearch(0.9 * s.LongestUs);
                if (at < 0) at = ~at;
                s.ByChance = (0.9 * s.LongestUs < 50.0) ? 1000.0 : (outside.Count - at) * s.FrameMs / outsideMs;

                // An ISR can run inside a DPC, so each core's time is the span its DPCs and ISRs cover together
                hs.Sort(delegate(StutterHit x, StutterHit y)
                {
                    int c = x.Cpu.CompareTo(y.Cpu);
                    if (c != 0) return c;
                    c = x.From.CompareTo(y.From);
                    return c != 0 ? c : y.To.CompareTo(x.To);
                });
                ulong most = 0;
                int p = 0;
                while (p < hs.Count)
                {
                    int cpu = hs[p].Cpu;
                    ulong sum = 0, end = 0;
                    int q = p;
                    for (; q < hs.Count && hs[q].Cpu == cpu; q++)
                    {
                        if (hs[q].From >= end) { sum += hs[q].To - hs[q].From; end = hs[q].To; }
                        else if (hs[q].To > end) { sum += hs[q].To - end; end = hs[q].To; }
                    }
                    if (sum > most)
                    {
                        most = sum;
                        Dictionary<string, ulong> byDriver = new Dictionary<string, ulong>(StringComparer.OrdinalIgnoreCase);
                        string lead = "";
                        ulong leadTicks = 0;
                        for (int k = p; k < q; k++)
                        {
                            string drv = ResolveDriver(imgs, bases, hs[k].Routine);
                            ulong t;
                            byDriver.TryGetValue(drv, out t);
                            t += hs[k].To - hs[k].From;
                            byDriver[drv] = t;
                            if (t > leadTicks) { leadTicks = t; lead = drv; }
                        }
                        s.BusiestCpu = cpu;
                        s.BusiestMs = (double)sum * 1000.0 / (double)freq;
                        s.BusiestDriver = lead;
                    }
                    p = q;
                }
            }
        }

        // Checks whether any hardware ISR on the same CPU preempted the top DPC spikes (inclusive vs exclusive DPC time).
        // Merges overlapping ISR intervals so nested higher-IRQL ISRs are never double-counted.
        static void AnnotateNestedIsrPreemption(
            List<Ev> events, Img[] imgs, ulong[] bases, ulong freq,
            List<ZhDpcSpikeRow> spikes, List<ulong> spikeStarts, List<ulong> spikeEnds,
            ZhDpcSpikeRow highestEv, ulong highStart, ulong highEnd)
        {
            List<DpcTarget> targets = new List<DpcTarget>(11);
            for (int i = 0; i < spikes.Count; i++)
            {
                if (spikes[i].Kind == "DPC" && spikeEnds[i] > spikeStarts[i])
                {
                    DpcTarget t = new DpcTarget();
                    t.Row = spikes[i];
                    t.Cpu = spikes[i].Cpu;
                    t.StartTs = spikeStarts[i];
                    t.EndTs = spikeEnds[i];
                    targets.Add(t);
                }
            }
            if (highestEv != null && highestEv.Kind == "DPC" && highEnd > highStart)
            {
                DpcTarget t = new DpcTarget();
                t.Row = highestEv;
                t.Cpu = highestEv.Cpu;
                t.StartTs = highStart;
                t.EndTs = highEnd;
                targets.Add(t);
            }
            if (targets.Count == 0) return;

            bool[] cpuNeeded = new bool[256];
            ulong minStart = ulong.MaxValue;
            ulong maxEnd = 0;
            for (int i = 0; i < targets.Count; i++)
            {
                DpcTarget t = targets[i];
                if (t.Cpu >= 0 && t.Cpu < 256) cpuNeeded[t.Cpu] = true;
                if (t.StartTs < minStart) minStart = t.StartTs;
                if (t.EndTs > maxEnd) maxEnd = t.EndTs;
            }

            for (int i = 0; i < events.Count; i++)
            {
                Ev ev = events[i];
                if (ev.Kind != 1 || !cpuNeeded[ev.Cpu]) continue;
                if (ev.StartTs == 0 || ev.EndTs <= ev.StartTs || (ev.EndTs - ev.StartTs) > freq) continue;
                if (ev.EndTs <= minStart || ev.StartTs >= maxEnd) continue;
                for (int j = 0; j < targets.Count; j++)
                {
                    DpcTarget t = targets[j];
                    if (ev.Cpu != t.Cpu || ev.StartTs >= t.EndTs || ev.EndTs <= t.StartTs) continue;
                    ulong ovS = ev.StartTs > t.StartTs ? ev.StartTs : t.StartTs;
                    ulong ovE = ev.EndTs < t.EndTs ? ev.EndTs : t.EndTs;
                    if (ovE > ovS)
                    {
                        if (t.Hits == null) t.Hits = new List<IsrHit>(4);
                        IsrHit h; h.Start = ovS; h.End = ovE; h.Routine = ev.Routine;
                        t.Hits.Add(h);
                    }
                }
            }

            for (int i = 0; i < targets.Count; i++)
            {
                DpcTarget t = targets[i];
                if (t.Hits == null || t.Hits.Count == 0) continue;
                t.Hits.Sort(delegate(IsrHit a, IsrHit b)
                {
                    int c = a.Start.CompareTo(b.Start);
                    return c != 0 ? c : b.End.CompareTo(a.End);
                });
                ulong mergedTicks = 0;
                ulong curS = t.Hits[0].Start;
                ulong curE = t.Hits[0].End;
                for (int k = 1; k < t.Hits.Count; k++)
                {
                    IsrHit h = t.Hits[k];
                    if (h.Start <= curE)
                    {
                        if (h.End > curE) curE = h.End;
                    }
                    else
                    {
                        mergedTicks += (curE - curS);
                        curS = h.Start;
                        curE = h.End;
                    }
                }
                mergedTicks += (curE - curS);

                double preemptUs = (double)mergedTicks * 1000000.0 / (double)freq;
                if (preemptUs > t.Row.Us) preemptUs = t.Row.Us;

                Dictionary<string, ulong> drvTicks = new Dictionary<string, ulong>(StringComparer.OrdinalIgnoreCase);
                int hitCount = t.Hits.Count;
                if (hitCount <= 128)
                {
                    // Coordinate-compressed sweep: credit each elementary slice solely to the innermost active ISR
                    // (latest Start, breaking ties by earliest End) so nested higher-IRQL ISRs are never double-counted.
                    ulong[] pts = new ulong[hitCount * 2];
                    for (int k = 0; k < hitCount; k++)
                    {
                        pts[k * 2] = t.Hits[k].Start;
                        pts[k * 2 + 1] = t.Hits[k].End;
                    }
                    Array.Sort(pts);
                    for (int m = 0; m + 1 < pts.Length; m++)
                    {
                        ulong segS = pts[m];
                        ulong segE = pts[m + 1];
                        if (segE <= segS) continue;
                        int innerIdx = -1;
                        for (int k = 0; k < hitCount; k++)
                        {
                            IsrHit hk = t.Hits[k];
                            if (hk.Start <= segS && hk.End >= segE)
                            {
                                if (innerIdx < 0 ||
                                    hk.Start > t.Hits[innerIdx].Start ||
                                    (hk.Start == t.Hits[innerIdx].Start && hk.End < t.Hits[innerIdx].End))
                                {
                                    innerIdx = k;
                                }
                            }
                        }
                        if (innerIdx >= 0)
                        {
                            string drv = ResolveDriver(imgs, bases, t.Hits[innerIdx].Routine);
                            ulong segLen = segE - segS;
                            ulong prev;
                            drvTicks[drv] = drvTicks.TryGetValue(drv, out prev) ? (prev + segLen) : segLen;
                        }
                    }
                }
                else
                {
                    for (int k = 0; k < hitCount; k++)
                    {
                        string drv = ResolveDriver(imgs, bases, t.Hits[k].Routine);
                        ulong dt = t.Hits[k].End - t.Hits[k].Start;
                        ulong prev;
                        drvTicks[drv] = drvTicks.TryGetValue(drv, out prev) ? (prev + dt) : dt;
                    }
                }
                string bestDrv = "";
                ulong bestTicks = 0;
                foreach (KeyValuePair<string, ulong> kv in drvTicks)
                {
                    if (kv.Value > bestTicks || (kv.Value == bestTicks && string.CompareOrdinal(kv.Key, bestDrv) < 0))
                    {
                        bestTicks = kv.Value;
                        bestDrv = kv.Key;
                    }
                }

                t.Row.PreemptedIsrUs = preemptUs;
                t.Row.ExclusiveUs = Math.Max(0.0, t.Row.Us - preemptUs);
                t.Row.PreemptedByDriver = bestDrv;
            }
        }

        static Dictionary<string, Acc> MergeAccByName(Acc[] arr, Img[] imgs)
        {
            Dictionary<string, Acc> map = new Dictionary<string, Acc>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < arr.Length; i++)
            {
                Acc src = arr[i];
                if (src == null || src.Count == 0) continue;
                string name = (i < imgs.Length) ? imgs[i].Name : "unknown";
                Acc dst;
                if (!map.TryGetValue(name, out dst))
                {
                    map[name] = src;
                }
                else
                {
                    dst.Count += src.Count;
                    dst.TotalUs += src.TotalUs;
                    if (src.MaxUs > dst.MaxUs) dst.MaxUs = src.MaxUs;
                    dst.OverLim += src.OverLim;
                    dst.Over250 += src.Over250;
                    dst.Over500 += src.Over500;
                    dst.Over1000 += src.Over1000;
                    for (int c = 0; c < 256; c++) { dst.CpuCounts[c] += src.CpuCounts[c]; dst.CpuUs[c] += src.CpuUs[c]; }
                }
            }
            return map;
        }

        static readonly HashSet<string> WatchedDrivers = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "nvlddmkm.sys", "amdkmdag.sys", "amdkmdap.sys", "atikmdag.sys",
            "igdkmdn64.sys", "igdkmd64.sys", "igdkmdnd64.sys", "dxgkrnl.sys",
            "usbxhci.sys", "iusb3xhc.sys", "nusb3xhc.sys", "rusb3xhc.sys",
            "asmtxhci.sys", "amdxhc.sys", "amdusb30.sys", "etronxhci.sys",
            "flxhci.sys", "flxhcic.sys", "xhcdrv.sys", "tixhci.sys"
        };

        static ZhDriverDpcRow[] BuildRows(string kind, Dictionary<string, Acc> map, double span, int limit)
        {
            List<KeyValuePair<string, Acc>> list = new List<KeyValuePair<string, Acc>>(map);
            list.Sort(delegate(KeyValuePair<string, Acc> x, KeyValuePair<string, Acc> y) { return y.Value.TotalUs.CompareTo(x.Value.TotalUs); });
            List<ZhDriverDpcRow> outList = new List<ZhDriverDpcRow>(Math.Min(limit, list.Count) + 4);
            for (int i = 0; i < list.Count; i++)
            {
                string drv = list[i].Key;
                Acc a = list[i].Value;
                if (i >= limit && a.MaxUs < 250.0 && !WatchedDrivers.Contains(drv)) continue;
                List<KeyValuePair<int, int>> cList = new List<KeyValuePair<int, int>>();
                for (int c = 0; c < 256; c++)
                {
                    if (a.CpuCounts[c] > 0) cList.Add(new KeyValuePair<int, int>(c, a.CpuCounts[c]));
                }
                cList.Sort(delegate(KeyValuePair<int, int> x, KeyValuePair<int, int> y) { return y.Value.CompareTo(x.Value); });
                List<string> cParts = new List<string>();
                for (int j = 0; j < Math.Min(3, cList.Count); j++)
                    cParts.Add(string.Format(CultureInfo.InvariantCulture, "CPU{0}:{1}%", cList[j].Key, (int)Math.Round(100.0 * cList[j].Value / a.Count)));
                ZhDriverDpcRow r = new ZhDriverDpcRow();
                r.Kind = kind;
                r.Driver = drv;
                r.CallsPerSec = a.Count / span;
                r.AvgUs = a.TotalUs / a.Count;
                r.MaxUs = a.MaxUs;
                r.TotalUs = a.TotalUs;
                r.OverLimit = a.OverLim;
                r.Over250 = a.Over250;
                r.Over500 = a.Over500;
                r.Over1000 = a.Over1000;
                r.TopCpus = string.Join(", ", cParts.ToArray());
                // As long as the highest CPU it ran on
                int cpus = 256;
                while (cpus > 0 && a.CpuUs[cpus - 1] <= 0.0) cpus--;
                r.CpuUs = new double[cpus];
                Array.Copy(a.CpuUs, r.CpuUs, cpus);
                outList.Add(r);
            }
            return outList.ToArray();
        }
    }

    // One buffer after the other of an uncompressed trace file, and the events in each. A CPU writes buffers of its own, so
    // only the events of one CPU follow each other in time.
    sealed class ZhEtlFile : IDisposable
    {
        public byte[] Data = new byte[1048576];
        public int Cpu;
        public int End;            // where the buffer's events end; the first one is at 0x48
        // The event NextEvent went to. Type and Group are the kernel's. A program's event has Group -1, and its id in Type.
        public int Type;
        public int Group;
        public ulong Time;
        public int At;             // the event's data in Data, and how many bytes it has
        public int Length;
        public int Header;         // where the event itself begins (a program's has its thread, process and provider there)
        // From the file's first event
        public ulong Frequency;
        public uint Clock;         // 1: the times are QueryPerformanceCounter's
        public int Cpus;
        public ulong Lost;         // events and buffers that Windows had to drop
        bool broken;
        readonly FileStream file;
        readonly long size;
        long pos;
        int next;

        ZhEtlFile(FileStream fs) { file = fs; size = fs.Length; }

        public long Size { get { return size; } }

        public static ZhEtlFile Open(string path)
        {
            FileStream fs = ZhEtlDpcParser.OpenRegularEtlRead(path);
            return fs == null ? null : new ZhEtlFile(fs);
        }

        public void Dispose() { file.Dispose(); }

        bool Fill(int offset, int count)
        {
            int got = 0;
            while (got < count)
            {
                int r = file.Read(Data, offset + got, count - got);
                if (r <= 0) return false;
                got += r;
            }
            return true;
        }

        public bool NextBuffer()
        {
            if (pos + 0x48 > size || !Fill(0, 0x48)) return false;
            uint len = ZhEtlDpcParser.U32(Data, 0);
            if (len < 0x48 || pos + len > size || len > 67108864u) return false;
            if (len > Data.Length)
            {
                byte[] bigger = new byte[len];
                Buffer.BlockCopy(Data, 0, bigger, 0, 0x48);
                Data = bigger;
            }
            if (len > 0x48 && !Fill(0x48, (int)len - 0x48)) return false;
            pos += len;
            Cpu = Data[0x28];
            End = (int)Math.Min(ZhEtlDpcParser.U32(Data, 0x30), len);
            next = 0x48;
            return true;
        }

        public bool NextEvent()
        {
            while (next + 8 <= End)
            {
                int p = next;
                byte kind = Data[p + 2];
                if ((Data[p + 3] & 0xC0) != 0xC0) { broken = true; return false; }
                int head = ZhEtlDpcParser.HeaderLen(kind);
                int len = ZhEtlDpcParser.U16(Data, head > 0 ? p + 4 : p);
                if (len < 8 || len < head || p + len > End) { broken = true; return false; }
                next = p + ((len + 7) & ~7);
                Header = p;
                if (head > 0)
                {
                    Type = Data[p + 6];
                    Group = Data[p + 7];
                    Time = ZhEtlDpcParser.U64(Data, p + (head == 16 ? 8 : 16));
                    At = p + head;
                    Length = len - head;
                    if (Group == 0 && Type == 0 && Length >= 264 && Frequency == 0)
                    {
                        // TRACE_LOGFILE_HEADER x64: NumberOfProcessors (+12), EventsLost (+48), PerfFreq (+256), ReservedFlags/ClockType
                        // (+272), BuffersLost (+276)
                        Cpus = (int)ZhEtlDpcParser.U32(Data, At + 12);
                        Frequency = ZhEtlDpcParser.U64(Data, At + 256);
                        Lost = ZhEtlDpcParser.U32(Data, At + 48);
                        if (Length >= 276) Clock = ZhEtlDpcParser.U32(Data, At + 272);
                        if (Length >= 280) Lost += ZhEtlDpcParser.U32(Data, At + 276);
                    }
                    return true;
                }
                // EVENT_HEADER: ThreadId (+8), ProcessId (+12), TimeStamp (+16), ProviderId (+24), EventDescriptor.Id (+40)
                if ((kind == 18 || kind == 19) && len >= 80)
                {
                    Type = ZhEtlDpcParser.U16(Data, p + 40);
                    Group = -1;
                    Time = ZhEtlDpcParser.U64(Data, p + 16);
                    At = p + 80;
                    Length = len - 80;
                    return true;
                }
            }
            return false;
        }

        // After the last buffer: whether nothing is missing. Windows dropped nothing, and the file isn't cut off or broken anywhere
        public bool Whole { get { return Lost == 0 && !broken && pos >= size; } }

        // Whether the times are this PC's own QueryPerformanceCounter values, as PresentMon's and the timer's are
        public bool SameClock { get { return Clock == 1 && Frequency == (ulong)Stopwatch.Frequency; } }
    }

    // Stretches of time of one kind, such as a game's disk reads, and how much of the time they cover together
    sealed class ZhSpans
    {
        readonly List<KeyValuePair<ulong, ulong>> all = new List<KeyValuePair<ulong, ulong>>();
        ulong[] from, to;

        public int Count { get { return all.Count; } }

        public void Add(ulong a, ulong b)
        {
            if (b <= a) return;
            all.Add(new KeyValuePair<ulong, ulong>(a, b));
            from = null;
        }

        void Join()
        {
            all.Sort(delegate(KeyValuePair<ulong, ulong> x, KeyValuePair<ulong, ulong> y) { return x.Key.CompareTo(y.Key); });
            List<ulong> f = new List<ulong>(), t = new List<ulong>();
            foreach (KeyValuePair<ulong, ulong> s in all)
            {
                if (t.Count > 0 && s.Key <= t[t.Count - 1]) { if (s.Value > t[t.Count - 1]) t[t.Count - 1] = s.Value; }
                else { f.Add(s.Key); t.Add(s.Value); }
            }
            from = f.ToArray();
            to = t.ToArray();
        }

        // How much of the time between a and b they cover
        public ulong Covered(ulong a, ulong b)
        {
            if (from == null) Join();
            ulong sum = 0;
            int i = Array.BinarySearch(from, a);
            if (i < 0) i = Math.Max(0, (~i) - 1);
            for (; i < from.Length && from[i] < b; i++)
            {
                ulong x = Math.Max(from[i], a), y = Math.Min(to[i], b);
                if (y > x) sum += y - x;
            }
            return sum;
        }
    }

    // What the programs on this PC did during a check with a game (ZhStutterTrace.Read)
    public sealed class ZhActivity
    {
        public bool Ok;
        public string Error = "";
        // Shares of all CPUs' time together in the measured seconds: the game's, and the other programs' (Windows included)
        public double GamePct;
        public double OthersPct;
        // The other programs, the one with the most CPU time first
        public string[] Names = new string[0];
        public double[] Pcts = new double[0];
        // For the graph, one value per column: the other programs' share, and the one with the most then (its place in
        // Names, -1 for none)
        public double[] Others = new double[0];
        public int[] OthersTop = new int[0];
        // The share of the time outside the stutters in which a disk read for the game was under way
        public double ReadUsualPct;
        // The graphics API the game uses, going by the DLLs it has loaded: "DirectX 12", "DirectX 11", "Vulkan" and so on,
        // or all that it can be, like "DirectX 12 or Vulkan"
        public string Api = "";
        // How many seconds before the end of the measurement the trace ended: Windows ends it when its file is full
        public double GapSec;
    }

    // The Windows services that run inside svchost.exe, which would say nothing by itself. Their names are English on every PC: from
    // the list below, else the service's own short name (Windows has its long names in the PC's language).
    public static class ZhServiceHost
    {
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern IntPtr OpenSCManagerW(string machine, string database, uint access);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool EnumServicesStatusExW(IntPtr manager, int level, uint type, uint state, IntPtr buffer, int size, out int needed, out int count, ref int resume, string group);
        [DllImport("advapi32.dll")]
        static extern bool CloseServiceHandle(IntPtr handle);

        static readonly Dictionary<string, string> Known = Table(
            "DoSvc", "Delivery Optimization", "wuauserv", "Windows Update", "UsoSvc", "Update Orchestrator", "WaaSMedicSvc", "Windows Update Medic",
            "BITS", "Background Transfer", "InstallService", "Microsoft Store Install", "AppXSvc", "App Deployment", "ClipSVC", "Store Licenses",
            "StateRepository", "App State Repository", "SysMain", "SysMain", "StorSvc", "Storage", "defragsvc", "Optimize Drives",
            "DiagTrack", "Windows Telemetry", "DPS", "Diagnostic Policy", "WdiServiceHost", "Diagnostic Service Host", "WdiSystemHost", "Diagnostic System Host",
            "PcaSvc", "Program Compatibility", "InventorySvc", "Compatibility Inventory", "DusmSvc", "Data Usage", "EventLog", "Windows Event Log",
            "Schedule", "Task Scheduler", "Winmgmt", "Windows Management Instrumentation", "CryptSvc", "Cryptographic Services",
            "Audiosrv", "Windows Audio", "AudioEndpointBuilder", "Windows Audio Devices", "Dnscache", "DNS Client", "Dhcp", "DHCP Client",
            "nsi", "Network Store Interface", "iphlpsvc", "IP Helper", "NlaSvc", "Network Location", "netprofm", "Network List",
            "LanmanServer", "File Sharing Server", "LanmanWorkstation", "File Sharing Client", "WlanSvc", "Wi-Fi",
            "mpssvc", "Windows Firewall", "BFE", "Windows Firewall", "RpcSs", "Remote Procedure Call", "RpcEptMapper", "Remote Procedure Call",
            "DcomLaunch", "Windows' core services", "ProfSvc", "User Profile", "UserManager", "User Manager", "gpsvc", "Group Policy",
            "Themes", "Themes", "FontCache", "Font Cache", "bthserv", "Bluetooth", "BthAvctpSvc", "Bluetooth Audio Control", "hidserv", "Input Devices",
            "DeviceAssociationService", "Device Association", "WpnService", "Notifications", "WpnUserService", "Notifications",
            "CDPSvc", "Connected Devices", "CDPUserSvc", "Connected Devices", "cbdhsvc", "Clipboard", "camsvc", "App Permissions",
            "TokenBroker", "Web Account Manager", "wscsvc", "Security Center", "wlidsvc", "Microsoft Account",
            "XblAuthManager", "Xbox Sign-in", "XblGameSave", "Xbox Game Save", "XboxNetApiSvc", "Xbox Networking", "XboxGipSvc", "Xbox Accessories",
            "WerSvc", "Windows Error Reporting", "W32Time", "Windows Time");

        static Dictionary<string, string> Table(params string[] pairs)
        {
            Dictionary<string, string> t = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i + 1 < pairs.Length; i += 2) t[pairs[i]] = pairs[i + 1];
            return t;
        }

        // Whether a name (what is in the brackets) is one of the list's: other makers' services can run in svchost.exe too
        public static bool IsKnown(string title)
        {
            foreach (string t in Known.Values) { if (t.Equals(title, StringComparison.OrdinalIgnoreCase)) return true; }
            return false;
        }

        // A service of one account only (CDPUserSvc_1a2b3c) has a number at its end that is another one after each sign-in
        static string Title(string service)
        {
            int cut = service.LastIndexOf('_'), digits = service.Length - cut - 1;
            if (cut > 0 && digits >= 4 && digits <= 16)
            {
                bool hex = true;
                for (int i = cut + 1; i < service.Length; i++) hex &= Uri.IsHexDigit(service[i]);
                if (hex) service = service.Substring(0, cut);
            }
            string t;
            return Known.TryGetValue(service, out t) ? t : service;
        }

        // "svchost.exe (Delivery Optimization)": 64 characters at most, which is where the graph's file cuts a name
        static string Named(string what)
        {
            what = ZhStutterTrace.Clean(what);
            if (what.Length > 50) what = what.Substring(0, 50).Trim();
            return what.Length == 0 ? "svchost.exe" : "svchost.exe (" + what + ")";
        }

        // The word after an option in a command line: -s has the service, -k the group of services that share a process
        static string After(string line, string option)
        {
            line = line ?? "";
            int at = line.IndexOf(" " + option + " ", StringComparison.OrdinalIgnoreCase);
            if (at < 0) return "";
            string rest = line.Substring(at + option.Length + 2).Trim();
            int end = rest.IndexOf(' ');
            return (end < 0 ? rest : rest.Substring(0, end)).Trim('"');
        }

        static string Group(string line)
        {
            string group = After(line, "-k");
            // Windows writes these two in two ways
            if (group.Equals("netsvcs", StringComparison.OrdinalIgnoreCase)) return "netsvcs";
            if (group.Equals("LocalService", StringComparison.OrdinalIgnoreCase)) return "LocalService";
            return group;
        }

        // Several services in one process. No list and no count: they change from check to check, and two runs have to match.
        static string Shared(string group)
        {
            switch (group.ToLowerInvariant())
            {
                case "rpcss": return "Remote Procedure Call";
                case "dcomlaunch": return "Windows' core services";
                case "localservicenonetworkfirewall": return "Windows Firewall";
                case "": return "several services";
            }
            return "several services: " + group;
        }

        // The name for a svchost.exe of the kernel trace. Services: from Now, null when Windows didn't say.
        public static string Name(string line, uint process, Dictionary<int, string> services)
        {
            string one = After(line, "-s"), name;
            if (one.Length > 0) return Named(Title(one));
            if (services == null) return Named("");
            if (services.TryGetValue(unchecked((int)process), out name)) return name;
            // It ended before Windows was asked
            string group = Group(line);
            return Named(group.Length > 0 ? "group " + group : "");
        }

        // The names of the processes with services that run now, by process. Read-only, about 20 ms.
        public static Dictionary<int, string> Now()
        {
            Dictionary<int, List<string>> all = null;
            IntPtr m = OpenSCManagerW(null, null, 4);
            int error = m == IntPtr.Zero ? Marshal.GetLastWin32Error() : 0;
            if (m != IntPtr.Zero)
            {
                try
                {
                    // 256 KB is the most that Windows takes for this
                    for (int size = 65536; all == null && size <= 262144; size *= 2)
                    {
                        IntPtr b = Marshal.AllocHGlobal(size);
                        try
                        {
                            int needed, count, resume = 0;
                            // 0x30: the services that run in a process, also those of one account. 1: only the ones that run.
                            if (EnumServicesStatusExW(m, 0, 0x30, 1, b, size, out needed, out count, ref resume, null)) all = Read(b, count);
                            else { error = Marshal.GetLastWin32Error(); if (error != 234) break; }
                        }
                        finally { Marshal.FreeHGlobal(b); }
                    }
                }
                finally { CloseServiceHandle(m); }
            }
            if (all == null) throw new InvalidOperationException("Windows' error " + error);
            Dictionary<int, string> names = new Dictionary<int, string>();
            foreach (KeyValuePair<int, List<string>> kv in all) names[kv.Key] = Named(kv.Value.Count == 1 ? Title(kv.Value[0]) : Shared(Group(CommandOf(kv.Value[0]))));
            return names;
        }

        // ENUM_SERVICE_STATUS_PROCESS, 64-bit: 56 bytes each, the address of the name at 0, the process at 44
        static Dictionary<int, List<string>> Read(IntPtr b, int count)
        {
            Dictionary<int, List<string>> all = new Dictionary<int, List<string>>();
            for (int i = 0; i < count; i++)
            {
                int id = Marshal.ReadInt32(b, i * 56 + 44);
                string name = Marshal.PtrToStringUni(Marshal.ReadIntPtr(b, i * 56));
                if (id == 0 || string.IsNullOrEmpty(name)) continue;
                List<string> l;
                if (!all.TryGetValue(id, out l)) { l = new List<string>(1); all[id] = l; }
                l.Add(name);
            }
            return all;
        }

        static string CommandOf(string service)
        {
            try
            {
                using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + service))
                    return k == null ? "" : k.GetValue("ImagePath") as string ?? "";
            }
            catch { return ""; }
        }
    }

    // Looks up in the kernel trace what happened while a game's stutters lasted: which programs' threads ran on which CPU
    // (the thread switches), the game's disk reads and the pages it had to wait for, and the programs that were started.
    public static class ZhStutterTrace
    {
        const int MaxRuns = 3000000;
        const int MaxReads = 1000000;
        const double MaxSeconds = 10.0;  // of stutters together: 24 bytes are kept per thread switch inside them

        // Why: what the thread began to wait for at the end of its run (Windows' wait reason), 255 when it didn't wait or the
        // stretch ended first
        struct Run { public ulong From; public ulong To; public uint Thread; public byte Cpu; public bool Pushed; public byte Why; }
        struct Io { public ulong From; public ulong To; public uint Thread; public uint Bytes; public bool Fault; }
        // Windows uses a thread's or a process' number again once it is free, so each one has the time it holds from
        struct Owner { public ulong Since; public uint Process; }
        struct Program { public ulong Since; public string Name; }

        sealed class Stretch
        {
            public ZhFrameStutter Stutter;
            public bool Usual;   // not a stutter: for comparison with one (AddUsual)
            public ulong From;
            public ulong To;
            public readonly List<Run> Runs = new List<Run>(1024);
        }

        // Keeps what a thread did between two switches: for the stretches it touches, and for the graph's columns
        sealed class RunBook
        {
            // Each thread's time in each of the graph's columns: the key is the column and the thread
            public readonly Dictionary<long, long> ByColumn = new Dictionary<long, long>(65536);
            public bool TooMany;
            readonly List<Stretch> wins;
            readonly ulong ws, we;
            readonly int columns;
            readonly double perColumn;
            readonly int[] nextWin = new int[256];
            int runs;

            public RunBook(List<Stretch> wins, ulong ws, ulong we, int columns, double perColumn)
            {
                this.wins = wins;
                this.ws = ws;
                this.we = we;
                this.columns = columns;
                this.perColumn = perColumn;
            }

            // The next run on this CPU can be earlier than the one before
            public void Rewind(int cpu) { nextWin[cpu] = 0; }

            public void Add(int cpu, uint who, ulong from, ulong to, bool pushed, byte why)
            {
                int k = nextWin[cpu];
                while (k < wins.Count && wins[k].To <= from) k++;
                nextWin[cpu] = k;
                for (; k < wins.Count && wins[k].From < to; k++)
                {
                    if (runs >= MaxRuns) { TooMany = true; break; }
                    Run r;
                    r.From = Math.Max(from, wins[k].From);
                    r.To = Math.Min(to, wins[k].To);
                    r.Thread = who;
                    r.Cpu = (byte)cpu;
                    r.Pushed = pushed && to <= wins[k].To;
                    r.Why = to < wins[k].To ? why : (byte)255;
                    wins[k].Runs.Add(r);
                    runs++;
                }
                ulong a = Math.Max(from, ws), b = Math.Min(to, we);
                while (a < b)
                {
                    int c = Math.Min(columns - 1, (int)((double)(a - ws) / perColumn));
                    ulong edge = c == columns - 1 ? b : Math.Min(b, Math.Max(a + 1UL, ws + (ulong)((c + 1) * perColumn)));
                    long key = ((long)c << 32) | who, t;
                    ByColumn.TryGetValue(key, out t);
                    ByColumn[key] = t + (long)(edge - a);
                    a = edge;
                }
            }
        }

        static void Note(Dictionary<uint, List<Owner>> map, uint thread, uint process, ulong since)
        {
            List<Owner> l;
            if (!map.TryGetValue(thread, out l)) { l = new List<Owner>(1); map[thread] = l; }
            if (since == 0UL) { foreach (Owner o in l) { if (o.Process == process) return; } }
            Owner n;
            n.Since = since;
            n.Process = process;
            l.Add(n);
        }

        static uint ProcessOf(Dictionary<uint, List<Owner>> map, uint thread, ulong at)
        {
            List<Owner> l;
            if (thread == 0) return 0u;
            if (!map.TryGetValue(thread, out l)) return uint.MaxValue;
            int best = 0;
            for (int i = 1; i < l.Count; i++)
            {
                bool now = l[i].Since <= at, had = l[best].Since <= at;
                if (now ? (!had || l[i].Since > l[best].Since) : (!had && l[i].Since < l[best].Since)) best = i;
            }
            return l[best].Process;
        }

        // Whether a read is kept for later: one at a time that counts. With very many of them, only those of the game, of
        // Windows' own threads (up to half of the places) and of threads that aren't known yet.
        static bool Keep(List<Io> ios, ulong from, ulong to, ulong first, ulong last, uint thread, Dictionary<uint, List<Owner>> owners, uint game)
        {
            if (ios.Count >= MaxReads || to <= first || from >= last) return false;
            if (ios.Count < MaxReads / 4) return true;
            uint p = ProcessOf(owners, thread, to);
            return p == game || p == uint.MaxValue || (p == 4 && ios.Count < MaxReads / 2);
        }

        static void Note(Dictionary<uint, List<Program>> map, uint process, string name, ulong since)
        {
            List<Program> l;
            if (!map.TryGetValue(process, out l)) { l = new List<Program>(1); map[process] = l; }
            if (since == 0UL) { foreach (Program o in l) { if (o.Name == name) return; } }
            Program n;
            n.Since = since;
            n.Name = name;
            l.Add(n);
        }

        static string NameOf(Dictionary<uint, List<Program>> map, uint process, ulong at)
        {
            List<Program> l;
            if (process == 4) return "Windows (System)";
            if (!map.TryGetValue(process, out l)) return "";
            int best = 0;
            for (int i = 1; i < l.Count; i++)
            {
                bool now = l[i].Since <= at, had = l[best].Since <= at;
                if (now ? (!had || l[i].Since > l[best].Since) : (!had && l[i].Since < l[best].Since)) best = i;
            }
            return l[best].Name;
        }

        // Where the program's name begins in a process event: after the user's SID, whose length differs. -1 when that is cut off.
        static int NameAt(byte[] d, int at, int length)
        {
            int o = at + 36, end = at + length;
            if (length < 41) return -1;
            if (ZhEtlDpcParser.U32(d, o) == 0) o += 4;
            else
            {
                // TOKEN_USER (16 bytes), then the SID: revision, count, authority (6 bytes), count x 4 bytes
                if (o + 18 > end || d[o + 16] != 1 || d[o + 17] > 15) return -1;
                o += 16 + 8 + 4 * d[o + 17];
            }
            return o;
        }

        // The command line in a process event, in UTF-16 behind the program's name. "" when its end is missing.
        static string CommandLine(byte[] d, int at, int length)
        {
            int o = NameAt(d, at, length), end = at + length, n = 0;
            if (o < 0) return "";
            while (o < end && d[o] != 0) o++;
            o++;
            while (o + n + 1 < end && n < 4096 && (d[o + n] != 0 || d[o + n + 1] != 0)) n += 2;
            return n == 0 || n >= 4096 || o + n + 1 >= end ? "" : Encoding.Unicode.GetString(d, o, n);
        }

        static string ProgramName(byte[] d, int at, int length)
        {
            int o = NameAt(d, at, length), end = at + length, n = 0;
            if (o < 0) return "";
            while (o + n < end && d[o + n] != 0 && n < 260) n++;
            if (n == 0 || o + n >= end) return "";
            return Clean(Encoding.Default.GetString(d, o, n));
        }

        // A name for the report: at most 64 characters, without control characters and the ones the graph's file uses
        public static string Clean(string name)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char c in name ?? "")
            {
                if (sb.Length >= 64) break;
                if (!char.IsControl(c) && c != '|' && c != '"') sb.Append(c);
            }
            return sb.ToString().Trim();
        }

        static readonly HashSet<string> GraphicsDlls = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "d3d12core.dll", "vulkan-1.dll", "d3d11.dll", "d3d9.dll", "opengl32.dll" };

        static string ApiOf(HashSet<string> dlls)
        {
            // OpenGL's DLL says little: NVIDIA's driver loads it for other games too, and a game can have it next to Vulkan's
            bool vulkan = dlls.Contains("vulkan-1.dll"), gl = dlls.Contains("opengl32.dll");
            // D3D12Core.dll comes with the first Direct3D 12 device; d3d12.dll alone can be just a game asking for one. Next to
            // Vulkan's DLL nothing tells which one draws: NVIDIA's driver can show a Vulkan game's picture through Direct3D 12.
            if (dlls.Contains("d3d12core.dll")) return !vulkan ? "DirectX 12" : gl ? "DirectX 12, Vulkan or OpenGL" : "DirectX 12 or Vulkan";
            if (vulkan) return gl ? "Vulkan or OpenGL" : "Vulkan";
            if (dlls.Contains("d3d11.dll")) return "DirectX 11";
            if (dlls.Contains("d3d9.dll")) return "DirectX 9";
            return gl ? "OpenGL" : "";
        }

        // gameProcess: the game's process (ZhFrameResult.Pid). windowStartQpc / windowEndQpc: the measured seconds. stutters:
        // the longest first; what is found goes into them.
        public static ZhActivity Read(string etlPath, long windowStartQpc, long windowEndQpc, int gameProcess, ZhFrameStutter[] stutters)
        {
            return Read(etlPath, windowStartQpc, windowEndQpc, gameProcess, stutters, null);
        }

        // Services: the names for svchost.exe by process (ZhServiceHost.Now)
        public static ZhActivity Read(string etlPath, long windowStartQpc, long windowEndQpc, int gameProcess, ZhFrameStutter[] stutters, Dictionary<int, string> services)
        {
            ZhActivity res = new ZhActivity();
            try
            {
                if (gameProcess <= 0 || windowStartQpc <= 0 || windowEndQpc <= windowStartQpc) { res.Error = "No game to look up."; return res; }
                ulong ws = (ulong)windowStartQpc, we = (ulong)windowEndQpc;
                uint game = (uint)gameProcess;
                double perMs = Stopwatch.Frequency / 1000.0;

                List<Stretch> wins = new List<Stretch>();
                double sumMs = 0.0;
                foreach (ZhFrameStutter s in stutters ?? new ZhFrameStutter[0])
                {
                    if (s == null || s.StartQpc <= 0 || s.EndQpc <= s.StartQpc || sumMs + s.FrameMs > 1000.0 * MaxSeconds) continue;
                    sumMs += s.FrameMs;
                    Stretch w = new Stretch();
                    w.Stutter = s;
                    w.From = (ulong)s.StartQpc;
                    w.To = (ulong)s.EndQpc;
                    wins.Add(w);
                }
                AddUsual(wins, ws, we, perMs);
                // The measured seconds, with the frames at their edges
                ulong first = ws, last = we;
                foreach (Stretch w in wins) { first = Math.Min(first, w.From); last = Math.Max(last, w.To); }

                Dictionary<uint, List<Owner>> owners = new Dictionary<uint, List<Owner>>(8192);
                Dictionary<uint, List<Program>> programs = new Dictionary<uint, List<Program>>(1024);
                List<KeyValuePair<ulong, uint>> starts = new List<KeyValuePair<ulong, uint>>();
                List<Io> ios = new List<Io>(4096);
                HashSet<string> dlls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                int columns = ZhFrameGraph.MaxColumns;
                double perColumn = (double)(we - ws) / columns;
                RunBook book = new RunBook(wins, ws, we, columns, perColumn);

                uint[] thread = new uint[256];
                ulong[] since = new ulong[256];
                bool[] cpuSeen = new bool[256];
                // The thread that a CPU's first switch ended, and how
                uint[] headThread = new uint[256];
                ulong[] headEnd = new ulong[256];
                bool[] headPushed = new bool[256];
                byte[] headWhy = new byte[256];
                ulong firstSwitch = ulong.MaxValue, lastSwitch = 0;
                int switches = 0, cpus = 0;

                using (ZhEtlFile etl = ZhEtlFile.Open(etlPath))
                {
                    if (etl == null) { res.Error = "Trace file could not be opened."; return res; }
                    while (etl.NextBuffer())
                    {
                        byte[] d = etl.Data;
                        int cpu = etl.Cpu & 255;
                        while (etl.NextEvent())
                        {
                            int at = etl.At, len = etl.Length;
                            ulong ts = etl.Time;
                            if (etl.Group == 0x05)
                            {
                                if (etl.Type == 36 && len >= 16)
                                {
                                    uint now = ZhEtlDpcParser.U32(d, at), before = ZhEtlDpcParser.U32(d, at + 4);
                                    byte state = d[at + 14];
                                    switches++;
                                    if (ts < firstSwitch) firstSwitch = ts;
                                    if (ts > lastSwitch) lastSwitch = ts;
                                    // 1, 3 and 7: it was ready to go on, so another thread took the CPU (5 is waiting)
                                    bool pushed = state == 1 || state == 3 || state == 7;
                                    byte why = state == 5 ? d[at + 12] : (byte)255;
                                    if (!cpuSeen[cpu])
                                    {
                                        cpuSeen[cpu] = true;
                                        cpus++;
                                        headThread[cpu] = before;
                                        headEnd[cpu] = ts;
                                        headPushed[cpu] = pushed;
                                        headWhy[cpu] = why;
                                    }
                                    else if (thread[cpu] == before && before != 0 && ts > since[cpu]) book.Add(cpu, before, since[cpu], ts, pushed, why);
                                    thread[cpu] = now;
                                    since[cpu] = ts;
                                }
                                else if ((etl.Type == 1 || etl.Type == 2 || etl.Type == 3 || etl.Type == 4) && len >= 8)
                                    Note(owners, ZhEtlDpcParser.U32(d, at + 4), ZhEtlDpcParser.U32(d, at), etl.Type == 1 ? ts : 0UL);
                            }
                            else if (etl.Group == 0x03 && (etl.Type == 1 || etl.Type == 2 || etl.Type == 3 || etl.Type == 4 || etl.Type == 39) && len >= 41)
                            {
                                uint id = ZhEtlDpcParser.U32(d, at + 8);
                                string name = ProgramName(d, at, len);
                                if (name.Equals("svchost.exe", StringComparison.OrdinalIgnoreCase)) name = ZhServiceHost.Name(CommandLine(d, at, len), id, services);
                                if (name.Length > 0) Note(programs, id, name, etl.Type == 1 ? ts : 0UL);
                                if (etl.Type == 1) starts.Add(new KeyValuePair<ulong, uint>(ts, id));
                            }
                            else if (etl.Group == 0x01 && etl.Type == 10 && len >= 52)
                            {
                                ulong took = ZhEtlDpcParser.U64(d, at + 40);
                                uint by = ZhEtlDpcParser.U32(d, at + 48);
                                if (took > 0 && took < ts && Keep(ios, ts - took, ts, first, last, by, owners, game))
                                {
                                    Io o;
                                    o.From = ts - took;
                                    o.To = ts;
                                    o.Thread = by;
                                    o.Bytes = ZhEtlDpcParser.U32(d, at + 8);
                                    o.Fault = false;
                                    ios.Add(o);
                                }
                            }
                            else if (etl.Group == 0x02 && etl.Type == 32 && len >= 40)
                            {
                                ulong began = ZhEtlDpcParser.U64(d, at);
                                uint by = ZhEtlDpcParser.U32(d, at + 32);
                                if (began > 0 && began < ts && Keep(ios, began, ts, first, last, by, owners, game))
                                {
                                    Io o;
                                    o.From = began;
                                    o.To = ts;
                                    o.Thread = by;
                                    o.Bytes = ZhEtlDpcParser.U32(d, at + 36);
                                    o.Fault = true;
                                    ios.Add(o);
                                }
                            }
                            else if (etl.Group == 20 && (etl.Type == 3 || etl.Type == 10) && len >= 58 && ZhEtlDpcParser.U32(d, at + 16) == game)
                            {
                                int n = 0, max = len - 56;
                                while (n + 1 < max && (d[at + 56 + n] != 0 || d[at + 57 + n] != 0)) n += 2;
                                string leaf = Encoding.Unicode.GetString(d, at + 56, n);
                                leaf = leaf.Substring(leaf.LastIndexOf('\\') + 1);
                                if (GraphicsDlls.Contains(leaf)) dlls.Add(leaf);
                            }
                        }
                    }
                    if (!etl.SameClock) { res.Error = "The trace has another clock."; return res; }
                    if (etl.Cpus > cpus && etl.Cpus <= 256) cpus = etl.Cpus;
                    // What ran before a CPU's first switch or after its last one has only one end in the trace. On a quiet PC a
                    // thread that never waits can run like that for seconds. Only when the trace is whole: where a switch is
                    // missing, a thread that stopped long ago would seem to run on.
                    if (etl.Whole && lastSwitch >= we)
                    {
                        for (int c = 0; c < 256; c++)
                        {
                            if (!cpuSeen[c]) continue;
                            if (thread[c] != 0 && lastSwitch > since[c]) book.Add(c, thread[c], since[c], lastSwitch, false, 255);
                            book.Rewind(c);
                            if (headThread[c] != 0 && headEnd[c] > firstSwitch) book.Add(c, headThread[c], firstSwitch, headEnd[c], headPushed[c], headWhy[c]);
                        }
                    }
                }
                res.Api = ApiOf(dlls);
                if (switches == 0) { res.Error = "The trace has no thread switches."; return res; }
                if (lastSwitch < we) res.GapSec = (we - lastSwitch) / (1000.0 * perMs);
                // What the trace has of the check: all shares are of this time
                ulong until = Math.Min(we, lastSwitch);

                ByColumn(res, book.ByColumn, owners, programs, game, ws, until, perColumn, columns, cpus);

                // The game's disk reads and the pages it waited for
                ZhSpans reads = new ZhSpans(), faults = new ZhSpans();
                // What Windows' own threads read: most reads that a program makes go through Windows' cache, and these threads
                // do them, so the game's own ones above don't have them
                ZhSpans cache = new ZhSpans();
                List<Io> own = new List<Io>();
                foreach (Io o in ios)
                {
                    uint by = ProcessOf(owners, o.Thread, o.To);
                    if (by == 4 && !o.Fault) cache.Add(o.From, o.To);
                    if (by != game) continue;
                    own.Add(o);
                    reads.Add(o.From, o.To);
                    if (o.Fault) faults.Add(o.From, o.To);
                }
                own.Sort(delegate(Io x, Io y) { return x.To.CompareTo(y.To); });
                double inside = 0.0, insideRead = 0.0, insideFault = 0.0, faultUsual = 0.0;
                foreach (Stretch w in wins)
                {
                    if (w.Usual || w.To > until) continue;
                    inside += w.To - w.From;
                    insideRead += reads.Covered(w.From, w.To);
                    insideFault += faults.Covered(w.From, w.To);
                }
                double outside = (double)until - (double)ws - inside;
                if (outside > 0.0)
                {
                    res.ReadUsualPct = Math.Max(0.0, 100.0 * (reads.Covered(ws, until) - insideRead) / outside);
                    faultUsual = Math.Max(0.0, 100.0 * (faults.Covered(ws, until) - insideFault) / outside);
                }

                if (book.TooMany) res.Error = "Too much happened in the stutters to look it all up.";
                double usualMs = 0.0, usualKept = 0.0, usualScan = 0.0, usualCache = 0.0;
                foreach (Stretch w in wins)
                {
                    if (book.TooMany || w.From < firstSwitch || w.To > lastSwitch) continue;
                    Explain(w, owners, programs, game, own, cache, starts, cpus, perMs);
                    if (w.Usual) { usualMs += (w.To - w.From) / perMs; usualKept += w.Stutter.KeptMs; }
                    if (w.Usual) { usualScan += w.Stutter.ScanMs; usualCache += w.Stutter.CacheMs; }
                }
                foreach (Stretch w in wins)
                {
                    if (!w.Stutter.Explained) continue;
                    w.Stutter.ReadUsualPct = res.ReadUsualPct;
                    w.Stutter.FaultUsualPct = faultUsual;
                    w.Stutter.KeptUsualPct = usualMs > 0.0 ? 100.0 * usualKept / usualMs : 0.0;
                    w.Stutter.OthersUsualPct = res.OthersPct;
                    w.Stutter.ScanUsualPct = usualMs > 0.0 ? 100.0 * usualScan / usualMs : 0.0;
                    w.Stutter.CacheUsualPct = usualMs > 0.0 ? 100.0 * usualCache / usualMs : 0.0;
                }
                res.Ok = true;
            }
            catch (Exception ex) { res.Ok = false; res.Error = ex.Message; }
            return res;
        }

        // For comparison, stretches outside the stutters: one as long as each stutter, about a second away from it. The
        // distances are uneven, so that with a stutter every second they don't all end up in another one.
        static void AddUsual(List<Stretch> wins, ulong ws, ulong we, double perMs)
        {
            int stutters = wins.Count;
            for (int i = 0; i < stutters; i++)
            {
                foreach (double off in new double[] { -830.0, 830.0, -1370.0, 1370.0, -610.0, 610.0, -2190.0, 2190.0 })
                {
                    double at = wins[i].From + off * perMs;
                    ulong len = wins[i].To - wins[i].From;
                    if (at < ws || at + len > we) continue;
                    ulong a = (ulong)at, b = a + len;
                    if (wins.Exists(delegate(Stretch o) { return a < o.To && b > o.From; })) continue;
                    Stretch w = new Stretch();
                    w.Usual = true;
                    w.Stutter = new ZhFrameStutter();
                    w.From = a;
                    w.To = b;
                    wins.Add(w);
                    break;
                }
            }
            wins.Sort(delegate(Stretch x, Stretch y) { return x.From.CompareTo(y.From); });
        }

        // The other programs' and the game's CPU time in each of the graph's columns
        static void ByColumn(ZhActivity res, Dictionary<long, long> byColumn, Dictionary<uint, List<Owner>> owners, Dictionary<uint, List<Program>> programs, uint game, ulong ws, ulong until, double perColumn, int columns, int cpus)
        {
            Dictionary<string, int> slot = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            List<string> names = new List<string>();
            List<double> total = new List<double>();
            Dictionary<long, double> cell = new Dictionary<long, double>(byColumn.Count);
            double gameTicks = 0.0;
            foreach (KeyValuePair<long, long> kv in byColumn)
            {
                int c = (int)(kv.Key >> 32);
                ulong at = ws + (ulong)((c + 0.5) * perColumn);
                uint process = ProcessOf(owners, (uint)(kv.Key & 0xFFFFFFFFL), at);
                if (process == game) { gameTicks += kv.Value; continue; }
                string name = NameOf(programs, process, at);
                if (name.Length == 0) name = "unknown";
                int i;
                if (!slot.TryGetValue(name, out i)) { i = names.Count; slot[name] = i; names.Add(name); total.Add(0.0); }
                total[i] += kv.Value;
                long key = ((long)c << 32) | (uint)i;
                double t;
                cell.TryGetValue(key, out t);
                cell[key] = t + kv.Value;
            }
            double all = Math.Max(1.0, (double)until - (double)ws) * Math.Max(1, cpus);
            int n = names.Count;
            int[] order = new int[n], place = new int[n];
            double[] by = new double[n];
            for (int i = 0; i < n; i++) { order[i] = i; by[i] = -total[i]; }
            Array.Sort(by, order);
            for (int i = 0; i < n; i++) place[order[i]] = i;
            int keep = Math.Min(n, 100);
            res.Names = new string[keep];
            res.Pcts = new double[keep];
            for (int i = 0; i < keep; i++) { res.Names[i] = names[order[i]]; res.Pcts[i] = 100.0 * total[order[i]] / all; }
            for (int i = 0; i < n; i++) res.OthersPct += 100.0 * total[i] / all;
            res.GamePct = 100.0 * gameTicks / all;
            res.Others = new double[columns];
            res.OthersTop = new int[columns];
            double[] most = new double[columns];
            for (int c = 0; c < columns; c++) res.OthersTop[c] = -1;
            double one = perColumn * Math.Max(1, cpus);
            foreach (KeyValuePair<long, double> kv in cell)
            {
                int c = (int)(kv.Key >> 32), i = place[(int)(kv.Key & 0xFFFFFFFFL)];
                res.Others[c] += 100.0 * kv.Value / one;
                if (i < keep && kv.Value > most[c]) { most[c] = kv.Value; res.OthersTop[c] = i; }
            }
        }

        static void Explain(Stretch w, Dictionary<uint, List<Owner>> owners, Dictionary<uint, List<Program>> programs, uint game, List<Io> own, ZhSpans cache, List<KeyValuePair<ulong, uint>> starts, int cpus, double perMs)
        {
            ZhFrameStutter s = w.Stutter;
            s.Explained = true;
            List<Run> runs = w.Runs;
            int n = runs.Count;
            uint[] process = new uint[n];
            double busy = 0.0, others = 0.0;
            Dictionary<string, double> byProgram = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            Dictionary<uint, double> byThread = new Dictionary<uint, double>();
            Dictionary<uint, uint> known = new Dictionary<uint, uint>();
            for (int i = 0; i < n; i++)
            {
                uint p;
                if (!known.TryGetValue(runs[i].Thread, out p)) { p = ProcessOf(owners, runs[i].Thread, w.To); known[runs[i].Thread] = p; }
                process[i] = p;
                double t = runs[i].To - runs[i].From, x;
                busy += t;
                if (p == game)
                {
                    byThread.TryGetValue(runs[i].Thread, out x);
                    byThread[runs[i].Thread] = x + t;
                    continue;
                }
                others += t;
                string name = NameOf(programs, p, w.To);
                if (name.Length == 0) continue;
                byProgram.TryGetValue(name, out x);
                byProgram[name] = x + t;
            }
            double all = (double)(w.To - w.From) * Math.Max(1, cpus);
            s.AllBusyPct = Math.Min(100.0, 100.0 * busy / all);
            s.OthersPct = 100.0 * others / all;
            foreach (KeyValuePair<string, double> kv in byProgram)
            {
                double pct = 100.0 * kv.Value / all;
                if (pct > s.OtherPct) { s.OtherPct = pct; s.OtherProgram = kv.Key; }
            }
            foreach (KeyValuePair<uint, double> kv in byThread) s.GameBusyMs = Math.Max(s.GameBusyMs, kv.Value / perMs);
            Kept(w, process, programs, game, perMs);
            Waited(w, process, programs, game, cache, perMs);

            ZhSpans read = new ZhSpans(), fault = new ZhSpans();
            foreach (Io o in own)
            {
                // Only the ones that ended inside the frame: it didn't wait for one that went on
                if (o.To <= w.From) continue;
                if (o.To > w.To) break;
                if (o.Fault) { fault.Add(Math.Max(o.From, w.From), o.To); continue; }
                read.Add(Math.Max(o.From, w.From), o.To);
                s.ReadMB += o.Bytes / 1048576.0;
            }
            s.ReadMs = read.Covered(w.From, w.To) / perMs;
            s.FaultMs = fault.Covered(w.From, w.To) / perMs;
            ulong early = (ulong)(30.0 * perMs);
            foreach (KeyValuePair<ulong, uint> st in starts)
            {
                if (st.Key + early < w.From || st.Key > w.To || st.Value == game) continue;
                s.Started = NameOf(programs, st.Value, st.Key);
                if (s.Started.Length > 0) break;
            }
        }

        // Antivirus programs that check a file while the program that opens it waits
        static readonly HashSet<string> Scanners = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "MsMpEng.exe", "MBAMService.exe", "AvastSvc.exe", "AVGSvc.exe", "ekrn.exe", "avp.exe", "bdservicehost.exe", "vsserv.exe" };

        // What the game's threads waited for: the one with the most of it, all its waits together. Only waits that ended inside
        // the frame: it didn't wait for one that went on.
        // An antivirus program's check: the thread that opens a file waits inside Windows (reasons 0 and 7, Executive), and at
        // that moment one of the antivirus program's threads begins to work, on any CPU, until the check is done. That the
        // program works meanwhile isn't enough: it often does, and a wait for the graphics card can look the same.
        // Windows' reads for its cache: a wait for a page of a file (reasons 2 and 9, PageIn) that they fill.
        static void Waited(Stretch w, uint[] process, Dictionary<uint, List<Program>> programs, uint game, ZhSpans cache, double perMs)
        {
            ZhFrameStutter s = w.Stutter;
            List<Run> runs = w.Runs;
            List<int> own = new List<int>(), found = new List<int>();
            for (int i = 0; i < runs.Count; i++)
            {
                if (process[i] == game) own.Add(i);
                // One that goes on from before the frame didn't begin with a wait
                else if (runs[i].From > w.From && Scanners.Contains(NameOf(programs, process[i], w.To))) found.Add(i);
            }
            if (found.Count == 0 && cache.Count == 0) return;
            own.Sort(delegate(int x, int y) { int c = runs[x].Thread.CompareTo(runs[y].Thread); return c != 0 ? c : runs[x].From.CompareTo(runs[y].From); });
            int[] scans = found.ToArray();
            ulong[] began = new ulong[scans.Length];
            for (int i = 0; i < scans.Length; i++) began[i] = runs[scans[i]].From;
            Array.Sort(began, scans);
            ulong before = (ulong)(0.05 * perMs), after = (ulong)(0.25 * perMs);
            double scan = 0.0, read = 0.0, longest = 0.0;
            string by = "";
            for (int i = 0; i + 1 < own.Count; i++)
            {
                Run r = runs[own[i]], next = runs[own[i + 1]];
                if (next.Thread != r.Thread) { scan = 0.0; read = 0.0; longest = 0.0; continue; }
                if (next.From <= r.To) continue;
                double half = 0.5 * (next.From - r.To);
                if (r.Why == 2 || r.Why == 9)
                {
                    double covered = cache.Covered(r.To, next.From);
                    if (covered < half) continue;
                    read += covered;
                    s.CacheMs = Math.Max(s.CacheMs, read / perMs);
                    continue;
                }
                if (r.Why != 0 && r.Why != 7) continue;
                int j = Array.BinarySearch(began, r.To - before);
                if (j < 0) j = ~j;
                double worked = 0.0;
                int who = -1;
                for (; j < scans.Length && began[j] <= r.To + after; j++)
                {
                    double t = 0.0;
                    uint one = runs[scans[j]].Thread;
                    for (int k = j; k < scans.Length && began[k] < next.From; k++)
                    {
                        Run o = runs[scans[k]];
                        if (o.Thread == one && o.To > r.To) t += Math.Min(o.To, next.From) - Math.Max(o.From, r.To);
                    }
                    if (t > worked) { worked = t; who = scans[j]; }
                }
                if (who < 0 || worked < half) continue;
                scan += worked;
                if (worked > longest) { longest = worked; by = NameOf(programs, process[who], w.To); }
                if (scan / perMs > s.ScanMs) { s.ScanMs = scan / perMs; s.ScanBy = by; }
            }
        }

        // The game's thread that other programs kept off its CPU the longest: it was ready to go on, and one of their
        // threads ran there in its place
        static void Kept(Stretch w, uint[] process, Dictionary<uint, List<Program>> programs, uint game, double perMs)
        {
            List<Run> runs = w.Runs;
            int n = runs.Count;
            int[] byCpu = new int[n], byThread = new int[n], place = new int[n];
            for (int i = 0; i < n; i++) { byCpu[i] = i; byThread[i] = i; }
            Array.Sort(byCpu, delegate(int x, int y) { int c = runs[x].Cpu.CompareTo(runs[y].Cpu); return c != 0 ? c : runs[x].From.CompareTo(runs[y].From); });
            Array.Sort(byThread, delegate(int x, int y) { int c = runs[x].Thread.CompareTo(runs[y].Thread); return c != 0 ? c : runs[x].From.CompareTo(runs[y].From); });
            for (int i = 0; i < n; i++) place[byCpu[i]] = i;
            Dictionary<string, double> by = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            double sum = 0.0;
            for (int i = 0; i < n; i++)
            {
                Run r = runs[byThread[i]];
                bool last = i + 1 >= n || runs[byThread[i + 1]].Thread != r.Thread;
                if (r.Pushed && process[byThread[i]] == game)
                {
                    ulong back = last ? w.To : runs[byThread[i + 1]].From;
                    for (int k = place[byThread[i]] + 1; k < n; k++)
                    {
                        Run o = runs[byCpu[k]];
                        if (o.Cpu != r.Cpu || o.From >= back) break;
                        if (process[byCpu[k]] == game) continue;
                        double t = Math.Min(o.To, back) - o.From, x;
                        string name = NameOf(programs, process[byCpu[k]], o.From);
                        if (name.Length == 0) name = "unknown";
                        by.TryGetValue(name, out x);
                        by[name] = x + t;
                        sum += t;
                    }
                }
                if (!last) continue;
                if (sum / perMs > w.Stutter.KeptMs)
                {
                    w.Stutter.KeptMs = sum / perMs;
                    double most = 0.0;
                    foreach (KeyValuePair<string, double> kv in by) { if (kv.Value > most) { most = kv.Value; w.Stutter.KeptBy = kv.Key; } }
                    w.Stutter.KeptByMs = most / perMs;
                }
                by.Clear();
                sum = 0.0;
            }
        }
    }

    // The shaders that Direct3D 12 compiled for a game during a check (ZhShaderTrace.Read)
    public sealed class ZhShaderResult
    {
        public const int MaxMarks = 2000;
        public bool Ok;
        public string Error = "";
        public int Count;
        public double TotalMs;     // the compile times added up: several can run at the same time
        public double LongestMs;
        public double UsualPct;    // the share of the time outside the stutters in which at least one was being compiled
        // For the graph, in time order: when each compile began, in seconds from the measured seconds' start, and how long
        // it took. With more than MaxMarks, the longest ones.
        public double[] At = new double[0];
        public double[] Ms = new double[0];
    }

    // Reads Windows' own events about Direct3D 12 pipelines (a game's compiled shaders), from a trace that ran next to the
    // kernel trace. DirectX 11 and Vulkan games have none.
    public static class ZhShaderTrace
    {
        public const string SessionName = "ZeroHook-Shaders";
        // Microsoft-Windows-Direct3D12, its keywords and level for the pipelines, and the events as a compile starts and ends
        public const string Provider = "{5d8087dd-3a9b-4f56-90df-49196cdc4f11}";
        public const string Keywords = "0x2000000000000400";
        public const int Level = 4;
        // Windows ends the session when its file is this big. A full graphics card is what fills it: Windows then writes every
        // program's budget again and again, over 1 MB a second in all.
        public const int MaxFileMB = 256;
        const int StartEvent = 155;
        const int EndEvent = 156;
        const int MaxEvents = 2000000;
        static readonly byte[] ProviderBytes = new Guid(Provider).ToByteArray();

        static bool IsProvider(byte[] d, int at)
        {
            for (int i = 0; i < 16; i++) { if (d[at + i] != ProviderBytes[i]) return false; }
            return true;
        }

        public static ZhShaderResult Read(string etlPath, long windowStartQpc, long windowEndQpc, int gameProcess, ZhFrameStutter[] stutters)
        {
            ZhShaderResult res = new ZhShaderResult();
            try
            {
                if (gameProcess <= 0 || windowStartQpc <= 0 || windowEndQpc <= windowStartQpc) { res.Error = "No game to look up."; return res; }
                ulong ws = (ulong)windowStartQpc, we = (ulong)windowEndQpc, last = 0;
                double perMs = Stopwatch.Frequency / 1000.0;
                // A compile's two events come from the same thread, which can move to another CPU meanwhile. Each mark has
                // its time, and the thread x 2 (+ 1 at the end of a compile).
                List<KeyValuePair<ulong, ulong>> marks = new List<KeyValuePair<ulong, ulong>>();
                using (ZhEtlFile etl = ZhEtlFile.Open(etlPath))
                {
                    if (etl == null) { res.Error = "Trace file could not be opened."; return res; }
                    while (etl.NextBuffer())
                    {
                        byte[] d = etl.Data;
                        while (etl.NextEvent())
                        {
                            if (etl.Group != -1) continue;
                            if (etl.Time > last) last = etl.Time;
                            if (etl.Type != StartEvent && etl.Type != EndEvent) continue;
                            if (ZhEtlDpcParser.U32(d, etl.Header + 12) != (uint)gameProcess || !IsProvider(d, etl.Header + 24) || marks.Count >= MaxEvents) continue;
                            marks.Add(new KeyValuePair<ulong, ulong>(etl.Time, (ulong)ZhEtlDpcParser.U32(d, etl.Header + 8) * 2UL + (etl.Type == EndEvent ? 1UL : 0UL)));
                        }
                    }
                    if (!etl.SameClock) { res.Error = "The trace has another clock."; return res; }
                    // Windows ends the session when its file is full: what came later isn't known
                    if (etl.Size > (MaxFileMB - 1) * 1048576.0 && last < we) we = Math.Max(ws, last);
                }
                marks.Sort(delegate(KeyValuePair<ulong, ulong> x, KeyValuePair<ulong, ulong> y) { int c = x.Key.CompareTo(y.Key); return c != 0 ? c : x.Value.CompareTo(y.Value); });
                Dictionary<ulong, ulong> open = new Dictionary<ulong, ulong>();
                List<KeyValuePair<ulong, ulong>> compiles = new List<KeyValuePair<ulong, ulong>>();
                ZhSpans all = new ZhSpans();
                foreach (KeyValuePair<ulong, ulong> m in marks)
                {
                    ulong id = m.Value >> 1, from;
                    if ((m.Value & 1UL) == 0UL) { open[id] = m.Key; continue; }
                    if (!open.TryGetValue(id, out from)) continue;
                    open.Remove(id);
                    if (m.Key <= from || m.Key < ws || from > we) continue;
                    compiles.Add(new KeyValuePair<ulong, ulong>(from, m.Key));
                    all.Add(from, m.Key);
                    double ms = (m.Key - from) / perMs;
                    res.TotalMs += ms;
                    if (ms > res.LongestMs) res.LongestMs = ms;
                }
                res.Count = compiles.Count;

                double inside = 0.0, insideOn = 0.0;
                List<ZhFrameStutter> st = new List<ZhFrameStutter>();
                foreach (ZhFrameStutter s in stutters ?? new ZhFrameStutter[0])
                {
                    if (s == null || s.StartQpc <= 0 || s.EndQpc <= s.StartQpc) continue;
                    st.Add(s);
                    if ((ulong)s.EndQpc > we) continue;
                    inside += s.EndQpc - s.StartQpc;
                    insideOn += all.Covered((ulong)s.StartQpc, (ulong)s.EndQpc);
                }
                double outside = (double)(we - ws) - inside;
                if (outside > 0.0) res.UsualPct = Math.Max(0.0, 100.0 * (all.Covered(ws, we) - insideOn) / outside);
                compiles.Sort(delegate(KeyValuePair<ulong, ulong> x, KeyValuePair<ulong, ulong> y) { return x.Value.CompareTo(y.Value); });
                ulong[] ends = new ulong[compiles.Count];
                for (int i = 0; i < ends.Length; i++) ends[i] = compiles[i].Value;
                foreach (ZhFrameStutter s in st)
                {
                    ulong a = (ulong)s.StartQpc, b = (ulong)s.EndQpc;
                    // Only the ones that ended inside the frame: it didn't wait for one that went on
                    int i = Array.BinarySearch(ends, a);
                    if (i < 0) i = ~i;
                    while (i < ends.Length && ends[i] <= a) i++;
                    ZhSpans inFrame = new ZhSpans();
                    for (; i < ends.Length && ends[i] <= b; i++) inFrame.Add(Math.Max(a, compiles[i].Key), ends[i]);
                    s.Shaders = inFrame.Count;
                    s.ShaderMs = inFrame.Covered(a, b) / perMs;
                    s.ShaderUsualPct = res.UsualPct;
                }

                if (compiles.Count > ZhShaderResult.MaxMarks)
                {
                    compiles.Sort(delegate(KeyValuePair<ulong, ulong> x, KeyValuePair<ulong, ulong> y) { return (y.Value - y.Key).CompareTo(x.Value - x.Key); });
                    compiles.RemoveRange(ZhShaderResult.MaxMarks, compiles.Count - ZhShaderResult.MaxMarks);
                }
                compiles.Sort(delegate(KeyValuePair<ulong, ulong> x, KeyValuePair<ulong, ulong> y) { return x.Key.CompareTo(y.Key); });
                res.At = new double[compiles.Count];
                res.Ms = new double[compiles.Count];
                for (int i = 0; i < compiles.Count; i++)
                {
                    res.At[i] = compiles[i].Key > ws ? (compiles[i].Key - ws) / (perMs * 1000.0) : 0.0;
                    res.Ms[i] = (compiles[i].Value - compiles[i].Key) / perMs;
                }
                res.Ok = true;
            }
            catch (Exception ex) { res.Ok = false; res.Error = ex.Message; }
            return res;
        }
    }

    // The video memory that Windows gave a game during a check, and what the game used of it (ZhVramTrace.Read). A MB has
    // 1024 x 1024 bytes.
    public sealed class ZhVramResult
    {
        public bool Ok;
        public string Error = "";
        public bool Dedicated;     // the graphics card that the game uses the most has video memory of its own
        public double BudgetMB;    // what Windows let the game use when it came closest to that
        public double UsageMB;     // what it used then: Windows goes on counting what it moved to the RAM
        public double NeedPct;     // that as a share of the budget
        public double DemotedMB;   // the most that lay in the RAM instead of video memory
        public double MovedMB;     // all that was moved out, or back in
        public double FullSec;     // how long the video memory was full (Card.Full)
        public double ReadSec;     // the trace's file was full early: only this much of the measured time is in it. 0: all of it
        public int Events;
    }

    // Windows' own events about the video memory that each program may use and does use, and what of it was moved to the RAM.
    // They come from the kernel and go into the shader trace's session, so no game is opened or asked for anything.
    public static class ZhVramTrace
    {
        // Microsoft-Windows-DxgKrnl and its keyword References. Never the Performance one: it switches on far more events.
        const string Provider = "{802ec45a-1e99-4b83-9920-87c98277ba9d}";
        const ulong Keyword = 4UL;
        const int Level = 4;
        const int BudgetEvent = 366, UsageEvent = 367, DemotedEvent = 370;
        const int MaxEvents = 2000000;
        const double MB = 1048576.0;
        // Windows begins to move memory out a little before the budget is used up
        const double FullPct = 90.0, FullMB = 64.0;
        // The budget changes whenever another program takes or frees video memory, and memory that gets another priority is there
        // twice for a moment. So the figures to report are the highest that were reached for this long, all together. The report
        // calls the memory full from the same time on (Format-DpcVramLine), so the two always fit each other.
        const double HeldSec = 1.0;
        static readonly byte[] ProviderBytes = new Guid(Provider).ToByteArray();

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
        static extern uint ControlTraceW(ulong session, string name, IntPtr properties, uint code);
        [DllImport("advapi32.dll")]
        static extern uint EnableTraceEx2(ulong session, ref Guid provider, uint code, byte level, ulong anyKeyword, ulong allKeyword, uint timeout, IntPtr parameters);

        // Whether a trace session of this name runs, and its handle
        public static bool SessionRuns(string sessionName)
        {
            ulong session;
            return Query(sessionName, out session) == 0u;
        }

        static uint Query(string sessionName, out ulong session)
        {
            const int Size = 120 + 4096;   // EVENT_TRACE_PROPERTIES (x64) and room for the two names that a query returns
            session = 0UL;
            IntPtr p = Marshal.AllocHGlobal(Size);
            try
            {
                for (int i = 0; i < Size; i += 8) Marshal.WriteInt64(p, i, 0L);
                Marshal.WriteInt32(p, 0, Size);
                Marshal.WriteInt32(p, 112, 120 + 2048);  // LogFileNameOffset
                Marshal.WriteInt32(p, 116, 120);         // LoggerNameOffset
                uint rc = ControlTraceW(0UL, sessionName, p, 0u); // EVENT_TRACE_CONTROL_QUERY
                if (rc == 0u) session = (ulong)Marshal.ReadInt64(p, 8);  // Wnode.HistoricalContext: the session's handle
                return rc;
            }
            finally { Marshal.FreeHGlobal(p); }
        }

        // Adds the three events to a running trace session (logman can't pick single events). They only come when a figure changes. How
        // things stand at the beginning comes from PresentMon, which has to start after this: for the graphics card's times it asks the graphics
        // kernel for everything that exists (EVENT_CONTROL_CODE_CAPTURE_STATE), and every session that listens gets the answer. Never ask for
        // it here as well: each time, a game stands still for about one frame (17 to 23 ms in Avowed, 2027-01-01). 0 or Windows' error.
        public static uint Attach(string sessionName)
        {
            ulong session;
            uint rc = Query(sessionName, out session);
            if (rc != 0u) return rc;
            IntPtr ids = IntPtr.Zero, filter = IntPtr.Zero, with = IntPtr.Zero;
            try
            {
                ids = Marshal.AllocHGlobal(16);
                filter = Marshal.AllocHGlobal(16);
                with = Marshal.AllocHGlobal(48);
                // EVENT_FILTER_EVENT_ID: FilterIn (+0), Count (+2), the ids (+4)
                Marshal.WriteInt64(ids, 0, 0L);
                Marshal.WriteInt64(ids, 8, 0L);
                Marshal.WriteByte(ids, 0, 1);
                Marshal.WriteInt16(ids, 2, 3);
                Marshal.WriteInt16(ids, 4, (short)BudgetEvent);
                Marshal.WriteInt16(ids, 6, (short)UsageEvent);
                Marshal.WriteInt16(ids, 8, (short)DemotedEvent);
                // EVENT_FILTER_DESCRIPTOR: Ptr (+0), Size (+8), Type (+12)
                Marshal.WriteInt64(filter, 0, ids.ToInt64());
                Marshal.WriteInt32(filter, 8, 10);
                Marshal.WriteInt32(filter, 12, unchecked((int)0x80000200u)); // EVENT_FILTER_TYPE_EVENT_ID
                // ENABLE_TRACE_PARAMETERS: Version (+0), EnableFilterDesc (+32), FilterDescCount (+40)
                for (int i = 0; i < 48; i += 8) Marshal.WriteInt64(with, i, 0L);
                Marshal.WriteInt32(with, 0, 2);
                Marshal.WriteInt64(with, 32, filter.ToInt64());
                Marshal.WriteInt32(with, 40, 1);
                Guid g = new Guid(Provider);
                return EnableTraceEx2(session, ref g, 1u, Level, Keyword, 0UL, 0u, with); // EVENT_CONTROL_CODE_ENABLE_PROVIDER
            }
            finally
            {
                if (ids != IntPtr.Zero) Marshal.FreeHGlobal(ids);
                if (filter != IntPtr.Zero) Marshal.FreeHGlobal(filter);
                if (with != IntPtr.Zero) Marshal.FreeHGlobal(with);
            }
        }

        struct Ev
        {
            public ulong Time;
            public int Order;      // in the file, for events with the same time
            public int Id;
            public int Kind;       // budget and usage: 0 for the card's own memory, 1 for the PC's. Moved out: the memory's priority
            public ulong Card;
            public double Now;
            public double Before;
            public bool Switch;    // the game went behind another window, or came back: Windows gave it another importance
        }

        // What one graphics card has for the game, as the events change it
        sealed class Card
        {
            public double Budget = -1.0, Usage = -1.0, Peak, Demoted;
            public bool Own;       // it has memory of its own: only then Windows also gives the game a budget for the PC's
            readonly double[] byPriority = new double[256];

            public double Need { get { return Budget > 0.0 && Usage >= 0.0 ? 100.0 * Usage / Budget : 0.0; } }
            public bool Full { get { return Budget > 0.0 && (Usage > Budget || (Demoted >= FullMB && Need >= FullPct)); } }

            public void Set(Ev e, double mb)
            {
                if (e.Id == BudgetEvent) { if (e.Kind == 0) Budget = mb; else if (mb > 0.0) Own = true; }
                else if (e.Id == UsageEvent) { if (e.Kind == 0) { Usage = mb; Peak = Math.Max(Peak, mb); } }
                else { Demoted += mb - byPriority[e.Kind]; byPriority[e.Kind] = mb; }
            }
        }

        struct Held { public double Need; public double Budget; public double Usage; public double Demoted; public double Sec; }

        // front: the times the game was in front, from and to in turns (ZhFrameResult.Front). Only they count, because Windows
        // gives a game less behind another window. When nobody knows them, all of the measured seconds count.
        public static ZhVramResult Read(string etlPath, long windowStartQpc, long windowEndQpc, int gameProcess, ZhFrameStutter[] stutters, long[] front)
        {
            ZhVramResult res = new ZhVramResult();
            try
            {
                if (gameProcess <= 0 || windowStartQpc <= 0 || windowEndQpc <= windowStartQpc) { res.Error = "No game to look up."; return res; }
                ulong ws = (ulong)windowStartQpc, we = (ulong)windowEndQpc, last = 0;
                List<Ev> all = new List<Ev>();
                using (ZhEtlFile etl = ZhEtlFile.Open(etlPath))
                {
                    if (etl == null) { res.Error = "Trace file could not be opened."; return res; }
                    while (etl.NextBuffer())
                    {
                        byte[] d = etl.Data;
                        while (etl.NextEvent())
                        {
                            if (etl.Group != -1) continue;
                            if (etl.Time > last) last = etl.Time;
                            if (etl.Type != BudgetEvent && etl.Type != UsageEvent && etl.Type != DemotedEvent) continue;
                            int h = etl.Header, a = etl.At;
                            // Another version, data in front of the event's own (0x01), or from a 32-bit PC (0x20): not these fields
                            if (etl.Length < (etl.Type == BudgetEvent ? 35 : 31) || d[h + 42] != 0 || (ZhEtlDpcParser.U16(d, h + 4) & 0x21) != 0) continue;
                            // The game is in the data: some of these events come from Windows' own process
                            if (ZhEtlDpcParser.U32(d, a + 24) != (uint)gameProcess || all.Count >= MaxEvents || !IsProvider(d, h + 24)) continue;
                            Ev e = new Ev();
                            e.Time = etl.Time;
                            e.Order = all.Count;
                            e.Id = etl.Type;
                            e.Now = ZhEtlDpcParser.U64(d, a) / MB;
                            e.Before = ZhEtlDpcParser.U64(d, a + 8) / MB;
                            // Linked cards have one address: the number (+28) tells them apart
                            e.Card = ZhEtlDpcParser.U64(d, a + 16) + ZhEtlDpcParser.U16(d, a + 28);
                            e.Kind = d[a + (etl.Type == BudgetEvent ? 34 : 30)];
                            e.Switch = etl.Type == BudgetEvent && (d[a + 30] != d[a + 31] || d[a + 32] != d[a + 33]);
                            all.Add(e);
                        }
                    }
                    if (!etl.SameClock) { res.Error = "The trace has another clock."; return res; }
                    // Windows ends the session when its file is full: what came later isn't known
                    if (etl.Size > (ZhShaderTrace.MaxFileMB - 1) * MB && last < we)
                    {
                        if (we - last > 2.0 * Stopwatch.Frequency) res.ReadSec = Math.Max(1.0, (last > ws ? last - ws : 0UL) / (double)Stopwatch.Frequency);
                        we = last;
                    }
                }
                all.Sort(delegate(Ev x, Ev y) { int c = x.Time.CompareTo(y.Time); return c != 0 ? c : x.Order.CompareTo(y.Order); });
                res.Events = all.Count;

                Dictionary<ulong, Card> cards = new Dictionary<ulong, Card>();
                foreach (Ev e in all)
                {
                    Card c;
                    if (!cards.TryGetValue(e.Card, out c)) { c = new Card(); cards[e.Card] = c; }
                    c.Set(e, e.Before);
                    c.Set(e, e.Now);
                }
                ulong main = 0;
                Card best = null;
                foreach (KeyValuePair<ulong, Card> kv in cards) { if (best == null || kv.Value.Peak > best.Peak) { best = kv.Value; main = kv.Key; } }
                if (best == null || best.Peak <= 0.0) { res.Error = "Windows reported nothing about the game's video memory."; return res; }
                res.Dedicated = best.Own;
                if (!best.Own) { res.Ok = true; return res; }
                all.RemoveAll(delegate(Ev e) { return e.Card != main; });
                int n = all.Count;

                // The figures before the first event of each kind are the ones that it says were there before
                Card now = new Card();
                for (int k = n - 1; k >= 0; k--) now.Set(all[k], all[k].Before);

                double perSec = Stopwatch.Frequency, frontSec = 0.0;
                double[] moved = Moved(all, perSec), need = new double[n];  // for each event: what it moved, and the need after it
                double first = now.Need;
                bool[] counts = new bool[n];  // in front, in the measured seconds
                List<KeyValuePair<ulong, ulong>> spans = new List<KeyValuePair<ulong, ulong>>();
                for (int k = 0; front != null && k + 1 < front.Length; k += 2)
                {
                    ulong a = Math.Max(ws, (ulong)Math.Max(0L, front[k])), b = Math.Min(we, (ulong)Math.Max(0L, front[k + 1]));
                    if (b > a) spans.Add(new KeyValuePair<ulong, ulong>(a, b));
                }
                if ((front == null || front.Length < 2) && we > ws) spans.Add(new KeyValuePair<ulong, ulong>(ws, we));
                List<Held> held = new List<Held>();
                int i = 0;
                foreach (KeyValuePair<ulong, ulong> s in spans)
                {
                    for (; i < n && all[i].Time <= s.Key; i++) { now.Set(all[i], all[i].Now); need[i] = now.Need; }
                    ulong since = s.Key;
                    for (; i < n && all[i].Time < s.Value; i++)
                    {
                        Note(res, held, now, (all[i].Time - since) / perSec);
                        since = all[i].Time;
                        now.Set(all[i], all[i].Now);
                        need[i] = now.Need;
                        counts[i] = true;
                        res.MovedMB += moved[i];
                    }
                    Note(res, held, now, (s.Value - since) / perSec);
                    frontSec += (s.Value - s.Key) / perSec;
                }
                for (; i < n; i++) { now.Set(all[i], all[i].Now); need[i] = now.Need; }
                if (held.Count == 0) { res.Error = "Windows reported nothing about the game's video memory in the measured seconds."; return res; }
                held.Sort(delegate(Held x, Held y) { return y.Demoted.CompareTo(x.Demoted); });
                res.DemotedMB = Math.Max(0.0, Reached(held).Demoted);
                held.Sort(delegate(Held x, Held y) { return y.Need.CompareTo(x.Need); });
                Held top = Reached(held);
                res.NeedPct = top.Need; res.BudgetMB = top.Budget; res.UsageMB = top.Usage;

                List<ZhFrameStutter> st = new List<ZhFrameStutter>();
                ZhSpans near = new ZhSpans();
                double rest = res.MovedMB;
                foreach (ZhFrameStutter s in stutters ?? new ZhFrameStutter[0])
                {
                    if (s == null || s.StartQpc <= 0 || s.EndQpc <= s.StartQpc) continue;
                    // The graphics card is a frame or two behind the game: what was moved just before the frame counts too
                    ulong from = (ulong)Math.Max(1.0, s.StartQpc - Math.Min(0.05, 0.002 * s.UsualMs) * perSec), to = (ulong)s.EndQpc;
                    int lo = 0, hi = n;
                    while (lo < hi) { int mid = (lo + hi) / 2; if (all[mid].Time < from) lo = mid + 1; else hi = mid; }
                    // A game that went behind another window, or came back, up to a second before: that is why it was moved
                    bool other = false;
                    for (int k = lo - 1; k >= 0 && from - all[k].Time <= (ulong)perSec && !other; k--) other = all[k].Switch;
                    double sum = 0.0, most = lo > 0 ? need[lo - 1] : first;
                    for (int k = lo; k < n && all[k].Time <= to; k++)
                    {
                        sum += moved[k];
                        most = Math.Max(most, need[k]);
                        other |= all[k].Switch;
                        if (counts[k]) { counts[k] = false; rest -= moved[k]; }
                    }
                    s.VramMovedMB = other ? 0.0 : sum;
                    s.VramNeedPct = most;
                    near.Add(from, to);
                    st.Add(s);
                }
                foreach (KeyValuePair<ulong, ulong> s in spans) frontSec -= near.Covered(s.Key, s.Value) / perSec;
                foreach (ZhFrameStutter s in st) s.VramUsualMBs = frontSec > 0.0 ? Math.Max(0.0, rest) / frontSec : 0.0;
                res.Ok = true;
            }
            catch (Exception ex) { res.Ok = false; res.Error = ex.Message; }
            return res;
        }

        static bool IsProvider(byte[] d, int at)
        {
            for (int i = 0; i < 16; i++) { if (d[at + i] != ProviderBytes[i]) return false; }
            return true;
        }

        // A state that lasted: the seconds the memory was full, and the figures that the report picks from
        static void Note(ZhVramResult res, List<Held> held, Card c, double sec)
        {
            if (sec <= 0.0 || c.Budget <= 0.0 || c.Usage < 0.0) return;
            if (c.Full) res.FullSec += sec;
            Held x = new Held();
            x.Need = c.Need; x.Budget = c.Budget; x.Usage = c.Usage; x.Demoted = c.Demoted; x.Sec = sec;
            held.Add(x);
        }

        // Of states with the highest first: the one with which they lasted HeldSec all together
        static Held Reached(List<Held> held)
        {
            double sec = 0.0;
            foreach (Held x in held) { sec += x.Sec; if (sec >= HeldSec) return x; }
            return held[held.Count - 1];
        }

        // How much each event says was moved. More in the RAM: moved out. Less: moved back in, except for what the game freed.
        // Its usage falls then as well, a little earlier.
        static double[] Moved(List<Ev> all, double perSec)
        {
            double[] moved = new double[all.Count];
            List<KeyValuePair<ulong, double>> freed = new List<KeyValuePair<ulong, double>>();
            foreach (Ev e in all) { if (e.Id == UsageEvent && e.Kind == 0 && e.Now < e.Before) freed.Add(new KeyValuePair<ulong, double>(e.Time, e.Before - e.Now)); }
            ulong before = (ulong)(0.1 * perSec), after = (ulong)(0.02 * perSec);
            int next = 0;
            double left = freed.Count > 0 ? freed[0].Value : 0.0;
            for (int i = 0; i < moved.Length; i++)
            {
                if (all[i].Id != DemotedEvent) continue;
                double by = all[i].Now - all[i].Before;
                if (by >= 0.0) { moved[i] = by; continue; }
                by = -by;
                while (next < freed.Count && freed[next].Key <= all[i].Time + after)
                {
                    if (freed[next].Key + before >= all[i].Time)
                    {
                        double t = Math.Min(by, left);
                        by -= t;
                        left -= t;
                        if (left > 0.0) break;
                    }
                    next++;
                    left = next < freed.Count ? freed[next].Value : 0.0;
                }
                moved[i] = by;
            }
            return moved;
        }
    }

    // One stutter: a frame that took more than 2.5 times the running average of the frames up to and with it.
    public sealed class ZhFrameStutter
    {
        public double AtSec;    // where the frame began, in seconds from the start of the measured seconds
        public double FrameMs;
        public double UsualMs;  // the running average at that frame
        public long StartQpc;   // the frame's span as QueryPerformanceCounter values, the kernel trace's clock as well
        public long EndQpc;
        // From the kernel trace (ZhEtlDpcParser.Parse), once Matched: the DPC or ISR that overlaps the frame longest, the
        // core with the most DPC and ISR time inside the frame, and how many DPCs or ISRs that long any span of this
        // length would hold, going by the rest of the check (ByChance).
        public bool Matched;
        public double LongestUs;
        public string LongestKind;
        public string LongestDriver;
        public int LongestCpu;
        public double LongestAtSec;
        public double BusiestMs;
        public int BusiestCpu;
        public string BusiestDriver;
        public double ByChance;
        // From the kernel trace's thread switches (ZhStutterTrace), once Explained: the longest time one of the game's
        // threads ran, and the longest time one was ready but other programs' threads ran on its CPU (KeptBy: the one that
        // did the longest, KeptByMs); the share of all CPUs' time in which threads ran (AllBusyPct), other programs' threads
        // did (OthersPct), and the program with the most of it; the time with a disk read for the game under way and with
        // the game waiting for a page from the disk, each ended inside the frame; and a program that was started then. The
        // Usual ones are the same as a share of the time outside the stutters.
        public bool Explained;
        public double GameBusyMs;
        public double KeptMs;
        public string KeptBy = "";
        public double KeptByMs;
        public double KeptUsualPct;
        public double AllBusyPct;
        public double OthersPct;
        public double OthersUsualPct;
        public double OtherPct;
        public string OtherProgram = "";
        public double ReadMs;
        public double ReadMB;
        public double ReadUsualPct;
        public double FaultMs;
        public double FaultUsualPct;
        public string Started = "";
        // The longest that one of the game's threads waited for an antivirus program's check of a file (ScanBy did it), and for
        // what Windows read from the disk for its cache (ZhStutterTrace.Waited)
        public double ScanMs;
        public string ScanBy = "";
        public double ScanUsualPct;
        public double CacheMs;
        public double CacheUsualPct;
        // From the video memory's events (ZhVramTrace): how much was moved between the graphics card and the RAM just before and
        // inside the frame, the most of its budget that the game used then, and how much was moved per second outside the stutters
        public double VramMovedMB;
        public double VramNeedPct;
        public double VramUsualMBs;
        // From the shader trace (ZhShaderTrace): the compiles that ended inside the frame, and the time they covered
        public int Shaders;
        public double ShaderMs;
        public double ShaderUsualPct;
        // From PresentMon: the longest the graphics card worked on this frame or the ones next to it, and its median. The
        // graphics card is a frame or two behind, so a long one there can show up a little later in the game.
        public double GpuMs;
        public double GpuUsualMs;
    }

    public sealed class ZhFrameResult
    {
        public bool Ok;
        public string Error;
        public string App;
        public int Pid;
        public string Runtime;
        public int Frames;
        public double Seconds;
        public double AvgFps;
        public double Low1Fps;
        public double Low01Fps;
        public double P95Fps;
        public double P1Fps;
        public double P01Fps;
        public double MedianMs;
        public double WorstMs;
        public int StutterCount;
        public double StutterPct;
        public ZhFrameStutter[] Stutters;
        // Presents that come in pairs or more, as frame generation makes them: the FPS figures then use the times the
        // frames reached the screen, and RenderedFps is the rate of the frames the game itself rendered
        public bool FrameGen;
        public double RenderedFps;
        // InFront: only frames drawn while the game was in front were counted. InFrontPct: the share of the measured
        // seconds it was in front, -1 when that wasn't watched.
        public bool InFront;
        public double InFrontPct;
        // Seconds that the game spent in another swap chain, before or after, that couldn't be counted with this one
        public double OtherSec;
        // With InFront: the times the game was in front, from and to in turns (QueryPerformanceCounter values)
        public long[] Front = new long[0];
        // What set the pace, as shares of the counted time (see Limits). GpuBusyPct is -1 without GPU times.
        public double GpuBusyPct;
        public double GpuPct;
        public double GpuMaybePct;
        public double CpuPct;
        public double CapPct;
        public double VsyncPct;
        public double CapFps;
        public double CapFps2; // a second cap in the same recording (a menu's and the game's), 0 without one
        public string Limit;
        public string PresentMode;
        public double PresentModePct;
        public string PresentMode2;
        public double PresentMode2Pct;
        public int SyncInterval;  // -1 when the game's graphics API doesn't report it
        // The refresh rate of the screen the game was on, as Windows counts it (59 for 59.94 Hz); 0 when unknown. Filled in
        // by the check (ZhFrameCapture.GetScreen).
        public int ScreenHz;
        public bool Tearing;
        public double NotShownPct; // frames that never reached the screen, -1 when unknown
        // PC latency: from a click or key press reaching the game to the frame on the screen, as NVIDIA's overlay and
        // CapFrameX show it. The average over the frames that have it, -1 when fewer than 40% do (CapFrameX's rule):
        // only games that send NVIDIA Reflex' markers have it.
        public double PcLatencyMs;
        // There is none because the game marked too few of its frames for a right one (ZhFrameAnalyzer.OldStarts)
        public bool PcLeftOut;
        public ZhFrameGraph Graph;
        public byte[] Csv; // the counted frames as a CSV file for CapFrameX (ZhFrameAnalyzer.Export)
        public ZhFrameDetail Detail; // and for the graph's lanes and the charts
    }

    // One run's frame times for the report's graph. The measured seconds are divided into equal columns. Each one keeps
    // the shortest and the longest frame that was on then, so that no spike gets lost. ToText and FromText are for the
    // file of a saved check.
    public sealed class ZhFrameGraph
    {
        public const int MaxColumns = 1200;
        public const int MaxStutters = 200;
        public double Seconds;
        public double MedianMs;
        public double MaxMs;
        public bool OnScreen;  // the line has the times the frames reached the screen (frame generation), else the presents
        public double[] Low = new double[0];  // ms, 0 where no counted frame was
        public double[] High = new double[0];
        // The stutters, the longest first: when the frame began, how long it took, the running average then, and whether
        // the report matches it with driver work (ZeroHook.ps1 sets that)
        public double[] StutterAt = new double[0];
        public double[] StutterMs = new double[0];
        public double[] StutterUsual = new double[0];
        public bool[] StutterHit = new bool[0];
        public int StutterCount; // all of them, also those over MaxStutters; 0: not known (ToText doesn't write it)
        // What was behind each stutter (ZeroHook.ps1 sets that): a short name for the badge and a sentence, "" without one
        public string[] StutterCause = new string[0];
        public string[] StutterText = new string[0];
        // The kernel trace's DPCs and ISRs over 250 us (ZhEtlParseResult.GraphSpikes)
        public bool HasTrace;
        public ZhDpcSpikeRow[] Spikes = new ZhDpcSpikeRow[0];
        // The shaders that were compiled meanwhile (ZhShaderResult), when that was recorded
        public bool HasShaders;
        public int ShaderCount;
        public double ShaderTotalMs;
        public double[] ShaderAt = new double[0];
        public double[] ShaderMs = new double[0];
        // The other programs' share of all CPUs' time in equal columns, and the program with the most then (its place in
        // OtherNames, -1 for none): ZhActivity. Empty without the thread switches.
        public double[] Others = new double[0];
        public int[] OthersTop = new int[0];
        public string[] OtherNames = new string[0];

        public static int ColumnOf(double share, int columns)
        {
            int c = (int)(share * columns);
            return c < 0 ? 0 : (c >= columns ? columns - 1 : c);
        }

        // The upper edge of the graph and the distance of its lines, in ms. The longest frame fits, unless it took more
        // than 12 times the usual one: a long loading pause would flatten everything else, so it ends at the edge.
        public double[] Axis() { return AxisFor(MaxMs, MedianMs); }

        // The same for a part of the check, with the longest frame there
        public static double[] AxisFor(double longestMs, double medianMs)
        {
            return AxisUpTo(1.06 * Math.Max(Math.Min(longestMs, 12.0 * medianMs), 2.0 * medianMs));
        }

        // An axis with round steps that reaches at least that high
        public static double[] AxisUpTo(double want)
        {
            if (!(want > 0.0)) want = 10.0;
            double step = Math.Ceiling(want / 5.0);
            foreach (double s in new double[] { 1, 2, 5, 10, 20, 25, 50, 100, 200, 500, 1000 }) { if (want / s <= 5.0) { step = s; break; } }
            return new double[] { Math.Ceiling(want / step) * step, step };
        }

        // The shortest and the longest frame between two shares of the time (0 to 1), both 0 where no frame was
        public double[] RangeOf(double from, double to)
        {
            double lo = 0.0, hi = 0.0;
            int n = High.Length;
            if (n > 0) Range(ColumnOf(from, n), Math.Max(ColumnOf(from, n), (int)Math.Ceiling(to * n) - 1), ref lo, ref hi);
            return new double[] { lo, hi };
        }

        void Range(int first, int last, ref double lo, ref double hi)
        {
            for (int c = first; c <= last && c < High.Length; c++)
            {
                if (!(High[c] > 0.0)) continue;
                if (lo == 0.0 || Low[c] < lo) lo = Low[c];
                if (High[c] > hi) hi = High[c];
            }
        }

        // Where the line has its highest point for a stutter: the share of the time, and the ms there
        public double[] PeakOf(int stutter)
        {
            int n = High.Length;
            // With frame generation, the line has the times on the screen, which come a moment after the frame began
            double at = StutterAt[stutter], len = StutterMs[stutter] / 1000.0 + (OnScreen ? 0.06 : 0.0);
            int a = ColumnOf(at / Seconds, n), b = ColumnOf((at + len) / Seconds, n), best = a;
            for (int c = a; c <= b; c++) { if (High[c] > High[best]) best = c; }
            int last = best;
            while (last < b && High[last + 1] == High[best]) last++;
            return new double[] { 0.5 * (best + last + 1) / n, High[best] };
        }

        // Whether a spike ran inside a stutter that the report matches with driver work
        public bool InMatchedStutter(ZhDpcSpikeRow spike)
        {
            for (int i = 0; i < StutterAt.Length; i++)
            {
                if (StutterHit[i] && spike.AtSec <= StutterAt[i] + StutterMs[i] / 1000.0 && spike.AtSec + spike.Us / 1000000.0 >= StutterAt[i]) return true;
            }
            return false;
        }

        // When each spike began and how long it ran, for a lane of the graph (ZhFrameDetail.MarkPath): two rows, the seconds
        // and the ms. matched: those inside a stutter that the report matches with driver work, else the others.
        public double[][] SpikeMarks(bool matched)
        {
            List<double> at = new List<double>(), ms = new List<double>();
            foreach (ZhDpcSpikeRow s in Spikes)
            {
                if (InMatchedStutter(s) != matched) continue;
                at.Add(s.AtSec);
                ms.Add(s.Us / 1000.0);
            }
            return new double[][] { at.ToArray(), ms.ToArray() };
        }

        // Whether a shader's compile ended in the frame that ran then. One that went on after it isn't counted: the frame
        // didn't wait for it (as in ZhShaderTrace, whose counts name a stutter's cause). Kept times are rounded: 1 ms more.
        bool ShaderEndedIn(int i, double from, double to)
        {
            double end = ShaderAt[i] + ShaderMs[i] / 1000.0;
            return end > from && end <= to + 0.001;
        }

        // The same for the compiled shaders: those that ended inside a stutter, else the others
        public double[][] ShaderMarks(bool inStutter)
        {
            List<double> at = new List<double>(), ms = new List<double>();
            for (int i = 0; i < ShaderAt.Length && i < ShaderMs.Length; i++)
            {
                bool hit = false;
                for (int k = 0; !hit && k < StutterAt.Length; k++) hit = ShaderEndedIn(i, StutterAt[k], StutterAt[k] + StutterMs[k] / 1000.0);
                if (hit != inStutter) continue;
                at.Add(ShaderAt[i]);
                ms.Add(ShaderMs[i]);
            }
            return new double[][] { at.ToArray(), ms.ToArray() };
        }

        // The compiled shaders between two moments: how many, and their ms in all
        public double[] ShadersIn(double from, double to)
        {
            double n = 0.0, ms = 0.0;
            for (int i = 0; i < ShaderAt.Length && i < ShaderMs.Length; i++)
            {
                if (ShaderAt[i] >= to || ShaderAt[i] + ShaderMs[i] / 1000.0 <= from) continue;
                n++;
                ms += ShaderMs[i];
            }
            return new double[] { n, ms };
        }

        // How many of them ended in a stutter's frame
        public int ShadersEndedIn(double from, double to)
        {
            int n = 0;
            for (int i = 0; i < ShaderAt.Length && i < ShaderMs.Length; i++) { if (ShaderEndedIn(i, from, to)) n++; }
            return n;
        }

        // The longest driver spike between two moments (its place in Spikes), -1 for none
        public int SpikeIn(double from, double to)
        {
            int best = -1;
            for (int i = 0; i < Spikes.Length; i++)
            {
                if (Spikes[i].AtSec < to && Spikes[i].AtSec + Spikes[i].Us / 1000000.0 > from && (best < 0 || Spikes[i].Us > Spikes[best].Us)) best = i;
            }
            return best;
        }

        // The other programs' highest share of all CPUs' time between two moments, and the program with the most then (its
        // place in OtherNames), -1 for both when that wasn't recorded
        public double[] OthersIn(double from, double to)
        {
            double top = -1.0, who = -1.0;
            if (Others.Length == 0 || !(Seconds > 0.0)) return new double[] { top, who };
            for (int c = ColumnOf(from / Seconds, Others.Length); c <= ColumnOf(to / Seconds, Others.Length); c++)
            {
                if (Others[c] > top) { top = Others[c]; who = c < OthersTop.Length ? OthersTop[c] : -1.0; }
            }
            return new double[] { top, who };
        }

        // The line as a WPF path for a graph of this size; topMs is its upper edge. Every pixel column runs from its
        // shortest to its longest frame, the nearer end first. Nothing is drawn where no frame was.
        public string LinePath(double width, double height, double topMs)
        {
            int cols = High.Length;
            if (cols == 0 || !(width >= 2.0) || !(height >= 2.0) || !(topMs > 0.0)) return "";
            CultureInfo inv = CultureInfo.InvariantCulture;
            int n = Math.Min(cols, (int)width);
            StringBuilder sb = new StringBuilder(n * 24);
            bool open = false;
            double lastY = 0.0;
            for (int i = 0; i < n; i++)
            {
                double lo = 0.0, hi = 0.0;
                Range((int)((long)i * cols / n), (int)((long)(i + 1) * cols / n) - 1, ref lo, ref hi);
                if (!(hi > 0.0)) { open = false; continue; }
                string x = ((i + 0.5) * width / n).ToString("0.#", inv);
                double yLo = height * (1.0 - Math.Min(lo, topMs) / topMs), yHi = height * (1.0 - Math.Min(hi, topMs) / topMs);
                bool lowFirst = !open || Math.Abs(yLo - lastY) <= Math.Abs(yHi - lastY);
                double first = lowFirst ? yLo : yHi, second = lowFirst ? yHi : yLo;
                sb.Append(open ? " L" : " M").Append(x).Append(',').Append(first.ToString("0.#", inv));
                if (Math.Abs(first - second) >= 0.1) sb.Append(" L").Append(x).Append(',').Append(second.ToString("0.#", inv));
                else if (!open) sb.Append(" h0.5");
                open = true;
                lastY = second;
            }
            return sb.ToString();
        }

        // Shortest and longest positive values across Low/High; { 0, 0 } when empty.
        public double[] BoundsRange()
        {
            double lo = 0.0, hi = 0.0;
            Range(0, High.Length - 1, ref lo, ref hi);
            return new double[] { lo, hi };
        }

        // Line or closed filled area mapped linearly onto [minMs, maxMs] (clamped).
        public string LinePathRange(double width, double height, double minMs, double maxMs, bool area)
        {
            int cols = High.Length;
            double ySpan = maxMs - minMs;
            if (cols == 0 || !(width >= 2.0) || !(height >= 2.0) || !(ySpan > 0.0)) return "";
            CultureInfo inv = CultureInfo.InvariantCulture;
            int n = Math.Min(cols, (int)width);
            StringBuilder sb = new StringBuilder(n * 24);
            bool open = false;
            double lastY = 0.0, startX = 0.0, lastX = 0.0;
            string bot = height.ToString("0.#", inv);
            for (int i = 0; i < n; i++)
            {
                double lo = 0.0, hi = 0.0;
                Range((int)((long)i * cols / n), (int)((long)(i + 1) * cols / n) - 1, ref lo, ref hi);
                if (!(hi > 0.0))
                {
                    if (area && open) sb.Append(" L").Append(lastX.ToString("0.#", inv)).Append(',').Append(bot).Append(" L").Append(startX.ToString("0.#", inv)).Append(',').Append(bot).Append(" Z");
                    open = false;
                    continue;
                }
                double xd = (i + 0.5) * width / n;
                string x = xd.ToString("0.#", inv);
                double clo = Math.Max(minMs, Math.Min(maxMs, lo));
                double chi = Math.Max(minMs, Math.Min(maxMs, hi));
                double yLo = height * (1.0 - (clo - minMs) / ySpan);
                double yHi = height * (1.0 - (chi - minMs) / ySpan);
                if (area)
                {
                    double yMid = 0.5 * (yLo + yHi);
                    if (!open) { sb.Append(" M").Append(x).Append(',').Append(bot).Append(" L").Append(x).Append(',').Append(yMid.ToString("0.#", inv)); startX = xd; }
                    else sb.Append(" L").Append(x).Append(',').Append(yMid.ToString("0.#", inv));
                    open = true;
                    lastX = xd;
                    continue;
                }
                bool lowFirst = !open || Math.Abs(yLo - lastY) <= Math.Abs(yHi - lastY);
                double first = lowFirst ? yLo : yHi, second = lowFirst ? yHi : yLo;
                sb.Append(open ? " L" : " M").Append(x).Append(',').Append(first.ToString("0.#", inv));
                if (Math.Abs(first - second) >= 0.1) sb.Append(" L").Append(x).Append(',').Append(second.ToString("0.#", inv));
                else if (!open) sb.Append(" h0.5");
                open = true;
                lastY = second;
            }
            if (area && open) sb.Append(" L").Append(lastX.ToString("0.#", inv)).Append(',').Append(bot).Append(" L").Append(startX.ToString("0.#", inv)).Append(',').Append(bot).Append(" Z");
            return sb.ToString();
        }

        static void Values(StringBuilder sb, double[] v)
        {
            for (int i = 0; i < v.Length; i++)
            {
                if (i > 0) sb.Append(',');
                if (v[i] > 0.0) sb.Append(Math.Max(1L, (long)Math.Round(v[i] * 100.0)).ToString(CultureInfo.InvariantCulture));
            }
            sb.Append('\n');
        }

        public string ToText()
        {
            CultureInfo inv = CultureInfo.InvariantCulture;
            StringBuilder sb = new StringBuilder(32768);
            sb.AppendFormat(inv, "2;{0:0.####};{1:0.###};{2};{3}", Seconds, MedianMs, OnScreen ? 1 : 0, HasTrace ? 1 : 0).Append('\n');
            Values(sb, Low);
            Values(sb, High);
            for (int i = 0; i < StutterAt.Length; i++) sb.AppendFormat(inv, "{0}{1:0.###}:{2:0.##}:{3:0.##}:{4}", i > 0 ? "," : "", StutterAt[i], StutterMs[i], StutterUsual[i], StutterHit[i] ? 1 : 0);
            sb.Append('\n');
            for (int i = 0; i < Spikes.Length; i++) sb.AppendFormat(inv, "{0}{1:0.####}:{2:0.#}:{3}:{4}:{5}", i > 0 ? "," : "", Spikes[i].AtSec, Spikes[i].Us, Spikes[i].Kind, Spikes[i].Cpu, Clean(Spikes[i].Driver));
            // Since format 2: the stutters' causes, the compiled shaders, the other programs' names and their share
            sb.Append('\n');
            for (int i = 0; i < StutterCause.Length && i < StutterAt.Length; i++) sb.Append(i > 0 ? "\t" : "").Append(Plain(StutterCause[i], 40)).Append('|').Append(Plain(i < StutterText.Length ? StutterText[i] : "", 400));
            sb.Append('\n');
            if (HasShaders) sb.AppendFormat(inv, "{0};{1:0.##};", ShaderCount, ShaderTotalMs);
            for (int i = 0; HasShaders && i < ShaderAt.Length; i++) sb.AppendFormat(inv, "{0}{1:0.####}:{2:0.##}", i > 0 ? "," : "", ShaderAt[i], ShaderMs[i]);
            sb.Append('\n');
            for (int i = 0; i < OtherNames.Length; i++) sb.Append(i > 0 ? "\t" : "").Append(Plain(OtherNames[i], 64));
            sb.Append('\n');
            for (int i = 0; i < Others.Length; i++) sb.AppendFormat(inv, "{0}{1:0.#}:{2}", i > 0 ? "," : "", Others[i], OthersTop[i]);
            return sb.ToString();
        }

        // A text for the file: without the characters that divide it
        static string Plain(string text, int most)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char c in text ?? "") { if (sb.Length < most) sb.Append(char.IsControl(c) || c == '|' ? ' ' : c); }
            return sb.ToString().Trim();
        }

        static string Clean(string driver)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char c in driver ?? "") { if (sb.Length < 64 && c < 127 && (char.IsLetterOrDigit(c) || c == '.' || c == '_' || c == '-' || c == ' ')) sb.Append(c); }
            return sb.ToString();
        }

        static double Number(string s, double max)
        {
            double d;
            if (!double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out d) || !(d >= 0.0) || d > max) throw new FormatException();
            return d;
        }

        static double[] Values(string line)
        {
            string[] p = line.Split(',');
            if (p.Length < 2 || p.Length > MaxColumns) throw new FormatException();
            double[] v = new double[p.Length];
            for (int i = 0; i < v.Length; i++) v[i] = p[i].Length == 0 ? 0.0 : Number(p[i], 1e9) / 100.0;
            return v;
        }

        // null when the text isn't a graph: a saved check's file can have been changed by any program
        public static ZhFrameGraph FromText(string text)
        {
            if (text == null || text.Length > 1000000) return null;
            try
            {
                string[] l = text.Split('\n');
                string[] h = l[0].Split(';');
                if (h.Length != 5 || l.Length != (h[0] == "2" ? 9 : 5) || (h[0] != "1" && h[0] != "2")) return null;
                ZhFrameGraph g = new ZhFrameGraph();
                g.Seconds = Number(h[1], 36000.0);
                g.MedianMs = Number(h[2], 1e7);
                g.OnScreen = h[3] == "1";
                g.HasTrace = h[4] == "1";
                g.Low = Values(l[1]);
                g.High = Values(l[2]);
                if (!(g.Seconds > 0.0) || g.Low.Length != g.High.Length) return null;
                foreach (double v in g.High) g.MaxMs = Math.Max(g.MaxMs, v);
                string[] s = l[3].Length == 0 ? new string[0] : l[3].Split(',');
                if (s.Length > MaxStutters) return null;
                g.StutterAt = new double[s.Length];
                g.StutterMs = new double[s.Length];
                g.StutterUsual = new double[s.Length];
                g.StutterHit = new bool[s.Length];
                for (int i = 0; i < s.Length; i++)
                {
                    string[] f = s[i].Split(':');
                    g.StutterAt[i] = g.Time(f[0]);
                    g.StutterMs[i] = Number(f[1], 1e7);
                    g.StutterUsual[i] = Number(f[2], 1e7);
                    g.StutterHit[i] = f[3] == "1";
                }
                string[] d = l[4].Length == 0 ? new string[0] : l[4].Split(',');
                if (d.Length > MaxColumns) return null;
                g.Spikes = new ZhDpcSpikeRow[d.Length];
                for (int i = 0; i < d.Length; i++)
                {
                    string[] f = d[i].Split(':');
                    ZhDpcSpikeRow r = new ZhDpcSpikeRow();
                    r.AtSec = g.Time(f[0]);
                    r.Us = Number(f[1], 1e7);
                    r.Kind = f[2] == "ISR" ? "ISR" : "DPC";
                    r.Cpu = (int)Number(f[3], 4096.0);
                    r.Driver = Clean(f[4]);
                    r.ExclusiveUs = r.Us;
                    r.PreemptedByDriver = "";
                    g.Spikes[i] = r;
                }
                if (h[0] == "2") g.Read2(l);
                return g;
            }
            catch { return null; }
        }

        // A time in the check. Rounded, the last one can be a hair after the end.
        double Time(string s)
        {
            return Math.Min(Seconds, Number(s, Seconds + 0.01));
        }

        void Read2(string[] l)
        {
            string[] c = l[5].Length == 0 ? new string[0] : l[5].Split('\t');
            if (c.Length != 0 && c.Length != StutterAt.Length) throw new FormatException();
            StutterCause = new string[c.Length];
            StutterText = new string[c.Length];
            for (int i = 0; i < c.Length; i++)
            {
                int cut = c[i].IndexOf('|');
                if (cut < 0) throw new FormatException();
                StutterCause[i] = Plain(c[i].Substring(0, cut), 40);
                StutterText[i] = Plain(c[i].Substring(cut + 1), 400);
            }
            if (l[6].Length > 0)
            {
                string[] f = l[6].Split(';');
                string[] m = f[2].Length == 0 ? new string[0] : f[2].Split(',');
                if (f.Length != 3 || m.Length > ZhShaderResult.MaxMarks) throw new FormatException();
                HasShaders = true;
                ShaderCount = (int)Number(f[0], 1e8);
                ShaderTotalMs = Number(f[1], 1e10);
                ShaderAt = new double[m.Length];
                ShaderMs = new double[m.Length];
                for (int i = 0; i < m.Length; i++)
                {
                    string[] v = m[i].Split(':');
                    ShaderAt[i] = Time(v[0]);
                    ShaderMs[i] = Number(v[1], 1e7);
                }
            }
            OtherNames = l[7].Length == 0 ? new string[0] : l[7].Split('\t');
            string[] o = l[8].Length == 0 ? new string[0] : l[8].Split(',');
            if (OtherNames.Length > 100 || o.Length > MaxColumns) throw new FormatException();
            for (int i = 0; i < OtherNames.Length; i++) OtherNames[i] = Plain(OtherNames[i], 64);
            Others = new double[o.Length];
            OthersTop = new int[o.Length];
            for (int i = 0; i < o.Length; i++)
            {
                string[] v = o[i].Split(':');
                Others[i] = Number(v[0], 10000.0);
                OthersTop[i] = v[1] == "-1" ? -1 : (int)Number(v[1], OtherNames.Length - 1);
            }
        }
    }

    // Every counted frame of one run, for the graph's lanes and its zoom, and for the charts. ZhFrameAnalyzer.Detail reads it
    // from the run's CSV file, so a saved check has it as well. All times are in seconds from the measured seconds' start.
    public sealed class ZhFrameDetail
    {
        public double Seconds;
        public bool FrameGen;
        public bool OnScreen;   // the line has the times the frames reached the screen, as in ZhFrameGraph
        public double MedianMs;
        public double MaxMs;
        public double AvgFps;
        public double Low1Fps;
        public double Low01Fps;
        public double P95Fps;
        public double P1Fps;
        public double P01Fps;
        public double RenderedFps;
        // The line, as the FPS figures count it: when each frame began and how long it took
        public double[] LineAt = new double[0];
        public double[] LineMs = new double[0];
        // Display-to-display intervals (MsUntilDisplayed / shown spans), even when Frame Generation is off
        public double[] DispAt = new double[0];
        public double[] DispMs = new double[0];
        public bool HasDisp;
        // The frames the game rendered: when each began, how long it took, how long the CPU and the graphics card worked on
        // it, and its PC latency (0 without one; see SteadyLatency)
        public double[] FrameAt = new double[0];
        public double[] FrameMs = new double[0];
        public double[] CpuMs = new double[0];
        public double[] GpuMs = new double[0];
        public double[] PcMs = new double[0];
        public bool HasGpu;
        public bool HasPc;
        public double PcMedianMs;
        // A frame's way from your click to the screen, on average: until the game hands the frame over, until the graphics
        // card has finished it, and until the screen gets it. All 0 when the game doesn't send the markers for it.
        public double WayGameMs;
        public double WayGpuMs;
        public double WayScreenMs;
        // The same for every game, but without the input's part: from the start of a frame until the game hands it over, until
        // the graphics card has finished it, and until the screen gets it. All 0 with frame generation (a generated frame has
        // no start of its own) and when fewer than 40% of the frames have the times. QueueMs: how long the frames waited for
        // the graphics card after the game had handed them over.
        public double LagGameMs;
        public double LagGpuMs;
        public double LagScreenMs;
        public double QueueMs;

        // --- Where things are ---

        // The first frame of a row of frames that ends after the moment
        static int FirstAt(double[] at, double[] ms, double sec)
        {
            int i = Array.BinarySearch(at, sec);
            if (i < 0) i = Math.Max(0, (~i) - 1);
            while (i > 0 && at[i - 1] + ms[i - 1] / 1000.0 > sec) i--;
            while (i < at.Length && at[i] + ms[i] / 1000.0 <= sec) i++;
            return i;
        }

        static int IndexAt(double[] at, double[] ms, double sec)
        {
            int i = FirstAt(at, ms, sec);
            return i < at.Length && at[i] <= sec ? i : -1;
        }

        // The line's frame and the rendered frame at a moment, -1 for none
        public int LineIndex(double sec) { return IndexAt(LineAt, LineMs, sec); }
        public int FrameIndex(double sec) { return IndexAt(FrameAt, FrameMs, sec); }

        public int LineCount(double from, double to)
        {
            int a = FirstAt(LineAt, LineMs, from), b = FirstAt(LineAt, LineMs, to);
            return Math.Max(0, b - a + (b < LineAt.Length && LineAt[b] < to ? 1 : 0));
        }

        // The longest value of a row of frames between two moments
        static double Highest(double[] at, double[] ms, double[] value, double from, double to)
        {
            double top = 0.0;
            for (int i = FirstAt(at, ms, from); i < at.Length && at[i] < to; i++) { if (value[i] > top) top = value[i]; }
            return top;
        }

        public double LongestLine(double from, double to) { return Highest(LineAt, LineMs, LineMs, from, to); }
        public double LongestCpu(double from, double to) { return Highest(FrameAt, FrameMs, CpuMs, from, to); }
        public double LongestGpu(double from, double to) { return Highest(FrameAt, FrameMs, GpuMs, from, to); }
        public double LongestPc(double from, double to) { return Highest(FrameAt, FrameMs, PcMs, from, to); }

        // The shortest and the longest frame of the line between two moments, both 0 where none was
        public double[] RangeOf(double from, double to) { return RangeSeries(LineAt, LineMs, from, to); }
        public double[] FrameRangeOf(double from, double to) { return RangeSeries(FrameAt, FrameMs, from, to); }
        public double[] DispRangeOf(double from, double to) { return RangeSeries(DispAt, DispMs, from, to); }

        // The share of the time in percent in which each picture stayed on the screen for longer than this. Only from three in a row
        // on: a single stutter isn't a low frame rate. A pause of more than a quarter of a second (loading) counts neither way.
        public double BelowPct(double limitMs)
        {
            double all = 0.0, below = 0.0;
            for (int i = 0; i < DispMs.Length; )
            {
                if (DispMs[i] > 250.0) { i++; continue; }
                int j = i;
                double sum = 0.0;
                while (j < DispMs.Length && DispMs[j] > limitMs && DispMs[j] <= 250.0) sum += DispMs[j++];
                if (j - i >= 3) below += sum;
                if (j == i) sum = DispMs[j++];
                all += sum;
                i = j;
            }
            return all > 0.0 ? 100.0 * below / all : 0.0;
        }

        static double[] RangeSeries(double[] at, double[] ms, double from, double to)
        {
            double lo = 0.0, hi = 0.0;
            for (int i = FirstAt(at, ms, from); i < at.Length && at[i] < to; i++)
            {
                if (lo == 0.0 || ms[i] < lo) lo = ms[i];
                if (ms[i] > hi) hi = ms[i];
            }
            return new double[] { lo, hi };
        }

        void SeriesArrays(string kind, out double[] at, out double[] dur, out double[] val, out bool isFps, out bool useMinMax)
        {
            isFps = false;
            useMinMax = true;
            if (kind == "frame") { at = FrameAt; dur = FrameMs; val = FrameMs; }
            else if (kind == "disp") { at = DispAt; dur = DispMs; val = DispMs; }
            else if (kind == "fps") { at = LineAt; dur = LineMs; val = LineMs; isFps = true; }
            else if (kind == "rendered_fps") { at = FrameAt; dur = FrameMs; val = FrameMs; isFps = true; }
            else if (kind == "cpu") { at = FrameAt; dur = FrameMs; val = CpuMs; useMinMax = false; }
            else if (kind == "gpu") { at = FrameAt; dur = FrameMs; val = GpuMs; useMinMax = false; }
            else if (kind == "pc") { at = FrameAt; dur = FrameMs; val = PcMs; useMinMax = false; }
            else { at = LineAt; dur = LineMs; val = LineMs; }
        }

        // Min and max positive values of a series over [from, to], converting ms -> FPS when isFps.
        // capVal > 0 clamps hi (ms/latency modes only) so loading pauses don't flatten the chart.
        public double[] SeriesBounds(string kind, double from, double to, double capVal)
        {
            double[] at, dur, val;
            bool isFps, useMinMax;
            SeriesArrays(kind, out at, out dur, out val, out isFps, out useMinMax);
            if (at.Length == 0) return new double[] { 0.0, 0.0 };
            double lo = double.MaxValue, hi = 0.0;
            for (int i = FirstAt(at, dur, from); i < at.Length && at[i] < to; i++)
            {
                double v = val[i];
                if (!(v > 0.0)) continue;
                if (isFps) v = Math.Min(2000.0, 1000.0 / v);
                if (v < lo) lo = v;
                if (v > hi) hi = v;
            }
            if (!(hi > 0.0)) return new double[] { 0.0, 0.0 };
            if (!isFps && capVal > 0.0 && hi > capVal) hi = capVal;
            if (lo > hi) lo = hi;
            return new double[] { lo, hi };
        }

        // Quantile and raw bounds { qLo, qHi, rawLo, rawHi } over [from, to) so stray glitches don't flatten compact lanes.
        public double[] SeriesQuantileBounds(string kind, double from, double to, double capVal, double lowQ, double highQ)
        {
            double[] at, dur, val;
            bool isFps, useMinMax;
            SeriesArrays(kind, out at, out dur, out val, out isFps, out useMinMax);
            if (at.Length == 0) return new double[] { 0.0, 0.0, 0.0, 0.0 };
            System.Collections.Generic.List<double> list = new System.Collections.Generic.List<double>();
            for (int i = FirstAt(at, dur, from); i < at.Length && at[i] < to; i++)
            {
                double v = val[i];
                if (!(v > 0.0)) continue;
                if (isFps) v = Math.Min(2000.0, 1000.0 / v);
                else if (capVal > 0.0 && v > capVal) v = capVal;
                list.Add(v);
            }
            int count = list.Count;
            if (count == 0) return new double[] { 0.0, 0.0, 0.0, 0.0 };
            double[] vals = list.ToArray();
            Array.Sort(vals);
            double rawLo = vals[0], rawHi = vals[count - 1];
            if (count < 20) return new double[] { rawLo, rawHi, rawLo, rawHi };
            int iLo = Math.Max(0, Math.Min(count - 1, (int)(lowQ * (count - 1))));
            int iHi = Math.Max(iLo, Math.Min(count - 1, (int)(highQ * (count - 1))));
            return new double[] { vals[iLo], vals[iHi], rawLo, rawHi };
        }

        // Crisp core polyline for Option 2A: smooth column mean under dense jitter, jumping to true peaks/dips on hitches.
        public string SeriesCorePath(string kind, double from, double to, double width, double height, double minVal, double maxVal)
        {
            double[] at, dur, val;
            bool isFps, useMinMax;
            SeriesArrays(kind, out at, out dur, out val, out isFps, out useMinMax);
            int n = (int)width;
            double ySpan = maxVal - minVal;
            if (at.Length == 0 || n < 2 || !(height >= 2.0) || !(ySpan > 0.0) || !(to > from)) return "";
            double[] lo = new double[n], hi = new double[n], sum = new double[n];
            int[] cnt = new int[n];
            bool[] has = new bool[n];
            for (int c = 0; c < n; c++) lo[c] = double.MaxValue;
            double scale = n / (to - from);
            int totalSamples = 0;
            for (int i = FirstAt(at, dur, from); i < at.Length && at[i] < to; i++)
            {
                double v = val[i];
                if (!(v > 0.0)) continue;
                if (isFps) v = Math.Min(2000.0, 1000.0 / v);
                totalSamples++;
                int a = Math.Max(0, (int)((at[i] - from) * scale));
                int b = Math.Min(n - 1, (int)((at[i] + dur[i] / 1000.0 - from) * scale));
                for (int c = a; c <= b; c++)
                {
                    has[c] = true;
                    if (v < lo[c]) lo[c] = v;
                    if (v > hi[c]) hi[c] = v;
                    sum[c] += v;
                    cnt[c]++;
                }
            }
            int popCols = 0;
            for (int c = 0; c < n; c++) { if (has[c]) popCols++; }
            if (popCols == 0) return "";
            double[] colMeans = new double[popCols];
            int mi = 0;
            for (int c = 0; c < n; c++) { if (has[c]) colMeans[mi++] = sum[c] / cnt[c]; }
            Array.Sort(colMeans);
            double refVal = colMeans[popCols / 2];
            if (!(refVal > 0.0)) refVal = isFps ? AvgFps : MedianMs;
            bool dense = (totalSamples > popCols * 1.5);
            StringBuilder sb = new StringBuilder(n * 16);
            bool open = false;
            double lastY = 0.0;
            for (int c = 0; c < n; c++)
            {
                if (!has[c]) { open = false; continue; }
                double xd = (c + 0.5) * width / n;
                string x = N(xd);
                double mean = sum[c] / cnt[c];
                if (dense && useMinMax)
                {
                    bool isPeak, isDip;
                    if (isFps)
                    {
                        isDip = (lo[c] < mean - Math.Max(20.0, 0.25 * refVal) || lo[c] < 0.72 * refVal);
                        isPeak = (hi[c] > mean + Math.Max(25.0, 0.28 * refVal));
                    }
                    else
                    {
                        isPeak = (hi[c] > mean + Math.Max(1.6, 0.22 * refVal) || hi[c] > 1.35 * refVal);
                        isDip = (lo[c] < mean - Math.Max(1.2, 0.20 * refVal));
                    }
                    if (isPeak && isDip)
                    {
                        double yLo = height * (1.0 - (Math.Max(minVal, Math.Min(maxVal, lo[c])) - minVal) / ySpan);
                        double yHi = height * (1.0 - (Math.Max(minVal, Math.Min(maxVal, hi[c])) - minVal) / ySpan);
                        bool lowFirst = !open || Math.Abs(yLo - lastY) <= Math.Abs(yHi - lastY);
                        double first = lowFirst ? yLo : yHi, second = lowFirst ? yHi : yLo;
                        sb.Append(open ? " L" : " M").Append(x).Append(',').Append(N(first));
                        if (Math.Abs(first - second) >= 0.1) sb.Append(" L").Append(x).Append(',').Append(N(second));
                        else if (!open) sb.Append(" h0.5");
                        open = true;
                        lastY = second;
                    }
                    else
                    {
                        double pv = isPeak ? hi[c] : (isDip ? lo[c] : mean);
                        double yVal = height * (1.0 - (Math.Max(minVal, Math.Min(maxVal, pv)) - minVal) / ySpan);
                        sb.Append(open ? " L" : " M").Append(x).Append(',').Append(N(yVal));
                        if (!open) sb.Append(" h0.5");
                        open = true;
                        lastY = yVal;
                    }
                }
                else if (!useMinMax && dense)
                {
                    double pv = (hi[c] > mean + Math.Max(1.5, 0.2 * refVal)) ? hi[c] : mean;
                    double yVal = height * (1.0 - (Math.Max(minVal, Math.Min(maxVal, pv)) - minVal) / ySpan);
                    sb.Append(open ? " L" : " M").Append(x).Append(',').Append(N(yVal));
                    if (!open) sb.Append(" h0.5");
                    open = true;
                    lastY = yVal;
                }
                else if (useMinMax)
                {
                    double yLo = height * (1.0 - (Math.Max(minVal, Math.Min(maxVal, lo[c])) - minVal) / ySpan);
                    double yHi = height * (1.0 - (Math.Max(minVal, Math.Min(maxVal, hi[c])) - minVal) / ySpan);
                    bool lowFirst = !open || Math.Abs(yLo - lastY) <= Math.Abs(yHi - lastY);
                    double first = lowFirst ? yLo : yHi, second = lowFirst ? yHi : yLo;
                    sb.Append(open ? " L" : " M").Append(x).Append(',').Append(N(first));
                    if (Math.Abs(first - second) >= 0.1) sb.Append(" L").Append(x).Append(',').Append(N(second));
                    else if (!open) sb.Append(" h0.5");
                    open = true;
                    lastY = second;
                }
                else
                {
                    double yVal = height * (1.0 - (Math.Max(minVal, Math.Min(maxVal, hi[c])) - minVal) / ySpan);
                    sb.Append(open ? " L" : " M").Append(x).Append(',').Append(N(yVal));
                    if (!open) sb.Append(" h0.5");
                    open = true;
                    lastY = yVal;
                }
            }
            return sb.ToString();
        }

        // Line or closed filled area for a series mapped linearly onto [minVal, maxVal] (clamped).
        public string SeriesPath(string kind, double from, double to, double width, double height, double minVal, double maxVal, bool area)
        {
            double[] at, dur, val;
            bool isFps, useMinMax;
            SeriesArrays(kind, out at, out dur, out val, out isFps, out useMinMax);
            int n = (int)width;
            double ySpan = maxVal - minVal;
            if (at.Length == 0 || n < 2 || !(height >= 2.0) || !(ySpan > 0.0) || !(to > from)) return "";
            double[] lo = new double[n], hi = new double[n], sum = area ? new double[n] : null;
            int[] cnt = area ? new int[n] : null;
            bool[] has = new bool[n];
            for (int c = 0; c < n; c++) lo[c] = double.MaxValue;
            double scale = n / (to - from);
            for (int i = FirstAt(at, dur, from); i < at.Length && at[i] < to; i++)
            {
                double v = val[i];
                if (!(v > 0.0)) continue;
                if (isFps) v = Math.Min(2000.0, 1000.0 / v);
                int a = Math.Max(0, (int)((at[i] - from) * scale));
                int b = Math.Min(n - 1, (int)((at[i] + dur[i] / 1000.0 - from) * scale));
                for (int c = a; c <= b; c++)
                {
                    has[c] = true;
                    if (v < lo[c]) lo[c] = v;
                    if (v > hi[c]) hi[c] = v;
                    if (area) { sum[c] += v; cnt[c]++; }
                }
            }
            StringBuilder sb = new StringBuilder(n * 20);
            bool open = false;
            double lastY = 0.0, startX = 0.0, lastX = 0.0;
            string bot = N(height);
            string before = "";
            for (int c = 0; c < n; c++)
            {
                if (!has[c])
                {
                    if (area && open) sb.Append(" L").Append(N(lastX)).Append(',').Append(bot).Append(" L").Append(N(startX)).Append(',').Append(bot).Append(" Z");
                    open = false;
                    continue;
                }
                double xd = (c + 0.5) * width / n;
                string x = N(xd);
                if (area)
                {
                    double rv = sum[c] / cnt[c];
                    double cv = Math.Max(minVal, Math.Min(maxVal, rv));
                    string y = N(height * (1.0 - (cv - minVal) / ySpan));
                    if (!open) { sb.Append(" M").Append(x).Append(',').Append(bot).Append(" L").Append(x).Append(',').Append(y); startX = xd; }
                    else sb.Append(" L").Append(x).Append(',').Append(y);
                    open = true;
                    lastX = xd;
                }
                else if (useMinMax)
                {
                    double clo = Math.Max(minVal, Math.Min(maxVal, lo[c]));
                    double chi = Math.Max(minVal, Math.Min(maxVal, hi[c]));
                    double yLo = height * (1.0 - (clo - minVal) / ySpan);
                    double yHi = height * (1.0 - (chi - minVal) / ySpan);
                    bool lowFirst = !open || Math.Abs(yLo - lastY) <= Math.Abs(yHi - lastY);
                    double first = lowFirst ? yLo : yHi, second = lowFirst ? yHi : yLo;
                    sb.Append(open ? " L" : " M").Append(x).Append(',').Append(N(first));
                    if (Math.Abs(first - second) >= 0.1) sb.Append(" L").Append(x).Append(',').Append(N(second));
                    else if (!open) sb.Append(" h0.5");
                    open = true;
                    lastY = second;
                }
                else
                {
                    double cv = Math.Max(minVal, Math.Min(maxVal, hi[c]));
                    string y = N(height * (1.0 - (cv - minVal) / ySpan));
                    if (open && y == before && c + 1 < n && has[c + 1])
                    {
                        double nv = Math.Max(minVal, Math.Min(maxVal, hi[c + 1]));
                        if (N(height * (1.0 - (nv - minVal) / ySpan)) == y) continue;
                    }
                    sb.Append(open ? " L" : " M").Append(x).Append(',').Append(y);
                    if (!open) sb.Append(" h0.5");
                    open = true;
                    before = y;
                }
            }
            if (area && open) sb.Append(" L").Append(N(lastX)).Append(',').Append(bot).Append(" L").Append(N(startX)).Append(',').Append(bot).Append(" Z");
            return sb.ToString();
        }

        // The middle one of a frame and the 14 on each side of it
        static double MedianAround(double[] v, int at)
        {
            double[] near = new double[29];
            int n = 0;
            for (int i = Math.Max(0, at - 14); i < v.Length && i <= at + 14; i++) if (v[i] > 0.0) near[n++] = v[i];
            if (n == 0) return 0.0;
            Array.Sort(near, 0, n);
            return near[(n - 1) / 2];
        }

        // Smooth centered moving average (radius 14 frames) with outlier capping so spikes don't pull the baseline.
        // A frame that is long for the whole check but usual among its neighbors is no outlier: play after a fast menu, or
        // the rendered frames with several generated ones between them.
        public string MovingAvgPath(string kind, double from, double to, double width, double height, double minVal, double maxVal)
        {
            double[] at, dur, val;
            bool isFps, useMinMax;
            SeriesArrays(kind, out at, out dur, out val, out isFps, out useMinMax);
            int n = at.Length;
            double ySpan = maxVal - minVal;
            if (n < 3 || !(width >= 2.0) || !(height >= 2.0) || !(ySpan > 0.0) || !(to > from)) return "";
            double msCap = (MedianMs > 0.0) ? (2.0 * MedianMs) : 0.0;
            if (kind == "frame" && FrameGen && msCap > 0.0) msCap = 2.0 * msCap;
            double fpsFloor = (AvgFps > 0.0) ? (0.4 * AvgFps) : 0.0;
            int first = FirstAt(at, dur, from);
            int last = first;
            while (last < n && at[last] < to) last++;
            int count = last - first;
            if (count < 2) return "";
            double[] pref = new double[count + 1];
            int[] pCnt = new int[count + 1];
            for (int i = 0; i < count; i++)
            {
                double v = val[first + i];
                bool ok = v > 0.0;
                if (ok && isFps)
                {
                    v = Math.Min(2000.0, 1000.0 / v);
                    if (fpsFloor > 0.0 && v < fpsFloor && val[first + i] > 2.5 * MedianAround(val, first + i)) ok = false;
                }
                else if (ok && msCap > 0.0 && v > msCap)
                {
                    double mid = MedianAround(val, first + i);
                    v = (mid > 0.85 * msCap) ? Math.Min(v, 2.0 * mid) : msCap;
                }
                pref[i + 1] = pref[i] + (ok ? v : 0.0);
                pCnt[i + 1] = pCnt[i] + (ok ? 1 : 0);
            }
            int buckets = Math.Max(2, Math.Min((int)width, 240));
            double[] bSum = new double[buckets];
            int[] bCnt = new int[buckets];
            // Where the line begins anew: after a stretch without counted frames. In a close look most buckets have no
            // frame's beginning in them, which is no reason to break it.
            bool[] cut = new bool[buckets];
            double scale = buckets / (to - from);
            double hole = Math.Max(0.05, 1.0 / scale);
            const int Rad = 14;
            for (int i = 0; i < count; i++)
            {
                int l = Math.Max(0, i - Rad), r = Math.Min(count, i + Rad + 1);
                int cNum = pCnt[r] - pCnt[l];
                if (cNum == 0) continue;
                double avg = (pref[r] - pref[l]) / cNum;
                int b = Math.Max(0, Math.Min(buckets - 1, (int)((at[first + i] - from) * scale)));
                if (i > 0 && at[first + i] - (at[first + i - 1] + dur[first + i - 1] / 1000.0) > hole) cut[b] = true;
                bSum[b] += avg;
                bCnt[b]++;
            }
            StringBuilder sb = new StringBuilder(buckets * 12);
            bool open = false;
            for (int b = 0; b < buckets; b++)
            {
                if (bCnt[b] == 0) continue;
                if (cut[b]) open = false;
                double mv = Math.Max(minVal, Math.Min(maxVal, bSum[b] / bCnt[b]));
                string x = N((b + 0.5) * width / buckets);
                string y = N(height * (1.0 - (mv - minVal) / ySpan));
                sb.Append(open ? " L" : " M").Append(x).Append(',').Append(y);
                if (!open) sb.Append(" h0.5");
                open = true;
            }
            return sb.ToString();
        }

        // One bar per frame mapped onto [minVal, maxVal].
        public string BarPathRange(double from, double to, double width, double height, double minVal, double maxVal, double late)
        {
            double ySpan = maxVal - minVal;
            if (!(width >= 2.0) || !(height >= 2.0) || !(ySpan > 0.0) || !(to > from)) return "";
            double scale = width / (to - from);
            StringBuilder sb = new StringBuilder(4096);
            for (int i = FirstAt(LineAt, LineMs, from); i < LineAt.Length && LineAt[i] < to; i++)
            {
                if (late > 0.0 ? LineMs[i] <= late : (late < 0.0 && LineMs[i] > -late)) continue;
                double v = Math.Max(minVal, Math.Min(maxVal, LineMs[i]));
                double a = Math.Max(0.0, (LineAt[i] - from) * scale), b = Math.Min(width, (LineAt[i] + LineMs[i] / 1000.0 - from) * scale);
                double gap = b - a > 4.0 ? 1.0 : 0.25 * (b - a);
                Box(sb, a, b - gap, height, height * (v - minVal) / ySpan);
            }
            return sb.ToString();
        }

        // The line's longest frame for a stutter that began then and took so long: when it began, and its ms. With frame
        // generation, the line has the times on the screen, which come a moment after the frame began.
        public double[] PeakOf(double at, double ms)
        {
            double to = at + ms / 1000.0 + (OnScreen ? 0.06 : 0.0);
            int best = -1;
            for (int i = FirstAt(LineAt, LineMs, at); i < LineAt.Length && LineAt[i] < to; i++) { if (best < 0 || LineMs[i] > LineMs[best]) best = i; }
            return best < 0 ? new double[] { at, 0.0 } : new double[] { LineAt[best], LineMs[best] };
        }

        // --- Paths for WPF ---

        static string N(double v) { return v.ToString("0.#", CultureInfo.InvariantCulture); }

        // The line between two moments: every pixel column runs from its shortest to its longest frame, the nearer end
        // first. Nothing is drawn where no frame was.
        public string LinePath(double from, double to, double width, double height, double topMs)
        {
            int n = (int)width;
            if (n < 2 || !(height >= 2.0) || !(topMs > 0.0) || !(to > from)) return "";
            double[] lo = new double[n], hi = new double[n];
            double scale = n / (to - from);
            for (int i = FirstAt(LineAt, LineMs, from); i < LineAt.Length && LineAt[i] < to; i++)
            {
                int a = Math.Max(0, (int)((LineAt[i] - from) * scale)), b = Math.Min(n - 1, (int)((LineAt[i] + LineMs[i] / 1000.0 - from) * scale));
                for (int c = a; c <= b; c++)
                {
                    if (lo[c] == 0.0 || LineMs[i] < lo[c]) lo[c] = LineMs[i];
                    if (LineMs[i] > hi[c]) hi[c] = LineMs[i];
                }
            }
            StringBuilder sb = new StringBuilder(n * 24);
            bool open = false;
            double lastY = 0.0;
            for (int c = 0; c < n; c++)
            {
                if (!(hi[c] > 0.0)) { open = false; continue; }
                string x = N((c + 0.5) * width / n);
                double yLo = height * (1.0 - Math.Min(lo[c], topMs) / topMs), yHi = height * (1.0 - Math.Min(hi[c], topMs) / topMs);
                bool lowFirst = !open || Math.Abs(yLo - lastY) <= Math.Abs(yHi - lastY);
                double first = lowFirst ? yLo : yHi, second = lowFirst ? yHi : yLo;
                sb.Append(open ? " L" : " M").Append(x).Append(',').Append(N(first));
                if (Math.Abs(first - second) >= 0.1) sb.Append(" L").Append(x).Append(',').Append(N(second));
                else if (!open) sb.Append(" h0.5");
                open = true;
                lastY = second;
            }
            return sb.ToString();
        }

        // One bar per frame, for a close look. late: only the frames over this many ms, or with -ms only the others.
        public string BarPath(double from, double to, double width, double height, double topMs, double late)
        {
            if (!(width >= 2.0) || !(height >= 2.0) || !(topMs > 0.0) || !(to > from)) return "";
            double scale = width / (to - from);
            StringBuilder sb = new StringBuilder(4096);
            for (int i = FirstAt(LineAt, LineMs, from); i < LineAt.Length && LineAt[i] < to; i++)
            {
                if (late > 0.0 ? LineMs[i] <= late : (late < 0.0 && LineMs[i] > -late)) continue;
                double a = Math.Max(0.0, (LineAt[i] - from) * scale), b = Math.Min(width, (LineAt[i] + LineMs[i] / 1000.0 - from) * scale);
                double gap = b - a > 4.0 ? 1.0 : 0.25 * (b - a);
                Box(sb, a, b - gap, height, height * Math.Min(LineMs[i], topMs) / topMs);
            }
            return sb.ToString();
        }

        static void Box(StringBuilder sb, double left, double right, double bottom, double high)
        {
            sb.Append(" M").Append(N(left)).Append(',').Append(N(bottom)).Append(" V").Append(N(bottom - high)).Append(" H").Append(N(Math.Max(right, left + 0.3))).Append(" V").Append(N(bottom)).Append(" Z");
        }

        // A value of the rendered frames as a line: in every pixel column, the highest one
        string ValuePath(double[] value, double from, double to, double width, double height, double top)
        {
            int n = (int)width;
            if (n < 2 || !(height >= 2.0) || !(top > 0.0) || !(to > from)) return "";
            double[] hi = new double[n];
            double scale = n / (to - from);
            for (int i = FirstAt(FrameAt, FrameMs, from); i < FrameAt.Length && FrameAt[i] < to; i++)
            {
                int a = Math.Max(0, (int)((FrameAt[i] - from) * scale)), b = Math.Min(n - 1, (int)((FrameAt[i] + FrameMs[i] / 1000.0 - from) * scale));
                for (int c = a; c <= b; c++) { if (value[i] > hi[c]) hi[c] = value[i]; }
            }
            StringBuilder sb = new StringBuilder(n * 12);
            bool open = false;
            string before = "";
            for (int c = 0; c < n; c++)
            {
                if (!(hi[c] > 0.0)) { open = false; continue; }
                string y = N(height * (1.0 - Math.Min(hi[c], top) / top));
                // The points between two of the same height are left out
                if (open && y == before && c + 1 < n && hi[c + 1] > 0.0 && N(height * (1.0 - Math.Min(hi[c + 1], top) / top)) == y) continue;
                sb.Append(open ? " L" : " M").Append(N((c + 0.5) * width / n)).Append(',').Append(y);
                if (!open) sb.Append(" h0.5");
                open = true;
                before = y;
            }
            return sb.ToString();
        }

        public string CpuPath(double from, double to, double width, double height, double top) { return ValuePath(CpuMs, from, to, width, height, top); }
        public string GpuPath(double from, double to, double width, double height, double top) { return ValuePath(GpuMs, from, to, width, height, top); }
        public string PcPath(double from, double to, double width, double height, double top) { return ValuePath(PcMs, from, to, width, height, top); }

        // Events on a lane: one box each, as wide as it lasted (2 pixels at least) and as high as its share of full. Of those
        // that would cover each other, the highest is drawn.
        public static string MarkPath(double[] at, double[] ms, double from, double to, double width, double height, double full)
        {
            return MarkPath(at, ms, from, to, width, height, full, Math.Min(3.0, height));
        }

        public static string MarkPath(double[] at, double[] ms, double from, double to, double width, double height, double full, double minPx)
        {
            int n = (int)(width / 2.0);
            if (at == null || ms == null || n < 2 || !(height >= 2.0) || !(full > 0.0) || !(to > from)) return "";
            double[] hi = new double[n];
            double scale = n / (to - from);
            for (int i = 0; i < at.Length && i < ms.Length; i++)
            {
                double end = at[i] + ms[i] / 1000.0;
                if (end < from || at[i] >= to) continue;
                int a = Math.Max(0, (int)((at[i] - from) * scale)), b = Math.Max(a, Math.Min(n - 1, (int)((end - from) * scale)));
                for (int c = a; c <= b && c < n; c++) { if (ms[i] > hi[c]) hi[c] = ms[i]; }
            }
            return Steps(hi, width, height, full, Math.Min(Math.Max(0.0, minPx), height));
        }

        // Values that fill the whole time in equal columns (ZhActivity.Others), as a filled shape
        public static string ColumnPath(double[] value, double seconds, double from, double to, double width, double height, double full)
        {
            int n = (int)width;
            if (value == null || value.Length == 0 || n < 2 || !(height >= 2.0) || !(full > 0.0) || !(to > from) || !(seconds > 0.0)) return "";
            double[] hi = new double[n];
            for (int c = 0; c < n; c++)
            {
                int a = ZhFrameGraph.ColumnOf((from + (to - from) * c / n) / seconds, value.Length), b = ZhFrameGraph.ColumnOf((from + (to - from) * (c + 0.999) / n) / seconds, value.Length);
                for (int i = a; i <= b; i++) { if (value[i] > hi[c]) hi[c] = value[i]; }
            }
            return Steps(hi, width, height, full, 0.0);
        }

        static string Steps(double[] hi, double width, double height, double full, double least)
        {
            int n = hi.Length;
            StringBuilder sb = new StringBuilder(1024);
            for (int c = 0; c < n; )
            {
                if (!(hi[c] > 0.0)) { c++; continue; }
                int e = c + 1;
                while (e < n && hi[e] == hi[c]) e++;
                Box(sb, c * width / n, e * width / n, height, Math.Max(least, height * Math.Min(1.0, hi[c] / full)));
                c = e;
            }
            return sb.ToString();
        }

        // --- The chart of the time at each frame rate ---

        // The FPS of every quarter of a second, each as {FPS, its share of the time}: the FPS there are the frames that went
        // through it, over its length. A single frame's own rate says little: with frame generation they differ from one
        // frame to the next.
        public double[][] Rates()
        {
            const double Step = 0.25;
            int n = (int)Math.Ceiling(Seconds / Step);
            if (n < 1 || n > 200000) return new double[0][];
            double[] frames = new double[n], time = new double[n];
            double all = 0.0;
            for (int i = 0; i < LineAt.Length; i++)
            {
                double a = LineAt[i], len = LineMs[i] / 1000.0, b = a + len;
                if (!(len > 0.0)) continue;
                for (int c = Math.Max(0, (int)(a / Step)); c < n && c * Step < b; c++)
                {
                    double part = Math.Min(b, (c + 1) * Step) - Math.Max(a, c * Step);
                    if (part <= 0.0) continue;
                    frames[c] += part / len;
                    time[c] += part;
                    all += part;
                }
            }
            List<double[]> res = new List<double[]>();
            for (int c = 0; c < n; c++) { if (time[c] > 0.2 * Step) res.Add(new double[] { frames[c] / time[c], time[c] / all }); }
            return res.ToArray();
        }
    }

    // Runs PresentMon next to the kernel trace and notes which program is in front meanwhile. PresentMon reads Windows'
    // own frame events through a trace session of its own (SessionName); nothing is loaded into the game. It stops on
    // its own after maxSeconds, so a ZeroHook that was killed doesn't leave it recording.
    public static class ZhFrameCapture
    {
        public const string SessionName = "ZeroHook-Frames";

        [DllImport("user32.dll")]
        static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr FindWindowExW(IntPtr parent, IntPtr after, string className, string title);
        [DllImport("user32.dll")]
        static extern uint GetWindowThreadProcessId(IntPtr window, out int processId);
        [DllImport("user32.dll")]
        static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern bool GetMonitorInfoW(IntPtr monitor, ref ScreenInfo info);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern IntPtr OpenProcess(uint access, bool inherit, int processId);
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern bool QueryFullProcessImageNameW(IntPtr process, uint flags, StringBuilder name, ref int size);
        [DllImport("kernel32.dll")]
        static extern bool CloseHandle(IntPtr handle);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct ScreenInfo // MONITORINFOEXW
        {
            public int Size, Left, Top, Right, Bottom, WorkLeft, WorkTop, WorkRight, WorkBottom, Flags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Device;
        }

        static readonly object sync = new object();
        static Process tool;
        static System.Threading.Timer focusTimer;
        static readonly List<long> focusQpc = new List<long>();
        static readonly List<int> focusPid = new List<int>();
        static readonly Dictionary<int, IntPtr> focusWindow = new Dictionary<int, IntPtr>(); // a program's last window in front
        static readonly StringBuilder toolText = new StringBuilder();

        // The CPU time PresentMon took for the last recording, in ms (-1 when unknown)
        public static double ToolCpuMs = -1.0;
        // How many more times Stop asks Windows to end the shader trace: 0 when none runs
        static int shadersOn;
        // Whether the shader trace also records the game's video memory (ZhVramTrace): 0, or Windows' error; -1 without a trace
        public static long VramCode = -1;

        public static bool IsRunning
        {
            get
            {
                lock (sync)
                {
                    try { return tool != null && !tool.HasExited; }
                    catch { return false; }
                }
            }
        }

        // Whether PresentMon has ended because Windows refused its recording ("access denied"). Windows does that to administrators
        // too while some anti-cheats run. Its code 6 stands for every recording that didn't start, so its words decide: they are
        // English on every PC, and they can arrive a moment after its end.
        public static bool Refused
        {
            get
            {
                bool late;
                lock (sync)
                {
                    try
                    {
                        if (tool == null || !tool.HasExited || tool.ExitCode != 6) return false;
                        late = (DateTime.Now - tool.ExitTime).TotalMilliseconds > 500.0;
                    }
                    catch { return false; }
                }
                for (int i = 0; ; i++)
                {
                    lock (toolText) { if (toolText.ToString().IndexOf("access denied", StringComparison.OrdinalIgnoreCase) >= 0) return true; }
                    if (late || i >= 30) return false;
                    Thread.Sleep(10);
                }
            }
        }

        // A program's path, also for one that only lets itself be asked for its name (many anti-cheat protected games).
        public static string GetProgramPath(int processId)
        {
            IntPtr h = OpenProcess(0x1000u, false, processId); // PROCESS_QUERY_LIMITED_INFORMATION
            if (h == IntPtr.Zero) return "";
            try
            {
                StringBuilder sb = new StringBuilder(1024);
                int size = sb.Capacity;
                return QueryFullProcessImageNameW(h, 0u, sb, ref size) ? sb.ToString() : "";
            }
            catch { return ""; }
            finally { CloseHandle(h); }
        }

        static void OnText(object sender, DataReceivedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(e.Data)) return;
            lock (toolText)
            {
                if (toolText.Length < 2000) toolText.Append(e.Data.Trim()).Append(' ');
            }
        }

        static void NoteFocus(object state)
        {
            try
            {
                int pid = 0;
                IntPtr w = GetForegroundWindow();
                if (w != IntPtr.Zero)
                {
                    // A Store app's window belongs to Windows' frame host; the app's own window is inside it
                    IntPtr inner = FindWindowExW(w, IntPtr.Zero, "Windows.UI.Core.CoreWindow", null);
                    GetWindowThreadProcessId(inner != IntPtr.Zero ? inner : w, out pid);
                }
                long now = Stopwatch.GetTimestamp();
                lock (focusQpc)
                {
                    if (focusQpc.Count < 100000) { focusQpc.Add(now); focusPid.Add(pid); }
                    if (pid != 0) focusWindow[pid] = w;
                }
            }
            catch { }
        }

        // Records the frames of the named program files only (PresentMon goes by the name, so a game that restarts is
        // still seen). pcLatency: also listen to the markers of games with NVIDIA Reflex (PresentMon 2.4.0 and later; it
        // costs a game at 240 FPS under 0.1%). "" when PresentMon was started, otherwise why not.
        public static string Start(string toolPath, string csvPath, int maxSeconds, string[] programs, bool pcLatency)
        {
            lock (sync)
            {
                if (tool != null)
                {
                    bool gone;
                    try { gone = tool.HasExited; } catch { gone = true; }
                    if (!gone) return "an earlier recording is still ending";
                    try { tool.Dispose(); } catch { }
                    tool = null;
                }
                if (focusTimer != null) { try { focusTimer.Dispose(); } catch { } focusTimer = null; }
                lock (focusQpc) { focusQpc.Clear(); focusPid.Clear(); focusWindow.Clear(); }
                lock (toolText) { toolText.Length = 0; }
                try
                {
                    StringBuilder only = new StringBuilder();
                    foreach (string name in programs ?? new string[0])
                    {
                        if (string.IsNullOrWhiteSpace(name) || name.IndexOf('"') >= 0) continue;
                        only.Append(" --process_name \"").Append(name).Append('"');
                    }
                    if (only.Length == 0) return "no program to record";
                    ProcessStartInfo si = new ProcessStartInfo();
                    si.FileName = toolPath;
                    si.Arguments = string.Format(CultureInfo.InvariantCulture,
                        "--output_file \"{0}\" --qpc_time --no_console_stats --no_track_input --session_name {1} --stop_existing_session --timed {2} --terminate_after_timed{3}",
                        csvPath, SessionName, Math.Max(5, Math.Min(3600, maxSeconds)), pcLatency ? " --track_pc_latency" : "") + only;
                    si.WorkingDirectory = Environment.SystemDirectory;
                    si.UseShellExecute = false;
                    si.CreateNoWindow = true;
                    si.RedirectStandardOutput = true;
                    si.RedirectStandardError = true;
                    Process p = new Process();
                    p.StartInfo = si;
                    p.OutputDataReceived += OnText;
                    p.ErrorDataReceived += OnText;
                    if (!p.Start()) { p.Dispose(); return "it didn't start"; }
                    tool = p;
                    p.BeginOutputReadLine();
                    p.BeginErrorReadLine();
                    focusTimer = new System.Threading.Timer(NoteFocus, null, 0, 100);
                    return "";
                }
                catch (Exception ex)
                {
                    return ex.Message;
                }
            }
        }

        // Until PresentMon's session runs. Its start holds a game up for about one frame (ZhVramTrace.Attach says why), so a check starts to
        // measure only a while after this. False: PresentMon has ended, or the time is up.
        public static bool WaitForSession(int milliseconds)
        {
            long until = Stopwatch.GetTimestamp() + milliseconds * Stopwatch.Frequency / 1000L;
            while (true)
            {
                if (!IsRunning) return false;
                if (ZhVramTrace.SessionRuns(SessionName)) return true;
                if (Stopwatch.GetTimestamp() >= until) return false;
                Thread.Sleep(15);
            }
        }

        // Right before PresentMon (ZhVramTrace.Attach says why): Windows' own events about the shaders that Direct3D 12 compiles
        // (ZhShaderTrace), in a small trace session of their own, which Stop ends. One that a killed ZeroHook left behind is ended first.
        // False when it didn't start. The events about the video memory go into the same session. Without them (VramCode) the shaders are
        // still recorded.
        public static bool StartShaders(string logmanPath, string etlPath)
        {
            lock (sync)
            {
                VramCode = -1;
                string start = string.Format(CultureInfo.InvariantCulture, "start {0} -p \"{1}\" {2} {3} -ct perf -bs 64 -nb 16 64 -max {5} -o \"{4}\" -ets",
                    ZhShaderTrace.SessionName, ZhShaderTrace.Provider, ZhShaderTrace.Keywords, ZhShaderTrace.Level, etlPath, ZhShaderTrace.MaxFileMB);
                if (Logman(logmanPath, start) != 0)
                {
                    Logman(logmanPath, "stop " + ZhShaderTrace.SessionName + " -ets");
                    if (Logman(logmanPath, start) != 0) return false;
                }
                shadersOn = 2;
                try { VramCode = (long)ZhVramTrace.Attach(ZhShaderTrace.SessionName); } catch { }
                return true;
            }
        }

        // Ends the recording: the trace sessions are stopped with Windows' logman, and PresentMon then writes its last
        // frames and closes. "" when it did, otherwise what went wrong. Does nothing when none runs.
        public static string Stop(string logmanPath)
        {
            Process p;
            bool shaders;
            lock (sync)
            {
                p = tool;
                shaders = shadersOn > 0;
                if (shaders) shadersOn--;
                if (focusTimer != null) { try { focusTimer.Dispose(); } catch { } focusTimer = null; }
            }
            if (shaders && Logman(logmanPath, "stop " + ZhShaderTrace.SessionName + " -ets") == 0) { lock (sync) { shadersOn = 0; } }
            ToolCpuMs = -1.0;
            if (p == null) return "";
            string problem = "";
            try
            {
                if (!p.HasExited)
                {
                    Logman(logmanPath, "stop " + SessionName + " -ets");
                    if (!p.WaitForExit(6000))
                    {
                        problem = "it didn't end by itself";
                        try { p.Kill(); p.WaitForExit(3000); } catch { }
                        Logman(logmanPath, "stop " + SessionName + " -ets");
                    }
                }
                if (problem.Length == 0)
                {
                    int code = p.ExitCode;
                    if (code != 0)
                    {
                        string said;
                        lock (toolText) { said = toolText.ToString().Replace("Started recording.", "").Trim(); }
                        problem = said.Length > 0 ? said : "it ended with code " + code.ToString(CultureInfo.InvariantCulture);
                    }
                }
            }
            catch (Exception ex) { problem = ex.Message; }
            finally
            {
                try { ToolCpuMs = p.TotalProcessorTime.TotalMilliseconds; } catch { }
                lock (sync) { if (tool == p) tool = null; }
                try { p.Dispose(); } catch { }
            }
            return problem;
        }

        // Its exit code, -1 when it couldn't run
        static int Logman(string logmanPath, string arguments)
        {
            try
            {
                ProcessStartInfo si = new ProcessStartInfo();
                si.FileName = logmanPath;
                si.Arguments = arguments;
                si.UseShellExecute = false;
                si.CreateNoWindow = true;
                using (Process l = Process.Start(si))
                {
                    if (l == null) return -1;
                    if (l.WaitForExit(8000)) return l.ExitCode;
                    try { l.Kill(); } catch { }
                }
            }
            catch { }
            return -1;
        }

        // Windows' name of the screen that a recorded program's window is on ("\\.\DISPLAY1"), from its window that was
        // in front last; "" when none was, or when it has closed
        public static string GetScreen(string program)
        {
            List<KeyValuePair<int, IntPtr>> seen;
            lock (focusQpc) { seen = new List<KeyValuePair<int, IntPtr>>(focusWindow); }
            foreach (KeyValuePair<int, IntPtr> kv in seen)
            {
                string path = GetProgramPath(kv.Key);
                if (!string.Equals(path.Substring(path.LastIndexOf('\\') + 1), program, StringComparison.OrdinalIgnoreCase)) continue;
                IntPtr screen = MonitorFromWindow(kv.Value, 0u); // MONITOR_DEFAULTTONULL
                ScreenInfo info = new ScreenInfo();
                info.Size = Marshal.SizeOf(typeof(ScreenInfo));
                if (screen != IntPtr.Zero && GetMonitorInfoW(screen, ref info)) return info.Device ?? "";
            }
            return "";
        }

        public static long[] FocusTimes() { lock (focusQpc) { return focusQpc.ToArray(); } }
        public static int[] FocusPrograms() { lock (focusQpc) { return focusPid.ToArray(); } }
    }

    // A recording that somebody made with another program or on another PC (ZhRecordingFile.Open)
    public sealed class ZhOpenedFile
    {
        public string Error = "";    // why it can't be opened, "" when it can
        public string Kind = "";     // "ZeroHook", "CapFrameX", "FrameView" or "PresentMon"
        // What the file says about itself, "" without it: plain text of one line, at most 100 characters
        public string Name = "";     // the file's own name
        public string Game = "";
        public string Program = "";
        public string Recorded = ""; // yyyy-MM-dd HH:mm:ss, or only the date
        public string Processor = "";
        public string Gpu = "";
        public string Driver = "";
        public string By = "";       // the program that recorded it, with its version
        public int Programs;         // how many programs it has frames of, without Windows' own desktop
        public int Starts;           // how many times the game was started in it (each start has frames of its own)
        public int Frames;           // in all its runs together
        public int LeftOut;          // runs that can't be judged
        public bool KnowsTearing;    // it says whether tearing was allowed
        public ZhFrameResult[] Results = new ZhFrameResult[0]; // its other runs, without their frames as a file (Csv)
        internal bool Hags = true;   // Hardware-accelerated GPU scheduling (see ZhFrameAnalyzer.Limits); on when the file doesn't say it
    }

    // Opens recordings from strangers: ZeroHook's export, CapFrameX's captures (JSON) and CSV files, PresentMon's and
    // FrameView's CSV files. Nothing in them is trusted: no text out of a file is used as a path or reaches the analyzer,
    // every number is checked, and size, lines, columns, texts, nesting, runs and times have limits.
    public static class ZhRecordingFile
    {
        const long MaxBytes = 100L * 1024 * 1024;
        const int MaxFrames = 500000, MaxRuns = 20, MaxLine = 8192, MaxCols = 512, MaxText = 100, MaxDepth = 12, MaxHead = 200, MaxPrograms = 256, MaxChains = 64, MaxBreaks = 500;
        const double MaxFrameMs = 60000.0, MaxTotalMs = 1.08e7, Lead = 5000.0;
        const string NotOne = "It isn't a recording that ZeroHook knows: an export from ZeroHook, a capture from CapFrameX, or a CSV file from PresentMon or FrameView.";
        const string Broken = "The file ends too early or is damaged.", Gone = "The file isn't there any more.", TooBig = "It is larger than 100 MB.", TooMany = "It has more than 500,000 frames.";
        const string TooFew = "It has too few frames to judge.", TooShort = "It is shorter than a second, too short to judge.", BadTimes = "The times in the file don't fit together.", TooLong = "It is longer than three hours.";
        const string OtherPc = "It's on another PC or a network drive. Copy it to this PC first.", NoDisk = "It isn't a file on a disk of this PC.", Behind = "It's behind a link. Choose it in the folder where it really is.";

        sealed class Refused : Exception { public Refused(string why) : base(why) { } }

        // What is kept of a frame. The times are in steps of 0.0001 ms, as the files have them, -1 for none.
        struct Row
        {
            public double At;   // when the game presented it, in ms: by the file's clock (NaN without one), after Place in its run
            public int Ms;      // since the present before
            public int Shown, Done, Sim, Pc, Cpu, Wait, GpuLate, Gpu;
            public short Sync;
            public byte Mode;
            public bool Tear;
            public bool New;    // the frame before it is missing (Place)
        }

        // One swap chain of a program. Begun and Before: see FromCsv
        sealed class Chain { public readonly List<Row> Rows = new List<Row>(); public double Begun, Before = double.NaN; }

        // A program that ran: a second start of it is another one
        sealed class App { public string Name; public int Count; public double Time; public readonly Dictionary<string, Chain> Chains = new Dictionary<string, Chain>(StringComparer.Ordinal); }

        // behindLink: the app's own rule for links (SecNative.HasUnsafeReparsePointInChain). What OneDrive marks as its own passes it.
        public static ZhOpenedFile Open(string path, Func<string, bool> behindLink)
        {
            ZhOpenedFile res = new ZhOpenedFile();
            try
            {
                path = "" + path;
                res.Name = Plain(path.Substring(path.LastIndexOfAny(new char[] { '\\', '/' }) + 1));
                path = Local(path, behindLink);
                string why = "";
                List<List<Chain>> runs;
                // Shared for reading only: while another program still writes it, this fails. FileStream asks Windows about what it
                // has opened, and refuses it when that isn't a file on a disk (NotSupportedException).
                using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, FileOptions.SequentialScan))
                {
                    if (fs.Length > MaxBytes) throw new Refused(TooBig);
                    Chars rd = new Chars(fs);
                    while (rd.Peek() >= 0 && rd.Peek() <= ' ') rd.Read();
                    if (rd.Peek() < 0) throw new Refused("The file is empty.");
                    runs = rd.Peek() == '{' ? FromJson(rd, res) : FromCsv(rd, res);
                }
                if (res.Program.Length == 0) res.Program = AppName(res.Game);
                if (res.Program.Length == 0) { res.Program = "game.exe"; res.Game = "A game"; }
                double room = MaxTotalMs;
                List<ZhFrameResult> good = new List<ZhFrameResult>();
                for (int i = 0; i < runs.Count; i++)
                {
                    string no;
                    ZhFrameResult r = Judge(runs[i], res, ref room, out no);
                    runs[i] = null;
                    if (r != null) { good.Add(r); res.Frames += r.Frames; } else if (why.Length == 0) why = no;
                }
                if (good.Count == 0) throw new Refused(why.Length > 0 ? why : TooFew);
                res.LeftOut = runs.Count - good.Count;
                res.Results = good.ToArray();
            }
            catch (Refused ex) { res.Error = ex.Message; }
            catch (FileNotFoundException) { res.Error = Gone; }
            catch (DirectoryNotFoundException) { res.Error = Gone; }
            catch (UnauthorizedAccessException) { res.Error = "Windows doesn't let ZeroHook read it."; }
            catch (IOException ex)
            {
                int code = ex.HResult & 0xFFFF;
                res.Error = code == 32 || code == 33 ? "Another program is still using it. Close that program or wait until it has finished."
                    : "Windows couldn't read it (error " + code.ToString(CultureInfo.InvariantCulture) + ").";
            }
            catch (NotSupportedException) { res.Error = NoDisk; }
            catch (OutOfMemoryException) { res.Error = "There isn't enough free memory for it."; }
            catch (Exception) { res.Error = Broken; }
            return res;
        }

        // The full path of a file on a disk of this PC that isn't behind a link. All else is refused before anything looks at it:
        // ZeroHook runs as administrator, and one look at a path on another PC sends that account's sign-in there.
        static string Local(string path, Func<string, bool> behindLink)
        {
            string why = Elsewhere(path, KindOf(path)), full = "";
            if (why.Length > 0) throw new Refused(why);
            try { full = Path.GetFullPath(path); }
            catch (ArgumentException) { }     // signs that no file's name can have
            catch (NotSupportedException) { } // a second colon
            // A device has a name in every folder, too ("NUL")
            if (full.Length == 0 || full.StartsWith("\\\\", StringComparison.Ordinal)) throw new Refused(NoDisk);
            if (behindLink(full)) throw new Refused(Behind);
            return full;
        }

        // Why a path isn't looked at, "" when it may be. kind: of its drive
        static string Elsewhere(string path, DriveType kind)
        {
            string p = path.Replace('/', '\\');
            if (p.StartsWith("\\\\", StringComparison.Ordinal))
            {
                // \\server\ and \\?\UNC\server\ lead to another PC, \\.\ and \\?\ alone to devices and pipes
                bool device = p.Length > 3 && (p[2] == '.' || p[2] == '?') && p[3] == '\\';
                return device && !p.Substring(4).StartsWith("UNC\\", StringComparison.OrdinalIgnoreCase) ? NoDisk : OtherPc;
            }
            if (p.Length < 4 || p[1] != ':' || p[2] != '\\') return NoDisk;
            return kind == DriveType.Network ? OtherPc : "";
        }

        // Windows knows it without asking a network drive's PC
        static DriveType KindOf(string path)
        {
            try { return new DriveInfo(path.Substring(0, Math.Min(1, path.Length))).DriveType; }
            catch (ArgumentException) { return DriveType.Unknown; }
        }

        // --- Texts and numbers ---

        // The file's characters, never more than the largest size allows
        sealed class Chars
        {
            readonly Stream from;
            readonly StreamReader rd;
            readonly char[] buf = new char[32768];
            int at, len;
            public Chars(Stream s) { from = s; rd = new StreamReader(s, Encoding.UTF8, true, 65536); }
            public int Peek()
            {
                if (at < len) return buf[at];
                at = 0;
                len = rd.Read(buf, 0, buf.Length);
                if (from.Position > MaxBytes) throw new Refused(TooBig);
                return len > 0 ? buf[0] : -1;
            }
            public int Read() { int c = Peek(); if (c >= 0) at++; return c; }
        }

        // One plain line of at most 100 characters: without control and direction characters, and without the signs that
        // separate the parts of a report's line or mean a place in a format text
        static string Plain(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            StringBuilder o = new StringBuilder();
            bool gap = false;
            int marks = 0;
            for (int i = 0; i < s.Length && o.Length < MaxText - 2; i++)
            {
                char c = s[i];
                bool two = char.IsHighSurrogate(c) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1]);
                UnicodeCategory k = CharUnicodeInfo.GetUnicodeCategory(s, i);
                if (char.IsWhiteSpace(c) || char.IsControl(c)) { gap = o.Length > 0; continue; }
                if (k == UnicodeCategory.Format || k == UnicodeCategory.PrivateUse || k == UnicodeCategory.OtherNotAssigned || k == UnicodeCategory.Surrogate) { if (two) i++; continue; }
                marks = k == UnicodeCategory.NonSpacingMark || k == UnicodeCategory.EnclosingMark ? marks + 1 : 0;
                if (marks > 3) { if (two) i++; continue; }
                if (gap) { o.Append(' '); gap = false; }
                o.Append(c == '{' ? '(' : c == '}' ? ')' : c == '|' ? '/' : c);
                if (two) o.Append(s[++i]);
            }
            return o.ToString();
        }

        // A program's file name, without a folder and without what no file name can have
        static string AppName(string s)
        {
            string p = Plain(s);
            p = p.Substring(p.LastIndexOfAny(new char[] { '\\', '/', ':' }) + 1);
            foreach (char bad in "<>\"?*") p = p.Replace(bad.ToString(), "");
            p = p.Trim(' ', '.');
            return p.Length == 0 || p.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? p : p + ".exe";
        }

        static double Num(string s)
        {
            double d;
            return s != null && double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out d) && !double.IsInfinity(d) ? d : double.NaN;
        }

        static bool Yes(string s) { return s != null && (s.Trim() == "1" || s.Trim().Equals("true", StringComparison.OrdinalIgnoreCase)); }

        // A time in steps of 0.0001 ms, -1 for what can't be one
        static int Steps(double ms) { return ms >= 0.0 && ms <= MaxFrameMs ? (int)Math.Round(ms * 10000.0) : -1; }

        // The file's own time in ms, NaN for what can't be one
        static double Clock(double ms) { return Math.Abs(ms) < 1e12 ? ms : double.NaN; }

        // CapFrameX writes the time of its captures in UTC, the others the clock of their PC
        static string When(string date, string time)
        {
            DateTimeOffset o;
            string t = (Plain(date) + " " + Plain(time)).Trim();
            if (t.Length < 8 || !DateTimeOffset.TryParse(t, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out o) || o.Year < 2015 || o.Year > 2100) return "";
            return o.LocalDateTime.ToString(t.IndexOf(':') > 0 ? "yyyy-MM-dd HH:mm:ss" : "yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        // CapFrameX numbers PresentMon's names in this order
        static readonly string[] Modes = new string[] { "Unknown", "Hardware: Legacy Flip", "Hardware: Legacy Copy to front buffer", "Hardware: Independent Flip", "Composed: Flip",
            "Composed: Copy with GPU GDI", "Composed: Copy with CPU GDI", "Composed: Composition Atlas", "Hardware Composed: Independent Flip" };

        static byte ModeOf(string s)
        {
            for (int i = 1; s != null && i < Modes.Length; i++) { if (Modes[i].Equals(s.Trim(), StringComparison.OrdinalIgnoreCase)) return (byte)i; }
            return 0;
        }

        // --- The frames in PresentMon's columns ---

        // The figures of one run: its swap chains are put in one order of time and go through ZhFrameAnalyzer, like a check's.
        // room: how much of the three hours the runs before it have left. The search for FPS caps compares every second of a run
        // with every other one, so a file of many long runs would take minutes.
        static ZhFrameResult Judge(List<Chain> chains, ZhOpenedFile file, ref double room, out string why)
        {
            int count = 0, slow = 0;
            double sum = 0.0, end = 0.0, zero = 0.0;
            bool real = true;
            foreach (Chain c in chains)
            {
                if (c.Rows.Count == 0) continue;
                real &= Place(c.Rows, end, ref slow);
                double first = c.Rows[0].At - c.Rows[0].Ms / 10000.0;
                zero = count == 0 ? first : Math.Min(zero, first);
                end = count == 0 ? c.Rows[c.Rows.Count - 1].At : Math.Max(end, c.Rows[c.Rows.Count - 1].At);
                count += c.Rows.Count;
                foreach (Row r in c.Rows) sum += r.Ms / 10000.0;
            }
            // Much longer than its frames take: there is a jump in the times
            why = count < 30 ? TooFew : sum < 1000.0 ? TooShort : (end - zero > MaxTotalMs && sum < 0.5 * (end - zero)) || slow > MaxBreaks ? BadTimes : "";
            if (why.Length > 0) return null;
            room -= end - zero;
            if (room < 0.0) throw new Refused(TooLong);
            // The times in ZeroHook's export count from the beginning of its measurement
            long from = 0, to = 0;
            if (file.Kind == "ZeroHook" && real && zero > -1.0 && end <= MaxTotalMs)
            {
                from = Ticks(Math.Min(0.0, zero));
                to = Ticks(end);
                zero = 0.0;
            }
            ZhFrameResult res = ZhFrameAnalyzer.AnalyzeOpened(Lines(chains, zero), from, to, file.Hags);
            if (!res.Ok) { why = res.Error.StartsWith("PresentMon saw", StringComparison.Ordinal) ? TooFew : Broken; return null; }
            res.App = file.Program;
            res.Csv = null;
            return res;
        }

        // Five seconds are added, so that no time is 0
        static long Ticks(double ms) { return (long)Math.Round((ms + Lead) * (Stopwatch.Frequency / 1000.0)); }

        // The file's time is the moment of the Present call when it moves by the frame time from row to row (True), but for a
        // few rows. CapFrameX keeps another moment there: then the frame times are added up, from the chain's first moment on.
        // A frame whose row before is missing (an export has no seconds in which the game wasn't in front) is marked New, and
        // so is one whose time runs back: that one goes right behind the one before it. end: where a chain without times
        // begins. slow: counts the steps of a second and more, which take the analyzer longest.
        static bool Place(List<Row> l, double end, ref int slow)
        {
            int timed = 0, fits = 0;
            double at = end, sum = 0.0, shift = 0.0;
            bool known = false;
            for (int i = 0; i < l.Count; i++)
            {
                double ms = l[i].Ms / 10000.0;
                sum += ms;
                if (!known && !double.IsNaN(l[i].At)) { known = true; at = l[i].At - sum; }
                if (i == 0 || double.IsNaN(l[i].At - l[i - 1].At)) continue;
                timed++;
                if (Math.Abs(l[i].At - l[i - 1].At - ms) < 0.02) fits++;
            }
            bool real = timed > 0 && fits >= 0.9 * timed && timed - fits <= MaxBreaks;
            for (int i = 0; i < l.Count; i++)
            {
                Row r = l[i];
                double ms = r.Ms / 10000.0, p = at + ms;
                r.New = i == 0;
                if (real && !double.IsNaN(r.At))
                {
                    p = r.At + shift;
                    double gap = p - ms - at;
                    if (i > 0 && gap < -0.02) { shift += 1.0 - gap; p += 1.0 - gap; gap = 1.0; }
                    r.New |= Math.Abs(gap) > 0.02;
                }
                if (p - at > 999.0) slow++;
                r.At = p;
                at = p;
                l[i] = r;
            }
            return real;
        }

        const string Head = "Application,ProcessID,SwapChainAddress,PresentRuntime,SyncInterval,PresentFlags,AllowsTearing,PresentMode,TimeInQPC,Stretch,MsBetweenPresents,MsUntilDisplayed,MsRenderPresentLatency,MsBetweenSimulationStart,MsPCLatency,MsCPUBusy,MsCPUWait,MsGPULatency,MsGPUBusy";

        // The lines of the CSV file that the analyzer reads, in the order of their times. A frame marked New gets the present
        // before it as a row of its own, and both a new number (Stretch): so nothing counts between it and the row above.
        static IEnumerable<string> Lines(List<Chain> chains, double zero)
        {
            int stretch = 0;
            int[] next = new int[chains.Count], part = new int[chains.Count];
            Row none = new Row();
            none.Shown = none.Done = none.Sim = none.Pc = none.Cpu = none.Wait = none.GpuLate = none.Gpu = none.Ms = -1;
            StringBuilder o = new StringBuilder(512);
            yield return Head;
            while (true)
            {
                int c = -1;
                for (int i = 0; i < next.Length; i++) { if (next[i] < chains[i].Rows.Count && (c < 0 || chains[i].Rows[next[i]].At < chains[c].Rows[next[c]].At)) c = i; }
                if (c < 0) yield break;
                Row r = chains[c].Rows[next[c]++];
                if (r.New) { part[c] = ++stretch; yield return Line(o, c, part[c], Ticks(r.At - r.Ms / 10000.0 - zero), none); }
                yield return Line(o, c, part[c], Ticks(r.At - zero), r);
            }
        }

        static string Line(StringBuilder o, int chain, int part, long at, Row r)
        {
            CultureInfo inv = CultureInfo.InvariantCulture;
            o.Length = 0;
            o.Append("game.exe,1,").Append((chain + 1).ToString(inv)).Append(",,").Append(r.Sync < 0 ? "NA" : r.Sync.ToString(inv)).Append(",0,").Append(r.Tear ? "1," : "0,")
                .Append(Modes[r.Mode]).Append(',').Append(at.ToString(inv)).Append(',').Append(part.ToString(inv));
            Put(o, r.Ms, false); Put(o, r.Shown, false); Put(o, r.Done, false); Put(o, r.Sim, false); Put(o, r.Pc, false); Put(o, r.Cpu, false); Put(o, r.Wait, true); Put(o, r.GpuLate, false); Put(o, r.Gpu, false);
            return o.ToString();
        }

        static void Put(StringBuilder o, int steps, bool zeroToo)
        {
            o.Append(',');
            if (steps < 0 || (steps == 0 && !zeroToo)) { o.Append("NA"); return; }
            o.Append((steps / 10000).ToString(CultureInfo.InvariantCulture)).Append('.');
            for (int d = 1000; d > 0; d /= 10) o.Append((char)('0' + steps / d % 10));
        }

        // --- CSV ---

        // A line, null at the end. cut: it was longer than 8,192 characters, and only the first ones are there
        static string ReadLine(Chars rd, StringBuilder o, out bool cut)
        {
            o.Length = 0;
            cut = false;
            int c = rd.Read();
            if (c < 0) return null;
            for (; c >= 0 && c != '\n'; c = rd.Read())
            {
                if (c == '\r') continue;
                if (o.Length < MaxLine) o.Append((char)c); else cut = true;
            }
            return o.ToString();
        }

        // Where a line's cells begin and end, and how many it has; -1 for too many. OCAT puts texts with commas in quotes.
        static int Cells(string line, int[] from, int[] to)
        {
            for (int n = 0, i = 0; ; i++)
            {
                if (n >= MaxCols) return -1;
                if (i < line.Length && line[i] == '"')
                {
                    int end = line.IndexOf('"', i + 1);
                    if (end < 0) end = line.Length;
                    from[n] = i + 1;
                    to[n++] = end;
                    i = line.IndexOf(',', end);
                }
                else
                {
                    from[n] = i;
                    i = line.IndexOf(',', i);
                    to[n++] = i < 0 ? line.Length : i;
                }
                if (i < 0) return n;
            }
        }

        static int Col(Dictionary<string, int> map, params string[] names)
        {
            int i;
            foreach (string n in names) { if (map.TryGetValue(n, out i)) return i; }
            return -1;
        }

        static List<List<Chain>> FromCsv(Chars rd, ZhOpenedFile res)
        {
            StringBuilder buf = new StringBuilder();
            Dictionary<string, string> info = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            bool cut;
            string line = ReadLine(rd, buf, out cut);
            for (int n = 0; line != null && (line.StartsWith("//", StringComparison.Ordinal) || line.Trim(' ', ',').Length == 0); n++)
            {
                if (n > MaxHead) throw new Refused(NotOne);
                int eq = line.IndexOf('=');
                if (eq > 2 && eq < 60) info[line.Substring(2, eq - 2).Trim()] = line.Substring(eq + 1).TrimEnd(',', ' ');
                line = ReadLine(rd, buf, out cut);
            }
            if (line == null || cut) throw new Refused(NotOne);
            int[] from = new int[MaxCols], to = new int[MaxCols];
            int cols = Cells(line, from, to);
            Dictionary<string, int> map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < cols; i++) { string n = line.Substring(from[i], to[i] - from[i]).Trim(); if (n.Length > 0 && !map.ContainsKey(n)) map[n] = i; }
            int cApp = Col(map, "Application"), cSwap = Col(map, "SwapChainAddress"), cMs = Col(map, "MsBetweenPresents"), cFrame = Col(map, "FrameTime"), cBusy = Col(map, "MsCPUBusy", "CPUBusy");
            // Without the time between two presents (PresentMon 2.0 to 2.3): from the frames' beginning and the CPU's work on them.
            // 2.0 has no FrameTime either: it is the CPU's work and its waiting.
            bool starts = cMs < 0 && cBusy >= 0 && (cFrame >= 0 || map.ContainsKey("CPUWait"));
            if (cApp < 0 || (cMs < 0 && !starts)) throw new Refused(NotOne);
            int cQpc = Col(map, "TimeInQPC", "QPCTime"), cSec = Col(map, "TimeInSeconds"), cTms = Col(map, "TimeInMs"), cSync = Col(map, "SyncInterval"), cTear = Col(map, "AllowsTearing"), cMode = Col(map, "PresentMode");
            int cDrop = Col(map, "Dropped"), cShown = Col(map, "MsUntilDisplayed"), cLate = Col(map, "DisplayLatency"), cDone = Col(map, "MsRenderPresentLatency", "MsUntilRenderComplete"), cSim = Col(map, "MsBetweenSimulationStart");
            int cPc = Col(map, "MsPCLatency"), cWait = Col(map, "MsCPUWait", "CPUWait", "MsInPresentAPI"), cGl = Col(map, "MsGPULatency", "GPULatency"), cGpu = Col(map, "MsGPUBusy", "GPUBusy", "MsGPUActive");
            int cCard = Col(map, "GPU"), cChip = Col(map, "Processor", "CPU"), cPack = Col(map, "Driver Package");
            res.KnowsTearing = cTear >= 0;
            int cPid = Col(map, "ProcessID");
            // The frame's beginning, in ms or as Windows' performance counter. With PresentMon's option for dates there is none.
            int cBegin = starts ? Col(map, "CPUStartTime", "CPUStartQPCTime", "CPUStartQPC") : -1;
            double beginMs = cBegin >= 0 && cBegin == Col(map, "CPUStartQPC") ? 0.0001 : 1.0;
            int need = 0;
            foreach (int c in new int[] { cApp, cPid, cBegin, cSwap, cMs, cFrame, cBusy, cQpc, cSec, cTms, cSync, cTear, cMode, cDrop, cShown, cLate, cDone, cSim, cPc, cWait, cGl, cGpu }) need = Math.Max(need, c);

            Dictionary<string, App> byText = new Dictionary<string, App>(StringComparer.Ordinal), apps = new Dictionary<string, App>(StringComparer.OrdinalIgnoreCase);
            int rows = 0;
            while ((line = ReadLine(rd, buf, out cut)) != null)
            {
                if (cut || line.Length == 0) continue;
                int n = Cells(line, from, to);
                while (n > cols && from[n - 1] == to[n - 1]) n--;
                if (n > cols && cApp == 0)
                {
                    // PresentMon writes a program's name without quotes, so a comma in it moves the other columns
                    int by = n - cols;
                    to[0] = to[by];
                    for (int i = 1; i < cols; i++) { from[i] = from[i + by]; to[i] = to[i + by]; }
                    n = cols;
                }
                // Cut short (only OCAT's first row has the columns about the PC)
                if (n <= need) continue;
                if (++rows > MaxFrames) throw new Refused(TooMany);
                Func<int, string> cell = delegate(int i) { return i >= 0 && i < n ? line.Substring(from[i], to[i] - from[i]) : null; };
                Func<int, double> num = delegate(int i) { return i >= 0 && i < n ? Num(line.Substring(from[i], to[i] - from[i])) : double.NaN; };
                if (rows == 1) { res.Gpu = Plain(cell(cCard)); res.Processor = Plain(cell(cChip)); res.Driver = Plain(cell(cPack)); }
                string name = cell(cApp), chain = cSwap >= 0 ? cell(cSwap) : "", start = "\n" + cell(cPid);
                App app;
                if (!byText.TryGetValue(name + start, out app))
                {
                    string plain = AppName(name);
                    if (plain.Length == 0) continue;
                    if (!apps.TryGetValue(plain + start, out app)) { if (apps.Count >= MaxPrograms) continue; app = new App(); app.Name = plain; apps[plain + start] = app; }
                    if (byText.Count < MaxPrograms) byText[name + start] = app;
                }
                Chain sc;
                if (!app.Chains.TryGetValue(chain, out sc)) { if (app.Chains.Count >= MaxChains) continue; sc = new Chain(); app.Chains[chain] = sc; }
                Row r = new Row();
                double cpu = num(cBusy), shown = num(cShown);
                if (starts)
                {
                    double len = cFrame >= 0 ? num(cFrame) : cpu + num(cWait), late = num(cLate);
                    if (!(len > 0.0 && len <= MaxFrameMs && cpu >= 0.0 && cpu <= MaxFrameMs)) continue;
                    double at = sc.Begun + cpu;
                    r.Ms = Steps(double.IsNaN(sc.Before) ? len : at - sc.Before);
                    sc.Begun += len;
                    sc.Before = at;
                    // PresentMon ends the CPU's work with the Present call. Without the column the chain begins behind the one before it.
                    r.At = Clock(num(cBegin) * beginMs + cpu);
                    shown = late > cpu ? late - cpu : double.NaN;
                }
                else
                {
                    r.Ms = Steps(num(cMs));
                    // Windows' performance counter runs at 10 MHz on nearly every PC; on another one the times don't fit and are added up
                    r.At = Clock(cQpc >= 0 ? num(cQpc) / 10000.0 : cSec >= 0 ? num(cSec) * 1000.0 : num(cTms));
                }
                if (r.Ms <= 0) continue;
                double sync = num(cSync);
                r.Sync = (short)(sync >= 0.0 && sync < 100.0 ? (int)sync : -1);
                r.Tear = Yes(cell(cTear));
                r.Mode = ModeOf(cell(cMode));
                r.Shown = Yes(cell(cDrop)) ? -1 : Steps(shown);
                r.Done = Steps(num(cDone)); r.Sim = Steps(num(cSim)); r.Pc = Steps(num(cPc)); r.Cpu = Steps(cpu); r.Wait = Steps(num(cWait)); r.GpuLate = Steps(num(cGl)); r.Gpu = Steps(num(cGpu));
                sc.Rows.Add(r);
                app.Count++;
                app.Time += r.Ms;
            }
            App best = null;
            HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (App a in apps.Values)
            {
                // Windows' own desktop is in every recording of all programs
                if (a.Name.Equals("dwm.exe", StringComparison.OrdinalIgnoreCase)) continue;
                if (a.Count >= 30) names.Add(a.Name);
                if (best == null || a.Count > best.Count) best = a;
            }
            if (best == null) throw new Refused(TooFew);
            // Of several starts of it the longest one: a menu or a loading screen can have more frames than the game
            foreach (App a in apps.Values) { if (a.Count >= 30 && a.Time > best.Time && a.Name.Equals(best.Name, StringComparison.OrdinalIgnoreCase)) best = a; }
            res.Program = best.Name;
            res.Programs = names.Count;
            foreach (App a in apps.Values) { if (a.Count >= 30 && a.Name.Equals(best.Name, StringComparison.OrdinalIgnoreCase)) res.Starts++; }
            string v, time;
            if (info.TryGetValue("GameName", out v)) res.Game = Plain(v);
            if (info.TryGetValue("GPU", out v) && Plain(v).Length > 0) res.Gpu = Plain(v);
            if (info.TryGetValue("Processor", out v) && Plain(v).Length > 0) res.Processor = Plain(v);
            if (info.TryGetValue("Driver Package", out v) && Plain(v).Length > 0) res.Driver = Plain(v);
            if (info.TryGetValue("CreationDate", out v)) { info.TryGetValue("CreationTime", out time); res.Recorded = When(v, time); }
            info.TryGetValue("Comment", out v);
            string note = Plain(v);
            if (note.StartsWith("Recorded with ZeroHook", StringComparison.Ordinal)) { res.Kind = "ZeroHook"; res.By = note.Substring(14); }
            else if (cCard >= 0 && map.ContainsKey("CPU") && map.ContainsKey("Resolution")) { res.Kind = "FrameView"; res.By = "NVIDIA FrameView"; }
            else if (info.Count > 0) { res.Kind = "CapFrameX"; res.By = "CapFrameX"; }
            else { res.Kind = "PresentMon"; res.By = cPack >= 0 ? "OCAT" : "PresentMon"; }
            List<List<Chain>> runs = new List<List<Chain>>();
            runs.Add(new List<Chain>(best.Chains.Values));
            best.Chains.Clear();
            return runs;
        }

        // --- CapFrameX's captures (JSON) ---

        sealed class Json
        {
            readonly Chars rd;
            readonly StringBuilder o = new StringBuilder();
            public Json(Chars r) { rd = r; }

            public int Next() { int c; while ((c = rd.Peek()) == ' ' || c == '\t' || c == '\r' || c == '\n') rd.Read(); if (c < 0) throw new Refused(Broken); return c; }

            void Take(char want) { if (Next() != want) throw new Refused(Broken); rd.Read(); }

            // A text's first characters, a number, true, false or null, as text
            public string Simple(bool keep)
            {
                o.Length = 0;
                if (Next() == '"')
                {
                    rd.Read();
                    for (int c = rd.Read(); c != '"'; c = rd.Read())
                    {
                        if (c < 0) throw new Refused(Broken);
                        if (c == '\\')
                        {
                            c = rd.Read();
                            if (c == 'u') { c = 0; for (int i = 0; i < 4; i++) { int h = "0123456789abcdef".IndexOf(char.ToLowerInvariant((char)rd.Read())); if (h < 0) throw new Refused(Broken); c = 16 * c + h; } }
                            else if (c == 'n' || c == 'r' || c == 't' || c == 'b' || c == 'f') c = ' ';
                        }
                        if (keep && o.Length < 4 * MaxText) o.Append((char)c);
                    }
                    return keep ? o.ToString() : null;
                }
                int n = 0;
                for (int c = rd.Peek(); c >= 0 && c != ',' && c != ']' && c != '}' && c > ' '; c = rd.Peek())
                {
                    if (++n > 64) throw new Refused(Broken);
                    if (keep) o.Append((char)c);
                    rd.Read();
                }
                if (n == 0) throw new Refused(Broken);
                return keep ? o.ToString() : null;
            }

            public void Skip(int depth)
            {
                int c = Next();
                if (depth > MaxDepth) throw new Refused(NotOne);
                if (c == '{') Each(delegate(string k) { Skip(depth + 1); });
                else if (c == '[') Items(delegate() { Skip(depth + 1); });
                else Simple(false);
            }

            public void Each(Action<string> member)
            {
                Take('{');
                if (Next() == '}') { rd.Read(); return; }
                while (true)
                {
                    if (Next() != '"') throw new Refused(Broken);
                    string k = Simple(true);
                    Take(':');
                    member(k);
                    if (Next() != ',') { Take('}'); return; }
                    rd.Read();
                }
            }

            public void Items(Action item)
            {
                Take('[');
                if (Next() == ']') { rd.Read(); return; }
                while (true)
                {
                    item();
                    if (Next() != ',') { Take(']'); return; }
                    rd.Read();
                }
            }
        }

        static List<List<Chain>> FromJson(Chars rd, ZhOpenedFile res)
        {
            Json j = new Json(rd);
            Dictionary<string, string> info = new Dictionary<string, string>(StringComparer.Ordinal);
            List<List<Chain>> runs = new List<List<Chain>>();
            int rows = 0;
            bool known = false;
            j.Each(delegate(string top)
            {
                if (top == "Info" && j.Next() == '{') j.Each(delegate(string k)
                {
                    int c = j.Next();
                    if (c == '{' || c == '[') { j.Skip(3); return; }
                    string v = j.Simple(true);
                    if (info.Count < MaxHead) info[k] = v;
                });
                else if (top == "Runs" && j.Next() == '[') j.Items(delegate()
                {
                    if (j.Next() != '{') { j.Skip(3); return; }
                    j.Each(delegate(string k)
                    {
                        if (k != "CaptureData" || j.Next() != '{') { j.Skip(4); return; }
                        known = true;
                        if (runs.Count >= MaxRuns) throw new Refused("It has more than 20 runs.");
                        List<Chain> run = new List<Chain>();
                        Chain one = OneRun(j, res);
                        rows += one.Rows.Count;
                        if (rows > MaxFrames) throw new Refused(TooMany);
                        run.Add(one);
                        runs.Add(run);
                    });
                });
                else j.Skip(1);
            });
            if (!known) throw new Refused(NotOne);
            string s;
            res.Programs = 1;
            res.Kind = "CapFrameX";
            if (info.TryGetValue("ProcessName", out s)) res.Program = AppName(s);
            if (info.TryGetValue("GameName", out s)) res.Game = Plain(s);
            if (info.TryGetValue("GPU", out s)) res.Gpu = Plain(s);
            if (info.TryGetValue("Processor", out s)) res.Processor = Plain(s);
            if (info.TryGetValue("GPUDriverVersion", out s)) res.Driver = Plain(s);
            if (info.TryGetValue("CreationDate", out s)) res.Recorded = When(s, "");
            if (info.TryGetValue("HAGS", out s)) res.Hags = !s.StartsWith("Dis", StringComparison.OrdinalIgnoreCase) && !s.StartsWith("Off", StringComparison.OrdinalIgnoreCase);
            info.TryGetValue("AppVersion", out s);
            res.By = ("CapFrameX " + Plain(s)).Trim();
            return runs;
        }

        // A run's lists, one for each column
        static Chain OneRun(Json j, ZhOpenedFile res)
        {
            Dictionary<string, double[]> data = new Dictionary<string, double[]>(StringComparer.Ordinal);
            foreach (string name in new string[] { "TimeInSeconds", "MsBetweenPresents", "MsInPresentAPI", "MsUntilRenderComplete", "MsUntilDisplayed", "PresentMode", "AllowsTearing", "SyncInterval", "Dropped", "PcLatency", "GpuActive", "CpuActive" }) data[name] = new double[0];
            j.Each(delegate(string name)
            {
                if (!data.ContainsKey(name) || j.Next() != '[') { j.Skip(5); return; }
                List<double> v = new List<double>();
                j.Items(delegate()
                {
                    int c = j.Next();
                    if (c == '{' || c == '[') throw new Refused(Broken);
                    if (v.Count >= MaxFrames) throw new Refused(TooMany);
                    string s = j.Simple(true);
                    v.Add(s == "true" ? 1.0 : s == "false" ? 0.0 : Num(s));
                });
                data[name] = v.ToArray();
            });
            res.KnowsTearing |= data["AllowsTearing"].Length > 0;
            Func<string, int, double> at = delegate(string n, int i) { double[] v = data[n]; return i < v.Length ? v[i] : double.NaN; };
            Chain one = new Chain();
            for (int i = 0; i < data["MsBetweenPresents"].Length; i++)
            {
                Row r = new Row();
                r.Ms = Steps(at("MsBetweenPresents", i));
                if (r.Ms <= 0) continue;
                r.At = Clock(at("TimeInSeconds", i) * 1000.0);
                double sync = at("SyncInterval", i), mode = at("PresentMode", i);
                r.Sync = (short)(sync >= 0.0 && sync < 100.0 ? (int)sync : -1);
                r.Tear = at("AllowsTearing", i) == 1.0;
                r.Mode = (byte)(mode >= 0.0 && mode < Modes.Length ? (int)mode : 0);
                r.Shown = at("Dropped", i) == 1.0 ? -1 : Steps(at("MsUntilDisplayed", i));
                r.Done = Steps(at("MsUntilRenderComplete", i)); r.Sim = -1; r.Pc = Steps(at("PcLatency", i)); r.Cpu = Steps(at("CpuActive", i)); r.Wait = Steps(at("MsInPresentAPI", i)); r.GpuLate = -1; r.Gpu = Steps(at("GpuActive", i));
                one.Rows.Add(r);
            }
            return one;
        }
    }

    // Reads the CSV file PresentMon 2.x wrote and works out a game's frame times with CapFrameX's definitions: average
    // FPS = frames / time; 1% and 0.1% low = the average of the slowest 1% and 0.1% of the frames; stutter = a frame that
    // took more than 2.5 times the running average of the frames up to and with it.
    public static class ZhFrameAnalyzer
    {
        struct Fr
        {
            public long P;       // when the game presented the frame (QPC)
            public long D;       // when the frame reached the screen (QPC), 0 when it didn't
            public double Wait;  // ms the game waited in or after its Present call
            public double Gpu;   // ms the GPU worked on the frame
            public double Cpu;   // ms the game's CPU work on it took (only in Detail)
            public double Pc;    // PC latency in ms, 0 without one
            public double Sim;   // ms from the game starting on the frame before to it starting on this one, 0 without one (only in Detail)
            public double Done;  // ms from the present until the graphics card had finished the frame, at most until it was shown (only in Detail)
            public int Sync;
            public int Mode;
            public int Line;     // the row's number in the file
            public int Part;     // the swap chain it comes from, when the game went on in a new one (see Joined)
            public bool Tear;
        }

        sealed class Chain
        {
            public int Pid;
            public string App = "";
            public string Runtime = "";
            public readonly List<Fr> Rows = new List<Fr>(4096);
            // Its frames that can be counted: how long they took, and from when to when
            public double Ms;
            public long First;
            public long Last;
        }

        struct Span { public long Start; public long End; }

        struct Frame
        {
            public long Start;
            public long End;
            public double Ms;
            public double Wait;
            public double Gpu;
            public double Cpu;
            public double Pc;
            public int Sync;
            public int Part;
        }

        sealed class Slice
        {
            public double Ms;
            public double Count;
            public double Gpu;
            public double Wait;
            public double SyncMs;
            public readonly List<double> Frames = new List<double>(256);
            public double Rate;
            public char Kind = '?';
        }

        const double StutterFactor = 2.5;
        const int MaxGenerated = 7; // the most generated frames after a rendered one that still count as such
        const int MaxRows = 4000000;

        // --- CapFrameX's maths ---

        // MathNet's Quantile (R-8), which CapFrameX uses
        public static double Quantile(double[] sorted, double tau)
        {
            int n = sorted.Length;
            if (n == 0) return double.NaN;
            if (tau <= 0.0 || n == 1) return sorted[0];
            if (tau >= 1.0) return sorted[n - 1];
            double h = (n + 1.0 / 3.0) * tau + 1.0 / 3.0;
            int k = (int)h;
            if (k < 1) return sorted[0];
            if (k >= n) return sorted[n - 1];
            return sorted[k - 1] + (h - k) * (sorted[k] - sorted[k - 1]);
        }

        // The FPS of the slowest share of the frames (tau 0.99: the slowest 1%): 1000 / their average frame time
        public static double LowFps(double[] sorted, double tau)
        {
            if (sorted.Length == 0) return 0.0;
            double cut = Quantile(sorted, tau);
            double sum = 0.0;
            int n = 0;
            for (int i = sorted.Length - 1; i >= 0 && sorted[i] >= cut; i--) { sum += sorted[i]; n++; }
            return (n > 0 && sum > 0.0) ? 1000.0 * n / sum : 0.0;
        }

        // The FPS at a single frame-time percentile (tau 0.05: P95 FPS, tau 0.99: P1 FPS, tau 0.999: P0.1 FPS)
        public static double PercentileFps(double[] sorted, double tau)
        {
            if (sorted.Length == 0) return 0.0;
            double ms = Quantile(sorted, tau);
            return ms > 0.0 ? 1000.0 / ms : 0.0;
        }

        // CapFrameX's moving average: over the last sqrt(average) * 10 frames, where a frame more than three times as long
        // as the one before it counts with that one's length
        public static double[] MovingAverage(double[] v)
        {
            double[] avg = new double[v.Length];
            if (v.Length == 0) return avg;
            double total = 0.0;
            for (int i = 0; i < v.Length; i++) total += v[i];
            int win = Math.Max(1, Convert.ToInt32(Math.Sqrt(total / v.Length) * 10.0));
            double sum = 0.0;
            for (int i = 0; i < v.Length; i++)
            {
                sum += Part(v, i);
                if (i >= win) sum -= Part(v, i - win);
                avg[i] = sum / Math.Min(i + 1, win);
            }
            return avg;
        }

        static double Part(double[] v, int i) { return (i > 0 && v[i] > v[i - 1] * 3.0) ? v[i - 1] : v[i]; }

        static double Median(List<double> v)
        {
            if (v.Count == 0) return 0.0;
            double[] a = v.ToArray();
            Array.Sort(a);
            return Quantile(a, 0.5);
        }

        // --- The file ---

        static int Col(Dictionary<string, int> map, params string[] names)
        {
            int i;
            foreach (string n in names) { if (map.TryGetValue(n, out i)) return i; }
            return -1;
        }

        static double Num(string s)
        {
            double d;
            return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out d) ? d : double.NaN;
        }

        // A column's time in ms: 0 without one, and for a number that can't be one (10 hours and more)
        static double TimeMs(string line, int[] cut, int n, int col)
        {
            double v = col < 0 ? 0.0 : Num(Field(line, cut, n, col));
            return v > 0.0 && v < 3.6e7 ? v : 0.0;
        }

        // An opened file's frames (ZhRecordingFile) in the place of the lines of PresentMon's file
        sealed class OpenedLines : TextReader
        {
            readonly IEnumerator<string> rows;
            public OpenedLines(IEnumerable<string> from) { rows = from.GetEnumerator(); }
            public override string ReadLine() { return rows.MoveNext() ? rows.Current : null; }
        }

        static List<Chain> Read(string csvPath, IEnumerable<string> opened, HashSet<string> apps, List<string> modes, double ticksPerMs, out string error)
        {
            error = "";
            Dictionary<string, Chain> chains = new Dictionary<string, Chain>(StringComparer.Ordinal);
            List<Chain> list = new List<Chain>();
            using (Stream fs = opened == null ? ZhEtlDpcParser.OpenRegularEtlRead(csvPath) : Stream.Null)
            {
                if (fs == null) { error = "PresentMon wrote no file."; return list; }
                using (TextReader rd = opened == null ? new StreamReader(fs, Encoding.UTF8, true, 65536) : (TextReader)new OpenedLines(opened))
                {
                    string head = rd.ReadLine();
                    if (string.IsNullOrWhiteSpace(head)) { error = "PresentMon's file is empty."; return list; }
                    string[] names = head.Split(',');
                    int cols = names.Length;
                    Dictionary<string, int> map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                    for (int i = 0; i < cols; i++) { string n = names[i].Trim(); if (n.Length > 0 && !map.ContainsKey(n)) map[n] = i; }
                    // PresentMon 2.3.1 and later / 2.1 to 2.3.0 / 2.0
                    int cApp = Col(map, "Application"), cPid = Col(map, "ProcessID"), cSwap = Col(map, "SwapChainAddress");
                    int cRun = Col(map, "PresentRuntime", "Runtime"), cSync = Col(map, "SyncInterval"), cTear = Col(map, "AllowsTearing"), cMode = Col(map, "PresentMode");
                    int cTime = Col(map, "TimeInQPC"), cStart = Col(map, "CPUStartQPC"), cBusy = Col(map, "MsCPUBusy", "CPUBusy"), cWait = Col(map, "MsCPUWait", "CPUWait");
                    int cGpu = Col(map, "MsGPUBusy", "GPUBusy"), cShown = Col(map, "MsUntilDisplayed"), cLat = Col(map, "DisplayLatency");
                    int cPc = Col(map, "MsPCLatency");
                    // An opened file's stretches without a missing frame: between two of them there is no frame
                    int cPart = opened != null ? Col(map, "Stretch") : -1;
                    if (cApp != 0 || cPid < 0 || cSwap < 0 || cMode < 0 || (cTime < 0 && (cStart < 0 || cBusy < 0)))
                    {
                        error = "This PresentMon version's file has columns ZeroHook doesn't know.";
                        return list;
                    }
                    int[] cut = new int[cols + 16];
                    string line;
                    int rows = 0, lineNo = 0;
                    while ((line = rd.ReadLine()) != null)
                    {
                        lineNo++;
                        int n = Cuts(line, cut);
                        // A comma in the program's name moves the other columns; a line cut short is left out
                        int shift = n + 1 - cols;
                        if (shift < 0 || n > cut.Length) continue;
                        string app = line.Substring(0, cut[shift]).Trim();
                        int pid;
                        if (!int.TryParse(Field(line, cut, n, cPid + shift), NumberStyles.Integer, CultureInfo.InvariantCulture, out pid)) continue;
                        if (!apps.Contains(app)) continue;

                        Fr f = new Fr();
                        f.Line = lineNo;
                        double start = cStart >= 0 ? Num(Field(line, cut, n, cStart + shift)) : double.NaN;
                        double busy = cBusy >= 0 ? Num(Field(line, cut, n, cBusy + shift)) : double.NaN;
                        double at = cTime >= 0 ? Num(Field(line, cut, n, cTime + shift)) : start + busy * ticksPerMs;
                        if (double.IsNaN(at) || at <= 0.0) continue;
                        f.P = (long)at;
                        double ms = cShown >= 0 ? Num(Field(line, cut, n, cShown + shift)) : double.NaN;
                        if (ms > 0.0) f.D = f.P + (long)(ms * ticksPerMs);
                        else if (cShown < 0 && cLat >= 0)
                        {
                            ms = Num(Field(line, cut, n, cLat + shift));
                            if (ms > 0.0 && !double.IsNaN(start)) f.D = (long)(start + ms * ticksPerMs);
                        }
                        double w = cWait >= 0 ? Num(Field(line, cut, n, cWait + shift)) : 0.0;
                        f.Wait = w > 0.0 ? w : 0.0;
                        double g = cGpu >= 0 ? Num(Field(line, cut, n, cGpu + shift)) : 0.0;
                        f.Gpu = g > 0.0 ? g : 0.0;
                        double pc = cPc >= 0 ? Num(Field(line, cut, n, cPc + shift)) : 0.0;
                        f.Pc = pc > 0.0 ? pc : 0.0;
                        if (cPart >= 0) int.TryParse(Field(line, cut, n, cPart + shift), NumberStyles.Integer, CultureInfo.InvariantCulture, out f.Part);
                        int sync;
                        f.Sync = (cSync >= 0 && int.TryParse(Field(line, cut, n, cSync + shift), NumberStyles.Integer, CultureInfo.InvariantCulture, out sync)) ? sync : -1;
                        f.Tear = cTear >= 0 && Field(line, cut, n, cTear + shift) == "1";
                        string mode = Field(line, cut, n, cMode + shift).Trim();
                        f.Mode = modes.IndexOf(mode);
                        if (f.Mode < 0) { f.Mode = modes.Count; modes.Add(mode); }

                        string key = pid.ToString(CultureInfo.InvariantCulture) + "|" + Field(line, cut, n, cSwap + shift);
                        Chain c;
                        if (!chains.TryGetValue(key, out c))
                        {
                            if (chains.Count >= 4096) continue;
                            c = new Chain();
                            c.Pid = pid;
                            c.App = app;
                            c.Runtime = cRun >= 0 ? Field(line, cut, n, cRun + shift).Trim() : "";
                            chains[key] = c;
                            list.Add(c);
                        }
                        c.Rows.Add(f);
                        if (++rows >= MaxRows) break;
                    }
                }
            }
            foreach (Chain c in list) c.Rows.Sort(delegate(Fr x, Fr y) { return x.P.CompareTo(y.P); });
            return list;
        }

        // Where a line's commas are, and how many it has
        static int Cuts(string line, int[] cut)
        {
            int n = 0;
            for (int i = 0; i < line.Length; i++)
            {
                if (line[i] != ',') continue;
                if (n < cut.Length) cut[n] = i;
                n++;
            }
            return n;
        }

        static string Field(string line, int[] cut, int commas, int i)
        {
            int a = i == 0 ? 0 : cut[i - 1] + 1;
            int b = i >= commas ? line.Length : cut[i];
            return line.Substring(a, b - a);
        }

        // The columns of the CSV file for CapFrameX that are written first, and those that only say the same again
        static readonly string[] OwnColumns = new string[] { "Application", "ProcessID", "SwapChainAddress", "PresentRuntime", "Runtime", "SyncInterval", "PresentFlags", "AllowsTearing",
            "PresentMode", "Stretch", "Dropped", "TimeInSeconds", "MsBetweenPresents", "MsBetweenDisplayChange", "MsUntilDisplayed", "TimeInQPC", "CPUStartQPC", "FrameTime", "DisplayedTime", "DisplayLatency" };

        // The counted frames as a CSV file that CapFrameX opens, without its first lines about the PC (ZeroHook.ps1 adds
        // them when it saves the file). CapFrameX needs TimeInSeconds, Dropped, MsBetweenPresents and
        // MsBetweenDisplayChange: these are the times the figures use. PresentMon's other columns follow as they are.
        static byte[] Export(string csvPath, IEnumerable<string> opened, List<Fr> rows, List<int> used, long ws, double perMs)
        {
            CultureInfo inv = CultureInfo.InvariantCulture;
            Dictionary<int, int> byLine = new Dictionary<int, int>(used.Count);
            // From the frame shown before to this one, -1 without a time (0 when both were shown at the same moment)
            double[] change = new double[used.Count];
            List<int> shown = new List<int>(used.Count);
            for (int k = 0; k < used.Count; k++)
            {
                byLine[rows[used[k]].Line] = k;
                change[k] = -1.0;
                if (rows[used[k]].D > 0) shown.Add(k);
            }
            shown.Sort(delegate(int x, int y) { int by = rows[used[x]].D.CompareTo(rows[used[y]].D); return by != 0 ? by : x.CompareTo(y); });
            // Without one as well: the first after rows that don't count (another swap chain, or the game in the background)
            int[] stretch = new int[used.Count];
            for (int k = 1; k < used.Count; k++) stretch[k] = stretch[k - 1] + (used[k] - 1 == used[k - 1] ? 0 : 1);
            for (int i = 1; i < shown.Count; i++) { if (stretch[shown[i]] == stretch[shown[i - 1]]) change[shown[i]] = (rows[used[shown[i]]].D - rows[used[shown[i - 1]]].D) / perMs; }
            string[] lines = new string[opened == null ? used.Count : 0];
            StringBuilder o = new StringBuilder("Application,ProcessID,SwapChainAddress,Runtime,SyncInterval,PresentFlags,AllowsTearing,PresentMode,Dropped,TimeInSeconds,MsBetweenPresents,MsBetweenDisplayChange,MsUntilDisplayed");
            using (Stream fs = opened == null ? ZhEtlDpcParser.OpenRegularEtlRead(csvPath) : Stream.Null)
            using (TextReader rd = opened == null ? new StreamReader(fs, Encoding.UTF8, true, 65536) : (TextReader)new OpenedLines(opened))
            {
                string[] names = rd.ReadLine().Split(',');
                int cols = names.Length;
                Dictionary<string, int> map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                List<int> rest = new List<int>();
                for (int i = 0; i < cols; i++)
                {
                    names[i] = names[i].Trim();
                    if (names[i].Length == 0 || map.ContainsKey(names[i])) continue;
                    map[names[i]] = i;
                    if (Array.FindIndex(OwnColumns, delegate(string x) { return x.Equals(names[i], StringComparison.OrdinalIgnoreCase); }) >= 0) continue;
                    rest.Add(i);
                    o.Append(',').Append(names[i]);
                }
                int[] first = new int[] { Col(map, "ProcessID"), Col(map, "SwapChainAddress"), Col(map, "PresentRuntime", "Runtime"), Col(map, "SyncInterval"), Col(map, "PresentFlags"), Col(map, "AllowsTearing"), Col(map, "PresentMode") };
                string head = o.ToString();
                int[] cut = new int[cols + 16];
                string line;
                int lineNo = 0;
                MemoryStream ms = new MemoryStream(used.Count * 180 + 1024);
                StreamWriter w = new StreamWriter(ms, new UTF8Encoding(false), 65536);
                w.Write(head + "\r\n");
                while ((line = rd.ReadLine()) != null)
                {
                    lineNo++;
                    int k;
                    if (!byLine.TryGetValue(lineNo, out k)) continue;
                    int n = Cuts(line, cut), shift = n + 1 - cols;
                    Fr f = rows[used[k]];
                    o.Length = 0;
                    o.Append(line.Substring(0, cut[shift]).Trim().Replace(',', ' '));
                    foreach (int c in first) o.Append(',').Append(c >= 0 ? Field(line, cut, n, c + shift).Trim() : "NA");
                    o.Append(f.D > 0 ? ",0," : ",1,").Append(((f.P - ws) / (perMs * 1000.0)).ToString("0.0######", inv));
                    o.Append(',').Append(((f.P - rows[used[k] - 1].P) / perMs).ToString("0.####", inv));
                    o.Append(',').Append(change[k] >= 0.0 ? change[k].ToString("0.####", inv) : "NA");
                    o.Append(',').Append(f.D > 0 ? ((f.D - f.P) / perMs).ToString("0.####", inv) : "NA");
                    foreach (int c in rest)
                    {
                        // PresentMon's times are whole steps of 0.0001 ms, written with ten more places
                        string v = Field(line, cut, n, c + shift);
                        double d;
                        int dot = v.IndexOf('.');
                        if (dot >= 0 && v.Length - dot > 5 && double.TryParse(v, NumberStyles.Float, inv, out d)) v = d.ToString("0.####", inv);
                        o.Append(',').Append(v);
                    }
                    // An opened file's rows are in the order of their times already, so they needn't be kept
                    if (opened == null) lines[k] = o.ToString(); else w.Write(o.Append("\r\n").ToString());
                }
                foreach (string l in lines) { if (l != null) w.Write(l + "\r\n"); }
                w.Flush();
                return ms.ToArray();
            }
        }

        // --- When the game was in front ---

        // The stretches in which one of the programs was in front, from samples about 100 ms apart. One starts half a
        // second after the switch to the game (switching itself makes long frames) and ends at the last sample that saw it.
        static List<Span> FrontSpans(long[] qpc, int[] pid, HashSet<int> pids, double ticksPerMs)
        {
            List<Span> spans = new List<Span>();
            int n = (qpc == null || pid == null) ? 0 : Math.Min(qpc.Length, pid.Length);
            int i = 0;
            while (i < n)
            {
                if (!pids.Contains(pid[i])) { i++; continue; }
                int j = i;
                while (j + 1 < n && pids.Contains(pid[j + 1])) j++;
                Span s = new Span();
                s.Start = i == 0 ? qpc[0] : qpc[i] + (long)(500.0 * ticksPerMs);
                s.End = j == n - 1 ? long.MaxValue : qpc[j];
                if (s.End > s.Start) spans.Add(s);
                i = j + 1;
            }
            return spans;
        }

        static bool Inside(List<Span> spans, long a, long b)
        {
            for (int i = 0; i < spans.Count; i++) { if (a >= spans[i].Start && b <= spans[i].End) return true; }
            return false;
        }

        // --- The result ---

        // Which rows count: the ones that end a frame inside the measured seconds, and with useFront while the game was in front
        static List<int> Counted(List<Fr> rows, long ws, long we, List<Span> front, bool useFront, double perMs, out double total)
        {
            List<int> used = new List<int>(rows.Count);
            total = 0.0;
            for (int i = 1; i < rows.Count; i++)
            {
                long a = rows[i - 1].P, b = rows[i].P;
                if (a < ws || b > we || b <= a) continue;
                // Between two swap chains there is no frame
                if (rows[i - 1].Part != rows[i].Part) continue;
                if (useFront && !Inside(front, a, b)) continue;
                used.Add(i);
                total += (b - a) / perMs;
            }
            return used;
        }

        // A game can go on in a new swap chain, as after a change of HDR, resolution or frame generation. Its chains that
        // follow each other (up to 250 ms of overlap) count together, when frame generation is on in all of them or in none.
        // Those that run at the same time as the one with the most frames never count. Nor do short ones (under 10 seconds
        // and under a quarter of the longest): games also show loading screens and videos that way. otherSec: the seconds
        // that the game spent in such a chain without them being counted, also before or after the counted ones in one that
        // partly ran at the same time.
        static List<Fr> Joined(Chain best, List<Chain> chains, long ws, long we, List<Span> front, bool useFront, double perMs, out double otherSec)
        {
            otherSec = 0.0;
            List<Chain> more = new List<Chain>();
            foreach (Chain c in chains) { if (c != best && c.Pid == best.Pid && (c.Ms >= 10000.0 || c.Ms >= 0.25 * best.Ms)) more.Add(c); }
            if (more.Count == 0) return best.Rows;
            more.Sort(delegate(Chain x, Chain y) { int by = y.Ms.CompareTo(x.Ms); return by != 0 ? by : x.First.CompareTo(y.First); });
            long lap = (long)(250.0 * perMs);
            double total, tinyMs;
            bool gen = Generated(best.Rows, Counted(best.Rows, ws, we, front, useFront, perMs, out total), perMs, total, out tinyMs);
            List<Chain> parts = new List<Chain>();
            parts.Add(best);
            List<Chain> beside = new List<Chain>();
            double joinedMs = 0.0;
            foreach (Chain c in more)
            {
                bool follows = true;
                foreach (Chain p in parts)
                {
                    if (!(c.First > p.First && c.Last > p.Last && c.First >= p.Last - lap) && !(p.First > c.First && p.Last > c.Last && p.First >= c.Last - lap)) follows = false;
                }
                if (!follows) { beside.Add(c); continue; }
                if (Generated(c.Rows, Counted(c.Rows, ws, we, front, useFront, perMs, out total), perMs, total, out tinyMs) != gen) { otherSec += c.Ms / 1000.0; continue; }
                parts.Add(c);
                joinedMs += c.Ms;
            }
            long from = long.MaxValue, to = 0;
            foreach (Chain p in parts) { from = Math.Min(from, p.First); to = Math.Max(to, p.Last); }
            double early = 0.0, late = 0.0;
            foreach (Chain c in beside)
            {
                Counted(c.Rows, ws, from, front, useFront, perMs, out total);
                early = Math.Max(early, total);
                Counted(c.Rows, to, we, front, useFront, perMs, out total);
                late = Math.Max(late, total);
            }
            if (early >= 10000.0 || early >= 0.25 * best.Ms) otherSec += early / 1000.0;
            if (late >= 10000.0 || late >= 0.25 * best.Ms) otherSec += late / 1000.0;
            if (parts.Count == 1) return best.Rows;
            parts.Sort(delegate(Chain x, Chain y) { return x.First.CompareTo(y.First); });
            List<Fr> rows = new List<Fr>();
            for (int k = 0; k < parts.Count; k++)
            {
                // Where two overlap, the new one counts: its first frames are the slow ones
                long until = k + 1 < parts.Count ? parts[k + 1].First : long.MaxValue;
                foreach (Fr r in parts[k].Rows)
                {
                    if (r.P < parts[k].First || r.P > parts[k].Last || r.P >= until) continue;
                    Fr f = r;
                    // An opened file's rows have the numbers of their stretches already
                    if (f.Part == 0) f.Part = k;
                    rows.Add(f);
                }
            }
            if (Generated(rows, Counted(rows, ws, we, front, useFront, perMs, out total), perMs, total, out tinyMs) == gen) return rows;
            otherSec += joinedMs / 1000.0;
            return best.Rows;
        }

        // While a loading screen or a video runs in another swap chain, the game's own one stands still. That isn't one long
        // frame: from a second on, such a pause splits the chain like a change to a new one. The other chain has to show at
        // least ten frames a second for half of the pause, and none right before and after it: a second window that shows
        // frames all the time doesn't mean that the game wasn't hanging.
        static void CutPauses(List<Fr> rows, List<Chain> chains, int pid, double perMs)
        {
            int cuts = 0;
            for (int i = 1; i < rows.Count && chains.Count > 1; i++)
            {
                long a = rows[i - 1].P, b = rows[i].P;
                double elsewhere = 0.0;
                if ((b - a) / perMs >= 1000.0)
                {
                    foreach (Chain c in chains)
                    {
                        long first = 0, last = 0;
                        int inside = 0, beside = 0;
                        if (c.Pid != pid) continue;
                        foreach (Fr r in c.Rows)
                        {
                            double early = (a - r.P) / perMs, late = (r.P - b) / perMs;
                            if (early < 0.0 && late < 0.0) { if (inside++ == 0) first = r.P; last = r.P; }
                            else if ((early > 250.0 && early < 1000.0) || (late > 250.0 && late < 1000.0)) beside++;
                        }
                        if (beside == 0 && inside >= (last - first) / perMs / 100.0) elsewhere += (last - first) / perMs;
                    }
                    if (elsewhere >= 0.5 * (b - a) / perMs) cuts++;
                }
                if (cuts == 0) continue;
                Fr f = rows[i];
                f.Part += cuts;
                rows[i] = f;
            }
        }

        // ShownSpans for each swap chain on its own: from one to the next there is no frame
        static List<Span> ShownByPart(List<Fr> rows, List<int> used, long ws, List<Span> front, bool useFront)
        {
            List<Span> all = new List<Span>(used.Count);
            for (int i = 0; i < used.Count; )
            {
                int j = i;
                while (j < used.Count && rows[used[j]].Part == rows[used[i]].Part) j++;
                all.AddRange(ShownSpans(rows, used.GetRange(i, j - i), ws, front, useFront));
                i = j;
            }
            return all;
        }

        // apps: the names of the game's program files. windowStartQpc / windowEndQpc: the measured seconds (ZhDpcTimer),
        // 0 / 0 for the whole file. focusQpc / focusPids: ZhFrameCapture's samples of the program in front. hags:
        // Hardware-accelerated GPU scheduling is on (see Limits).
        public static ZhFrameResult Analyze(string csvPath, string[] apps, long windowStartQpc, long windowEndQpc, long[] focusQpc, int[] focusPids, bool hags)
        {
            return Analyze(csvPath, null, apps, windowStartQpc, windowEndQpc, focusQpc, focusPids, hags);
        }

        // The frames of an opened file (ZhRecordingFile), in PresentMon's columns with one more, Stretch
        internal static ZhFrameResult AnalyzeOpened(IEnumerable<string> opened, long start, long end, bool hags)
        {
            return Analyze("", opened, new string[] { "game.exe" }, start, end, null, null, hags);
        }

        static ZhFrameResult Analyze(string csvPath, IEnumerable<string> opened, string[] apps, long windowStartQpc, long windowEndQpc, long[] focusQpc, int[] focusPids, bool hags)
        {
            ZhFrameResult res = new ZhFrameResult();
            res.Error = "";
            res.App = "";
            res.Runtime = "";
            res.Limit = "";
            res.PresentMode = "";
            res.PresentMode2 = "";
            res.Stutters = new ZhFrameStutter[0];
            res.GpuBusyPct = -1.0;
            res.InFrontPct = -1.0;
            res.NotShownPct = -1.0;
            res.PcLatencyMs = -1.0;
            res.SyncInterval = -1;
            try
            {
                double perMs = Stopwatch.Frequency / 1000.0;
                HashSet<int> pidSet = new HashSet<int>();
                HashSet<string> appSet = new HashSet<string>(apps ?? new string[0], StringComparer.OrdinalIgnoreCase);
                List<string> modes = new List<string>();
                string err;
                List<Chain> chains = Read(csvPath, opened, appSet, modes, perMs, out err);
                if (err.Length > 0) { res.Error = err; return res; }
                if (chains.Count == 0) { res.Error = "PresentMon saw no frames from the game."; return res; }
                foreach (Chain c in chains) pidSet.Add(c.Pid);

                long ws = windowStartQpc, we = windowEndQpc;
                if (ws <= 0 || we <= ws)
                {
                    ws = long.MaxValue; we = 0;
                    foreach (Chain c in chains)
                    {
                        if (c.Rows.Count == 0) continue;
                        ws = Math.Min(ws, c.Rows[0].P);
                        we = Math.Max(we, c.Rows[c.Rows.Count - 1].P);
                    }
                }

                List<Span> front = FrontSpans(focusQpc, focusPids, pidSet, perMs);
                if (focusQpc != null && focusQpc.Length > 0)
                {
                    double ticks = 0.0;
                    foreach (Span s in front)
                    {
                        long a = Math.Max(s.Start, ws), b = Math.Min(s.End, we);
                        if (b > a) ticks += b - a;
                    }
                    res.InFrontPct = we > ws ? 100.0 * ticks / (we - ws) : 0.0;
                }

                // The game's swap chain with the most frames in the measured seconds, counted only while the game was in
                // front when that leaves at least two seconds and a quarter of them, or when it was in front all the time
                // anyway (then each of its swap chains can be too short for that)
                Chain best = null;
                bool useFront = false;
                for (int pass = 0; pass < 2 && best == null; pass++)
                {
                    int most = 0;
                    foreach (Chain c in chains)
                    {
                        int cnt = 0;
                        double ms = 0.0;
                        c.First = 0; c.Last = 0;
                        for (int i = 1; i < c.Rows.Count; i++)
                        {
                            long a = c.Rows[i - 1].P, b = c.Rows[i].P;
                            if (a < ws || b > we || b <= a) continue;
                            if (pass == 0 && !Inside(front, a, b)) continue;
                            cnt++;
                            ms += (b - a) / perMs;
                            if (c.First == 0) c.First = a;
                            c.Last = b;
                        }
                        c.Ms = ms;
                        if (pass == 0 && (ms < 2000.0 || ms < 0.25 * (we - ws) / perMs)) continue;
                        if (cnt > most) { most = cnt; best = c; useFront = pass == 0 || res.InFrontPct >= 99.0; }
                    }
                }
                if (best == null) { res.Error = "PresentMon saw no frames from the game in the measured seconds."; return res; }
                res.App = best.App;
                res.Pid = best.Pid;
                res.Runtime = best.Runtime;
                res.InFront = useFront;
                if (useFront)
                {
                    res.Front = new long[2 * front.Count];
                    for (int i = 0; i < front.Count; i++) { res.Front[2 * i] = front[i].Start; res.Front[2 * i + 1] = front[i].End; }
                }

                List<Fr> rows = Joined(best, chains, ws, we, front, useFront, perMs, out res.OtherSec);
                CutPauses(rows, chains, best.Pid, perMs);
                double total;
                List<int> used = Counted(rows, ws, we, front, useFront, perMs, out total);
                if (used.Count < 30 || total < 1000.0) { res.Error = "PresentMon saw too few frames from the game to judge (" + used.Count.ToString(CultureInfo.InvariantCulture) + ")."; return res; }

                // Chains that ran at the same time have the same seconds: never more than aren't counted
                double room = (we - ws) / perMs * (useFront ? 0.01 * res.InFrontPct : 1.0) - total;
                res.OtherSec = Math.Max(0.0, Math.Min(res.OtherSec, room / 1000.0));

                double tinyMs;
                res.FrameGen = Generated(rows, used, perMs, total, out tinyMs);
                List<Frame> frames = Rendered(rows, used, perMs, res.FrameGen, tinyMs);
                if (frames.Count < 15) { res.Error = "PresentMon saw too few frames from the game to judge (" + frames.Count.ToString(CultureInfo.InvariantCulture) + ")."; return res; }

                double[] ft = new double[frames.Count];
                double ftSum = 0.0;
                for (int i = 0; i < ft.Length; i++) { ft[i] = frames[i].Ms; ftSum += ft[i]; }

                // The FPS figures: the presents, or with frame generation the times the frames reached the screen
                List<Span> line = res.FrameGen ? ShownByPart(rows, used, ws, front, useFront) : null;
                bool onScreen = line != null && line.Count >= 30;
                if (!onScreen)
                {
                    line = new List<Span>(frames.Count);
                    foreach (Frame f in frames) { Span s = new Span(); s.Start = f.Start; s.End = f.End; line.Add(s); }
                }
                double[] v = new double[line.Count];
                for (int i = 0; i < v.Length; i++) v[i] = (line[i].End - line[i].Start) / perMs;
                double sum = 0.0;
                for (int i = 0; i < v.Length; i++) sum += v[i];
                Array.Sort(v);
                res.Frames = v.Length;
                res.Seconds = sum / 1000.0;
                res.AvgFps = 1000.0 * v.Length / sum;
                res.Low1Fps = LowFps(v, 0.99);
                res.Low01Fps = LowFps(v, 0.999);
                res.P95Fps = PercentileFps(v, 0.05);
                res.P1Fps = PercentileFps(v, 0.99);
                res.P01Fps = PercentileFps(v, 0.999);
                res.MedianMs = Quantile(v, 0.5);
                res.WorstMs = v[v.Length - 1];
                res.RenderedFps = 1000.0 * ft.Length / ftSum;

                // Stutters, on the frames the game rendered
                // Each swap chain on its own: beside a faster one's average, the first frames of a slower one would all be long
                double[] avg = new double[ft.Length];
                for (int from = 0, to = 0; from < ft.Length; from = to)
                {
                    while (to < ft.Length && frames[to].Part == frames[from].Part) to++;
                    double[] own = new double[to - from];
                    Array.Copy(ft, from, own, 0, own.Length);
                    MovingAverage(own).CopyTo(avg, from);
                }
                List<double> gpuTimes = new List<double>(frames.Count);
                foreach (Frame f in frames) { if (f.Gpu > 0.0) gpuTimes.Add(f.Gpu); }
                double gpuUsual = Median(gpuTimes);
                List<ZhFrameStutter> st = new List<ZhFrameStutter>();
                double stMs = 0.0;
                for (int i = 0; i < ft.Length; i++)
                {
                    if (!(ft[i] > StutterFactor * avg[i])) continue;
                    stMs += ft[i];
                    ZhFrameStutter s = new ZhFrameStutter();
                    s.FrameMs = ft[i];
                    s.UsualMs = avg[i];
                    s.StartQpc = frames[i].Start;
                    s.EndQpc = frames[i].End;
                    s.AtSec = (frames[i].Start - ws) / (perMs * 1000.0);
                    s.LongestKind = ""; s.LongestDriver = ""; s.BusiestDriver = "";
                    s.LongestCpu = -1; s.BusiestCpu = -1;
                    for (int k = Math.Max(0, i - 2); k <= i + 1 && k < frames.Count; k++) s.GpuMs = Math.Max(s.GpuMs, frames[k].Gpu);
                    s.GpuUsualMs = gpuUsual;
                    st.Add(s);
                }
                res.StutterCount = st.Count;
                res.StutterPct = 100.0 * stMs / ftSum;
                st.Sort(delegate(ZhFrameStutter x, ZhFrameStutter y) { return y.FrameMs.CompareTo(x.FrameMs); });
                if (st.Count > ZhFrameGraph.MaxStutters) st.RemoveRange(ZhFrameGraph.MaxStutters, st.Count - ZhFrameGraph.MaxStutters);
                res.Stutters = st.ToArray();

                res.PcLeftOut = OldStarts(rows, used, perMs);
                double pcSum = 0.0;
                int pcCount = 0;
                foreach (int i in used) { if (rows[i].Pc > 0.0) { pcSum += rows[i].Pc; pcCount++; } }
                if (pcCount >= 0.4 * used.Count) res.PcLatencyMs = pcSum / pcCount;

                Shown(res, rows, used, modes);
                Limits(res, frames, ws, perMs, ftSum, hags);
                res.Ok = true;

                // Extras: a problem with one of them must not cost the figures
                try { res.Graph = Graph(res, line, onScreen, ws, we, perMs); }
                catch { res.Graph = null; }
                try { res.Csv = Export(csvPath, opened, rows, used, ws, perMs); res.Detail = Detail(res.Csv, (we - ws) / (perMs * 1000.0)); }
                catch { }
            }
            catch (Exception ex)
            {
                res.Ok = false;
                res.Error = ex.Message;
            }
            return res;
        }

        // Frame generation shows as presents right behind one another: each generated frame is presented within a moment of a
        // rendered one, so the gaps alternate between almost nothing and a whole frame. "Almost nothing" is under 2 ms (as
        // 99.9% of them are in real recordings, at any FPS) and under a fifth of the usual gap: the one that half of the
        // time goes to, or to longer ones, so neither long pauses nor thousands of loading-screen frames decide it. It counts
        // as on when such frames fill at least 40% of the time. A loading screen at thousands of FPS isn't taken for it,
        // because its rows of tiny gaps are far longer than frame generation makes them.
        static bool Generated(List<Fr> rows, List<int> used, double perMs, double total, out double tinyMs)
        {
            double[] gaps = new double[used.Count];
            for (int i = 0; i < gaps.Length; i++) gaps[i] = (rows[used[i]].P - rows[used[i] - 1].P) / perMs;
            double[] byLength = (double[])gaps.Clone();
            Array.Sort(byLength);
            double usual = 0.0, coveredMs = 0.0;
            for (int i = byLength.Length - 1; i >= 0 && coveredMs < 0.5 * total; i--) { usual = byLength[i]; coveredMs += usual; }
            tinyMs = Math.Min(2.0, 0.2 * usual);
            int inRow = 0;
            double groupMs = 0.0, generatedMs = 0.0;
            foreach (double g in gaps)
            {
                groupMs += g;
                if (g < tinyMs) { inRow++; continue; }
                if (inRow >= 1 && inRow <= MaxGenerated) generatedMs += groupMs;
                inRow = 0;
                groupMs = 0.0;
            }
            return used.Count >= 60 && generatedMs >= 0.4 * total;
        }

        // The frames the game rendered: every present, or with frame generation each group of presents as one
        static List<Frame> Rendered(List<Fr> rows, List<int> used, double perMs, bool frameGen, double tinyMs)
        {
            List<Frame> frames = new List<Frame>(used.Count);
            Frame cur = new Frame();
            cur.Start = rows[used[0] - 1].P;
            long last = cur.Start;
            int inRow = 0, pcs = 0;
            foreach (int i in used)
            {
                long a = rows[i - 1].P, b = rows[i].P;
                if (a != last) { cur = new Frame(); cur.Start = a; inRow = 0; pcs = 0; }
                cur.Gpu += rows[i].Gpu;
                cur.Cpu += rows[i].Cpu;
                cur.Wait += rows[i].Wait;
                if (rows[i].Pc > 0.0) { cur.Pc += rows[i].Pc; pcs++; }
                cur.Sync = Math.Max(cur.Sync, rows[i].Sync);
                cur.Part = rows[i].Part;
                last = b;
                if (frameGen && (b - a) / perMs < tinyMs && ++inRow <= MaxGenerated) continue;
                inRow = 0;
                cur.End = b;
                cur.Ms = (b - cur.Start) / perMs;
                if (pcs > 1) cur.Pc /= pcs;
                frames.Add(cur);
                cur = new Frame();
                cur.Start = b;
                pcs = 0;
            }
            return frames;
        }

        // PresentMon gives a frame that the game didn't mark the last simulation start it knows, however old that is. Right for
        // generated frames, which are a few ms behind. But markers also stop for a while, as in a menu where the game switches
        // frame generation off, or come only with NVIDIA's test clicks, 100 to 300 ms apart: then the latency grows from frame
        // to frame. So once a start is over 80 ms old, the frames that borrowed it don't count. Frames with the same start have
        // the same time on the screen minus latency. True: with too few frames left there is no figure, and no frame has one. So it is
        // for a game that begins to report it late in the check. Not when the frames only weren't shown: that isn't the game's fault.
        static bool OldStarts(List<Fr> rows, List<int> used, double perMs)
        {
            int n = 0;
            long last = 0;
            double before = double.NaN, firstAge = 0.0;
            bool late = false, first = true;
            List<int> same = new List<int>(), old = new List<int>();
            for (int k = 0; k < used.Count; k++)
            {
                int i = used[k];
                Fr f = rows[i];
                if (k > 0 && i - 1 != used[k - 1]) first = true;
                if (!(f.Pc > 0.0) || f.D <= 0) continue;
                n++;
                // age: how old its start is when it is presented (with the clicks' part)
                double start = (f.D - rows[used[0]].P) / perMs - f.Pc, age = f.Pc - (f.D - f.P) / perMs;
                bool own = !(Math.Abs(start - before) < 0.01);
                if (own)
                {
                    // The first one after frames that don't count had an old start already: the next one's is over 80 ms younger
                    if (firstAge - age > 80.0) { late = true; old.AddRange(same); }
                    // The time since the start before a pause isn't one frame's (SteadyLatency goes by it)
                    if (late || first && f.Sim > 80.0) { f.Sim = 0.0; rows[i] = f; }
                    before = start; last = f.P; late = false; firstAge = first ? age : 0.0; same.Clear();
                }
                // The first one after frames that don't count can have borrowed its start from one of those
                if (!own || first) same.Add(i);
                first = false;
                if ((f.P - last) / perMs > 80.0) late = true;
                if (late) { old.AddRange(same); same.Clear(); }
            }
            double need = 0.4 * used.Count;
            int shown = 0;
            foreach (int i in used) { if (rows[i].D > 0) shown++; }
            bool few = old.Count > 0 && n - old.Count < need, fromStart = n > 0 && n < need && (shown >= need || n < 0.4 * shown);
            foreach (int i in few || fromStart ? used : old) { Fr f = rows[i]; f.Pc = 0.0; rows[i] = f; }
            return few && n >= need || fromStart;
        }

        // Takes the chance out of the frames' PC latency. PresentMon's figure has two parts: how long NVIDIA's test clicks
        // waited until the game started on its next frame (a moving average of the last ones), and that frame's way to the
        // screen. The clicks come at random moments, 3 to 10 a second: one that has just missed a frame waits for nearly a
        // whole one, the next one hardly at all. So the first part wanders by a few ms while nothing changes in the game.
        // It only changes with a new click, so the times between the frames' starts tell it apart. Every frame gets the
        // average wait instead, half the time since the game started on the frame before. The run's average stays the same.
        // Where the parts don't add up, the figures stay as PresentMon wrote them.
        static void SteadyLatency(List<Fr> rows, List<int> used, long zero, double perMs)
        {
            int n = used.Count, clicks = 0, last = -1;
            double[] waited = new double[n], half = new double[n];
            List<int> from = new List<int>(); // the stretches that belong together
            double began = 0.0, gap = 0.0, seconds = 0.0;
            for (int k = 0; k < n; k++)
            {
                Fr f = rows[used[k]];
                if (k == 0 || used[k] - 1 != used[k - 1]) { from.Add(k); began = 0.0; gap = 0.0; last = -1; }
                if (f.Sim > 0.0) { began += f.Sim; gap = f.Sim; }
                seconds += (f.P - rows[used[k] - 1].P) / (perMs * 1000.0);
                waited[k] = double.NaN;
                if (!(f.Pc > 0.0) || f.D <= 0 || !(gap > 0.0)) continue;
                waited[k] = f.Pc - (f.D - zero) / perMs + began;
                half[k] = 0.5 * gap;
                if (last >= 0)
                {
                    // A click counts for a tenth, so a bigger step is a frame whose start isn't in the file: it is made up for
                    double step = waited[k] - waited[last];
                    if (Math.Abs(step) > 0.25 * gap + 0.1) { began -= step; waited[k] = waited[last]; }
                    if (Math.Abs(step) > 0.02) clicks++;
                }
                last = k;
            }
            if (clicks > 12.0 * seconds + 3.0) return;
            from.Add(n);
            for (int s = 0; s + 1 < from.Count; s++)
            {
                double wait = 0.0, usual = 0.0;
                int m = 0;
                for (int k = from[s]; k < from[s + 1]; k++) { if (!double.IsNaN(waited[k])) { wait += waited[k]; usual += half[k]; m++; } }
                for (int k = from[s]; k < from[s + 1]; k++)
                {
                    if (double.IsNaN(waited[k])) continue;
                    Fr f = rows[used[k]];
                    f.Pc = Math.Max(0.01, f.Pc - (waited[k] - wait / m) + (half[k] - usual / m));
                    rows[used[k]] = f;
                }
            }
        }

        // A run's counted frames for the graph's lanes and the charts, from its CSV file (Export; ZeroHook.ps1 puts lines that
        // start with // before it). seconds: the measured ones. null when it isn't such a file.
        public static ZhFrameDetail Detail(byte[] csv, double seconds)
        {
            if (csv == null || !(seconds > 0.0) || seconds > 36000.0) return null;
            const double PerMs = 10000.0; // the file has its times in steps of 0.0001 ms
            const long Zero = 1000000000L;
            List<Fr> rows = new List<Fr>();
            List<int> used = new List<int>();
            List<Span> parts = new List<Span>(); // the stretches without a gap
            double total = 0.0, wayGame = 0.0, wayGpu = 0.0, wayScreen = 0.0;
            int ways = 0;
            double lagGame = 0.0, lagGpu = 0.0, lagScreen = 0.0, queue = 0.0;
            int lags = 0;
            bool hasDone, hasSim;
            using (StreamReader rd = new StreamReader(new MemoryStream(csv), Encoding.UTF8, true, 65536))
            {
                string line = rd.ReadLine();
                while (line != null && line.StartsWith("//", StringComparison.Ordinal)) line = rd.ReadLine();
                if (line == null) return null;
                string[] names = line.Split(',');
                Dictionary<string, int> map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < names.Length; i++) { string n = names[i].Trim(); if (n.Length > 0 && !map.ContainsKey(n)) map[n] = i; }
                int cAt = Col(map, "TimeInSeconds"), cMs = Col(map, "MsBetweenPresents"), cShown = Col(map, "MsUntilDisplayed");
                int cCpu = Col(map, "MsCPUBusy", "CPUBusy"), cGpu = Col(map, "MsGPUBusy", "GPUBusy"), cPc = Col(map, "MsPCLatency"), cDone = Col(map, "MsRenderPresentLatency"), cSim = Col(map, "MsBetweenSimulationStart");
                int cBegan = Col(map, "MsGPULatency", "GPULatency");
                if (cAt < 0 || cMs < 0) return null;
                hasDone = cDone >= 0;
                hasSim = cSim >= 0;
                int[] cut = new int[names.Length + 16];
                while ((line = rd.ReadLine()) != null && used.Count < MaxRows)
                {
                    int n = Cuts(line, cut);
                    if (n + 1 != names.Length) continue;
                    double at = Num(Field(line, cut, n, cAt)), ms = Num(Field(line, cut, n, cMs));
                    if (!(at >= 0.0) || at > 36000.0 || !(ms > 0.0) || ms > 3.6e7) continue;
                    Fr f = new Fr();
                    f.P = Zero + (long)Math.Round(at * 1000.0 * PerMs);
                    long before = f.P - Math.Max(1L, (long)Math.Round(ms * PerMs));
                    if (rows.Count == 0 || Math.Abs(rows[rows.Count - 1].P - before) > 5L)
                    {
                        // The first frame, or the first one after a stretch that didn't count: the present before it
                        Fr b = new Fr();
                        b.P = before;
                        rows.Add(b);
                        Span part = new Span();
                        part.Start = before;
                        parts.Add(part);
                    }
                    double shown = TimeMs(line, cut, n, cShown);
                    if (shown > 0.0) f.D = f.P + (long)Math.Round(shown * PerMs);
                    f.Cpu = TimeMs(line, cut, n, cCpu);
                    f.Gpu = TimeMs(line, cut, n, cGpu);
                    f.Pc = TimeMs(line, cut, n, cPc);
                    f.Sim = TimeMs(line, cut, n, cSim);
                    double ready = TimeMs(line, cut, n, cDone);
                    f.Done = Math.Min(ready, shown);
                    if (f.Cpu > 0.0 && f.Gpu > 0.0 && shown > 0.0 && ready > 0.0)
                    {
                        // MsGPULatency counts from the start of the CPU's work, so that part comes off for the queue
                        ready = Math.Min(ready, shown);
                        lagGame += f.Cpu;
                        lagGpu += ready;
                        lagScreen += shown - ready;
                        queue += Math.Max(0.0, TimeMs(line, cut, n, cBegan) - f.Cpu);
                        lags++;
                    }
                    Span open = parts[parts.Count - 1];
                    open.End = Math.Max(open.End, Math.Max(f.P, f.D));
                    parts[parts.Count - 1] = open;
                    total += (f.P - rows[rows.Count - 1].P) / PerMs;
                    used.Add(rows.Count);
                    rows.Add(f);
                }
            }
            if (used.Count < 2) return null;
            for (int i = 0; i + 1 < parts.Count; i++) { Span s = parts[i]; s.End = Math.Min(s.End, parts[i + 1].Start); parts[i] = s; }
            OldStarts(rows, used, PerMs);
            foreach (int i in used)
            {
                Fr f = rows[i];
                double shown = (f.D - f.P) / PerMs;
                if (!(f.Pc > 0.0) || f.D <= 0 || f.Pc < shown) continue;
                wayGame += f.Pc - shown;
                wayGpu += f.Done;
                wayScreen += shown - f.Done;
                ways++;
            }
            if (hasSim) SteadyLatency(rows, used, Zero, PerMs);

            ZhFrameDetail res = new ZhFrameDetail();
            double tinyMs;
            res.Seconds = seconds;
            res.FrameGen = Generated(rows, used, PerMs, total, out tinyMs);
            List<Frame> frames = Rendered(rows, used, PerMs, res.FrameGen, tinyMs);
            List<Span> shownLine = ShownSpans(rows, used, Zero, parts, parts.Count > 1);
            res.HasDisp = shownLine != null && shownLine.Count >= 30;
            res.OnScreen = res.FrameGen && res.HasDisp;
            int k = frames.Count;
            res.FrameAt = new double[k];
            res.FrameMs = new double[k];
            res.CpuMs = new double[k];
            res.GpuMs = new double[k];
            res.PcMs = new double[k];
            for (int i = 0; i < k; i++)
            {
                res.FrameAt[i] = (frames[i].Start - Zero) / (PerMs * 1000.0);
                res.FrameMs[i] = frames[i].Ms;
                res.CpuMs[i] = frames[i].Cpu;
                res.GpuMs[i] = frames[i].Gpu;
                res.PcMs[i] = frames[i].Pc;
                res.HasGpu |= frames[i].Gpu > 0.0;
                res.HasPc |= frames[i].Pc > 0.0;
            }
            if (res.HasDisp)
            {
                res.DispAt = new double[shownLine.Count];
                res.DispMs = new double[shownLine.Count];
                for (int i = 0; i < shownLine.Count; i++)
                {
                    res.DispAt[i] = (shownLine[i].Start - Zero) / (PerMs * 1000.0);
                    res.DispMs[i] = (shownLine[i].End - shownLine[i].Start) / PerMs;
                }
            }
            if (res.OnScreen) { res.LineAt = res.DispAt; res.LineMs = res.DispMs; }
            else { res.LineAt = res.FrameAt; res.LineMs = res.FrameMs; }
            double[] sorted = (double[])res.LineMs.Clone();
            Array.Sort(sorted);
            double lineSum = 0.0;
            for (int i = 0; i < sorted.Length; i++) lineSum += sorted[i];
            if (lineSum > 0.0) res.AvgFps = 1000.0 * sorted.Length / lineSum;
            res.Low1Fps = LowFps(sorted, 0.99);
            res.Low01Fps = LowFps(sorted, 0.999);
            res.P95Fps = PercentileFps(sorted, 0.05);
            res.P1Fps = PercentileFps(sorted, 0.99);
            res.P01Fps = PercentileFps(sorted, 0.999);
            double renSum = 0.0;
            for (int i = 0; i < res.FrameMs.Length; i++) renSum += res.FrameMs[i];
            if (renSum > 0.0) res.RenderedFps = 1000.0 * res.FrameMs.Length / renSum;
            res.MedianMs = Quantile(sorted, 0.5);
            res.MaxMs = sorted[sorted.Length - 1];
            if (res.HasPc)
            {
                double[] pcs = Array.FindAll(res.PcMs, delegate(double v) { return v > 0.0; });
                Array.Sort(pcs);
                res.PcMedianMs = Quantile(pcs, 0.5);
            }
            if (ways > 0 && ways >= 0.4 * used.Count)
            {
                res.WayGameMs = wayGame / ways;
                res.WayGpuMs = hasDone ? wayGpu / ways : 0.0;
                res.WayScreenMs = wayScreen / ways;
            }
            if (!res.FrameGen && lags > 0 && lags >= 0.4 * used.Count)
            {
                res.LagGameMs = lagGame / lags;
                res.LagGpuMs = lagGpu / lags;
                res.LagScreenMs = lagScreen / lags;
                res.QueueMs = queue / lags;
            }
            return res;
        }

        // From one counted frame reaching the screen to the next one
        static List<Span> ShownSpans(List<Fr> rows, List<int> used, long ws, List<Span> front, bool useFront)
        {
            List<long> at = new List<long>(used.Count);
            foreach (int i in used) { if (rows[i].D > 0) at.Add(rows[i].D); }
            at.Sort();
            List<Span> gaps = new List<Span>(at.Count);
            for (int i = 1; i < at.Count; i++)
            {
                Span s = new Span();
                s.Start = at[i - 1];
                s.End = at[i];
                if (s.Start < ws || s.End <= s.Start) continue;
                if (useFront && !Inside(front, s.Start, s.End)) continue;
                gaps.Add(s);
            }
            return gaps;
        }

        static ZhFrameGraph Graph(ZhFrameResult res, List<Span> line, bool onScreen, long ws, long we, double perMs)
        {
            ZhFrameGraph g = new ZhFrameGraph();
            double ticks = we - ws;
            int n = ZhFrameGraph.MaxColumns;
            g.Seconds = ticks / (perMs * 1000.0);
            g.MedianMs = res.MedianMs;
            g.MaxMs = res.WorstMs;
            g.OnScreen = onScreen;
            g.Low = new double[n];
            g.High = new double[n];
            foreach (Span s in line)
            {
                double ms = (s.End - s.Start) / perMs;
                int last = ZhFrameGraph.ColumnOf((s.End - ws) / ticks, n);
                for (int c = ZhFrameGraph.ColumnOf((s.Start - ws) / ticks, n); c <= last; c++)
                {
                    if (g.Low[c] == 0.0 || ms < g.Low[c]) g.Low[c] = ms;
                    if (ms > g.High[c]) g.High[c] = ms;
                }
            }
            int k = res.Stutters.Length;
            g.StutterCount = res.StutterCount;
            g.StutterAt = new double[k];
            g.StutterMs = new double[k];
            g.StutterUsual = new double[k];
            g.StutterHit = new bool[k];
            for (int i = 0; i < k; i++)
            {
                g.StutterAt[i] = Math.Max(0.0, res.Stutters[i].AtSec);
                g.StutterMs[i] = res.Stutters[i].FrameMs;
                g.StutterUsual[i] = res.Stutters[i].UsualMs;
            }
            return g;
        }

        // How the frames got to the screen: the present modes, VSync (the sync interval) and tearing
        static void Shown(ZhFrameResult res, List<Fr> rows, List<int> used, List<string> modes)
        {
            int[] byMode = new int[modes.Count];
            int tear = 0, missing = 0, known = 0;
            Dictionary<int, int> bySync = new Dictionary<int, int>();
            foreach (int i in used)
            {
                Fr f = rows[i];
                byMode[f.Mode]++;
                if (f.Tear) tear++;
                if (f.D > 0) known++; else missing++;
                int n;
                bySync[f.Sync] = bySync.TryGetValue(f.Sync, out n) ? n + 1 : 1;
            }
            int first = -1, second = -1;
            for (int m = 0; m < byMode.Length; m++)
            {
                if (byMode[m] == 0) continue;
                if (first < 0 || byMode[m] > byMode[first]) { second = first; first = m; }
                else if (second < 0 || byMode[m] > byMode[second]) second = m;
            }
            if (first >= 0) { res.PresentMode = modes[first]; res.PresentModePct = 100.0 * byMode[first] / used.Count; }
            if (second >= 0) { res.PresentMode2 = modes[second]; res.PresentMode2Pct = 100.0 * byMode[second] / used.Count; }
            res.Tearing = tear * 2 > used.Count;
            if (known > 0) res.NotShownPct = 100.0 * missing / used.Count;
            int most = 0;
            foreach (KeyValuePair<int, int> kv in bySync) { if (kv.Value > most) { most = kv.Value; res.SyncInterval = kv.Key; } }
        }

        // What set the pace, decided for each second (half second in a short recording):
        // - FPS cap or VSync: the FPS stay the same from second to second (FindCaps) while the GPU isn't busy all the time;
        //   or the game waits in its Present calls while the GPU has time. It counts as VSync when the frames were
        //   presented with a sync interval.
        // - GPU: the GPU was busy at least 90% of the time. With Hardware-accelerated GPU scheduling, GPU times can read
        //   about 0.5 ms per frame too high, so without that half millisecond it must still be 90%, or the game must have
        //   waited for the GPU in its Present calls; otherwise it counts as "maybe" (GpuMaybePct). So does a GPU that was
        //   busy 85 to 90% of the time while the game waited in its Present calls: a CPU limit has no such waiting.
        // - CPU: the rest.
        static void Limits(ZhFrameResult res, List<Frame> frames, long ws, double perMs, double total, bool hags)
        {
            double gpuAll = 0.0;
            foreach (Frame f in frames) gpuAll += f.Gpu;
            bool hasGpu = gpuAll > 0.0;
            if (hasGpu) res.GpuBusyPct = Math.Min(100.0, 100.0 * gpuAll / total);

            double len = total >= 8000.0 ? 1000.0 : 500.0;
            SortedDictionary<int, Slice> map = new SortedDictionary<int, Slice>();
            foreach (Frame f in frames)
            {
                double a = (f.Start - ws) / perMs, b = (f.End - ws) / perMs;
                int w0 = (int)Math.Floor(a / len), w1 = (int)Math.Floor(b / len);
                for (int w = w0; w <= w1; w++)
                {
                    double part = Math.Min(b, (w + 1) * len) - Math.Max(a, w * len);
                    if (part <= 0.0) continue;
                    Slice s;
                    if (!map.TryGetValue(w, out s)) { s = new Slice(); map[w] = s; }
                    double share = part / f.Ms;
                    s.Ms += part;
                    s.Count += share;
                    s.Gpu += share * f.Gpu;
                    s.Wait += share * f.Wait;
                    if (f.Sync >= 1) s.SyncMs += part;
                    if (w == w1) s.Frames.Add(f.Ms);
                }
            }

            List<KeyValuePair<int, Slice>> all = new List<KeyValuePair<int, Slice>>();
            foreach (KeyValuePair<int, Slice> kv in map) { if (kv.Value.Ms >= 0.6 * len) all.Add(kv); }
            if (all.Count == 0) return;
            foreach (KeyValuePair<int, Slice> kv in all) kv.Value.Rate = 1000.0 * kv.Value.Count / kv.Value.Ms;
            // A cap can keep the GPU nearly busy, so the seconds with the GPU under 97% are looked at first; when they show
            // no cap, only the ones where it had time to spare
            if (!FindCaps(res, all, 0.97, len)) FindCaps(res, all, 0.9, len);
            foreach (KeyValuePair<int, Slice> kv in all) { if (kv.Value.Kind == '-') kv.Value.Kind = '?'; }

            double gMs = 0.0, mMs = 0.0, cMs = 0.0, vMs = 0.0, pMs = 0.0, sumMs = 0.0;
            foreach (KeyValuePair<int, Slice> kv in all)
            {
                Slice s = kv.Value;
                double g = s.Gpu / s.Ms, w = s.Wait / s.Ms;
                if (s.Kind == '?' && hasGpu && g >= 0.9)
                {
                    bool sure = !hags || w >= 0.1 || (s.Gpu - 0.5 * s.Count) / s.Ms >= 0.9;
                    s.Kind = sure ? 'G' : 'g';
                }
                else if (s.Kind == '?' && hasGpu && g >= 0.85 && w >= 0.25)
                    s.Kind = 'g';
                else if (s.Kind == '?' && w >= 0.25)
                    s.Kind = s.SyncMs >= 0.8 * s.Ms ? 'V' : 'C';
                sumMs += s.Ms;
                if (s.Kind == 'G') gMs += s.Ms;
                else if (s.Kind == 'g') mMs += s.Ms;
                else if (s.Kind == 'C') cMs += s.Ms;
                else if (s.Kind == 'V') vMs += s.Ms;
                else pMs += s.Ms;
            }
            res.GpuPct = 100.0 * gMs / sumMs;
            res.GpuMaybePct = 100.0 * mMs / sumMs;
            res.CapPct = 100.0 * cMs / sumMs;
            res.VsyncPct = 100.0 * vMs / sumMs;
            res.CpuPct = hasGpu ? 100.0 * pMs / sumMs : 0.0;
            if (res.GpuPct + res.GpuMaybePct >= 65.0) res.Limit = res.GpuPct >= res.GpuMaybePct ? "GPU" : "GPU?";
            else if (res.CapPct + res.VsyncPct >= 65.0) res.Limit = res.VsyncPct > res.CapPct ? "VSYNC" : "CAP";
            else if (res.CpuPct >= 65.0) res.Limit = "CPU";
            else if (hasGpu) res.Limit = "MIXED";
        }

        // Finds one or two FPS caps (a menu's and the game's) among the seconds with the GPU busy less than the given share,
        // and marks the seconds at them. A limiter makes up for a long frame with a short one, so a capped game's FPS hardly
        // move from one second to the next: by 0.03 to 0.2% in real recordings, the others by 0.33% and up. They must also
        // move less than frames this uneven would by chance, or the frames must be almost all equally long.
        static bool FindCaps(ZhFrameResult res, List<KeyValuePair<int, Slice>> all, double gpuBelow, double len)
        {
            List<KeyValuePair<int, Slice>> rest = new List<KeyValuePair<int, Slice>>();
            foreach (KeyValuePair<int, Slice> kv in all) { if (kv.Value.Kind == '?' && kv.Value.Gpu < gpuBelow * kv.Value.Ms) rest.Add(kv); }
            List<double> spread = new List<double>(), chance = new List<double>(), steps = new List<double>();
            for (int i = 0; i < rest.Count; i++)
            {
                Slice s = rest[i].Value;
                if (s.Frames.Count >= 8)
                {
                    double[] a = s.Frames.ToArray();
                    Array.Sort(a);
                    double iqr = (Quantile(a, 0.75) - Quantile(a, 0.25)) / Quantile(a, 0.5);
                    spread.Add(iqr);
                    chance.Add(iqr / 1.349 / Math.Sqrt(s.Count));
                }
                if (i > 0 && rest[i].Key == rest[i - 1].Key + 1)
                    steps.Add(Math.Abs(s.Rate - rest[i - 1].Value.Rate) * 2.0 / (s.Rate + rest[i - 1].Value.Rate));
            }
            if (steps.Count < 3 || spread.Count < 3) return false;
            // The FPS' own spread, from the typical step between two seconds (half seconds vary twice as much)
            double unit = 1000.0 / len, own = Median(steps) / 0.954;
            if (own > 0.003 * unit || (own > 0.6 * Median(chance) && Median(spread) > 0.025)) return false;
            int caps = 0;
            for (int round = 0; round < 6 && caps < 3; round++)
            {
                // The value with the most seconds within 0.3%. They must be most of the ones within 1% (which count as capped
                // as well): FPS that only drift slowly, as in a quiet scene, don't gather around one value like that
                double at = 0.0;
                int most = 0, around = 0;
                foreach (KeyValuePair<int, Slice> c in rest)
                {
                    if (c.Value.Kind != '?') continue;
                    int close = 0, near = 0;
                    foreach (KeyValuePair<int, Slice> o in rest)
                    {
                        if (o.Value.Kind != '?') continue;
                        double off = Math.Abs(o.Value.Rate - c.Value.Rate) / c.Value.Rate;
                        if (off <= 0.003 * unit) close++;
                        if (off <= 0.01 * unit) near++;
                    }
                    if (close > most) { most = close; around = near; at = c.Value.Rate; }
                }
                if (around < 3 || around < 0.15 * all.Count || most < 0.7 * around) break;
                List<Slice> same = new List<Slice>();
                foreach (KeyValuePair<int, Slice> o in rest) { if (o.Value.Kind == '?' && Math.Abs(o.Value.Rate - at) <= 0.01 * unit * at) same.Add(o.Value); }
                // FPS as even as these can also be a quiet scene: its seconds are put aside, and another value can still be a cap
                if (FollowsGpu(same, len)) { foreach (Slice s in same) s.Kind = '-'; continue; }
                List<double> rates = new List<double>();
                foreach (Slice s in same)
                {
                    s.Kind = s.SyncMs >= 0.8 * s.Ms ? 'V' : 'C';
                    rates.Add(s.Rate);
                }
                caps++;
                if (caps == 1) res.CapFps = Median(rates);
                else if (caps == 2) res.CapFps2 = Median(rates);
            }
            return caps > 0;
        }

        // Whether the GPU set the pace in these seconds, although their FPS are as even as at a cap: a scene in which hardly anything
        // moves, as when the player stands still. At a cap the frames stay equally long however long the GPU needs for them (slope
        // -0.02 to 0.01 in twelve real recordings, two of them of a still scene), at the GPU's limit they get longer with it (0.75 to
        // 1.36 in still scenes of 15 and 30 s). The order of the seconds has to say it too, and so do the others without the one that says
        // it the loudest: at a cap, a single hitch makes both longer.
        // From 10 seconds on: a few of them say nothing.
        static bool FollowsGpu(List<Slice> same, double len)
        {
            int n = same.Count;
            if (n * len < 10000.0) return false;
            double[] frame = new double[n], gpu = new double[n];
            List<double> busy = new List<double>(n);
            for (int i = 0; i < n; i++)
            {
                frame[i] = same[i].Ms / same[i].Count;
                gpu[i] = same[i].Gpu / same[i].Count;
                busy.Add(same[i].Gpu / same[i].Ms);
            }
            if (Median(busy) < 0.85) return false;
            double slope, unused, together = Correlation(gpu, frame, out slope);
            if (slope < 0.5 || slope > 2.0 || together < 0.6 || Correlation(Ranks(gpu), Ranks(frame), out unused) < 0.4) return false;
            double gpuMean = 0.0, frameMean = 0.0, most = double.NegativeInfinity;
            int loudest = 0;
            for (int i = 0; i < n; i++) { gpuMean += gpu[i] / n; frameMean += frame[i] / n; }
            for (int i = 0; i < n; i++)
            {
                double says = (gpu[i] - gpuMean) * (frame[i] - frameMean);
                if (says > most) { most = says; loudest = i; }
            }
            double[] gpuRest = new double[n - 1], frameRest = new double[n - 1];
            for (int i = 0, k = 0; i < n; i++)
            {
                if (i == loudest) continue;
                gpuRest[k] = gpu[i];
                frameRest[k++] = frame[i];
            }
            // Only the slope: in real still scenes the rest is often too even for a clear correlation (2 of 14 would be called a cap)
            Correlation(gpuRest, frameRest, out slope);
            return slope >= 0.5 && slope <= 2.0;
        }

        // How much two series move together (Pearson), and the slope of the second over the first. 0 when the first one hardly moves
        static double Correlation(double[] x, double[] y, out double slope)
        {
            int n = x.Length;
            double mx = 0.0, my = 0.0, xx = 0.0, yy = 0.0, xy = 0.0;
            for (int i = 0; i < n; i++) { mx += x[i] / n; my += y[i] / n; }
            for (int i = 0; i < n; i++) { double a = x[i] - mx, b = y[i] - my; xx += a * a; yy += b * b; xy += a * b; }
            slope = 0.0;
            if (xx <= 1e-8 * mx * mx * n || yy <= 0.0) return 0.0;
            slope = xy / xx;
            return xy / Math.Sqrt(xx * yy);
        }

        // 1 for the smallest value, and so on; equal ones share their places
        static double[] Ranks(double[] v)
        {
            double[] r = new double[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                int less = 0, equal = 0;
                foreach (double o in v) { if (o < v[i]) less++; else if (o == v[i]) equal++; }
                r[i] = less + 0.5 * (equal + 1);
            }
            return r;
        }
    }

    // One key combination that works while another program is in front, to start and end a check from inside a game.
    // Windows itself tells this class's own thread (RegisterHotKey): no keyboard hook, and nothing in the game. The
    // thread passes it on to the window's thread.
    public static class ZhHotkey
    {
        [StructLayout(LayoutKind.Sequential)]
        struct MSG { public IntPtr Window; public uint Message; public IntPtr W; public IntPtr L; public uint Time; public int X; public int Y; public uint Reserved; }

        [DllImport("user32.dll", SetLastError = true)]
        static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);
        [DllImport("user32.dll")]
        static extern bool UnregisterHotKey(IntPtr window, int id);
        [DllImport("user32.dll")]
        static extern int GetMessageW(out MSG message, IntPtr window, uint first, uint last);
        [DllImport("user32.dll")]
        static extern bool PeekMessageW(out MSG message, IntPtr window, uint first, uint last, uint remove);
        [DllImport("user32.dll")]
        static extern bool PostThreadMessageW(uint threadId, uint message, IntPtr w, IntPtr l);
        [DllImport("kernel32.dll")]
        static extern uint GetCurrentThreadId();
        // False for the main window while a dialog is open over it: Windows doesn't let it take any input then
        [DllImport("user32.dll")]
        public static extern bool IsWindowEnabled(IntPtr window);

        static readonly object sync = new object();
        static Thread thread;
        static uint threadId;

        public static bool IsSet { get { lock (sync) { return thread != null; } } }

        // modifiers: 1 Alt, 2 Ctrl, 4 Shift. key: the virtual-key code. "" when it works from now on, "used" when another
        // program has this combination, otherwise what went wrong. The one set before ends first.
        public static string Set(uint modifiers, uint key, SynchronizationContext window, SendOrPostCallback pressed)
        {
            lock (sync)
            {
                End();
                string problem = "";
                uint id = 0;
                bool late = false, done; // late: nobody waits for the thread any more, so it must not keep the keys
                using (ManualResetEvent ready = new ManualResetEvent(false))
                {
                    Thread t = new Thread(delegate()
                    {
                        MSG m;
                        PeekMessageW(out m, IntPtr.Zero, 0, 0, 0); // gives the thread its message queue
                        id = GetCurrentThreadId();
                        // 0x4000: a key that is held down counts once
                        bool ok = RegisterHotKey(IntPtr.Zero, 1, modifiers | 0x4000u, key);
                        int code = ok ? 0 : Marshal.GetLastWin32Error();
                        problem = ok ? "" : (code == 1409 ? "used" : new System.ComponentModel.Win32Exception(code).Message);
                        try { ready.Set(); } catch { }
                        if (!ok) return;
                        while (!late && GetMessageW(out m, IntPtr.Zero, 0, 0) > 0)
                        {
                            if (m.Message != 0x0312) continue;
                            try { window.Post(pressed, null); } catch { }
                        }
                        UnregisterHotKey(IntPtr.Zero, 1);
                    });
                    t.IsBackground = true;
                    t.Start();
                    done = ready.WaitOne(3000);
                    if (!done)
                    {
                        late = true;
                        Thread.MemoryBarrier();
                        if (id != 0) PostThreadMessageW(id, 0x0012, IntPtr.Zero, IntPtr.Zero);
                    }
                    else if (problem.Length == 0) { thread = t; threadId = id; }
                }
                return done ? problem : "it took too long";
            }
        }

        public static void Clear() { lock (sync) { End(); } }

        static void End()
        {
            if (thread == null) return;
            PostThreadMessageW(threadId, 0x0012, IntPtr.Zero, IntPtr.Zero); // WM_QUIT
            thread.Join(2000);
            thread = null;
        }
    }
}

// --- 7. SecNative (Handle-safe ACLs, Registry REG_LINK checks, Admin ownership checks, Handle-safe Cache Cleaner, 8.3 Expansion) ---
namespace ZeroHook
{
    public sealed class CacheCleanResult
    {
        public int DeletedFiles;
        public long FreedBytes;
        public int SkippedFiles;
        public int SkippedUnsafe;
        public bool AbortedRootUnsafe;
    }

    // What is in one cache folder. Moved: the folder is there, but a link leads to it, so it is left alone.
    public sealed class CacheFolderInfo
    {
        public bool Exists;
        public bool Moved;
        public int Files;
        public long Bytes;
    }

    // DirectX shader caches whose program is gone
    public sealed class GoneCacheInfo
    {
        public int Caches;
        public int Files;
        public long Bytes;
        public string[] Programs = new string[0];
    }

    // Several mods use the same file names (version.dll, winmm.dll, dxgi.dll ...). Most of them say in their product name which one they
    // are. For these few it takes a closer look at the file.
    public static class ModFileNative
    {
        // What it is, a text that is in its file, and what lies beside the file (one of these files or folders). Neither is enough alone: two
        // such mods can lie in one folder.
        static readonly string[][] Signs = new string[][] {
            new string[] { "DLSSGMod", "dlssg_sm86", "dlssg_sm86.ini", "dlssg_sm86" },
            new string[] { "ANR", "anr.ini", "anr" },
            new string[] { "bitfix", "bitfix", "bitfix" },
            new string[] { "asi", ".asi", "*.asi", "scripts\\*.asi", "plugins\\*.asi" }
        };
        const int Most = 16 * 1024 * 1024;   // none of these mods is as big
        static readonly Dictionary<string, string> texts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        // The version as Windows notes it when a program crashes: the four numbers. The text beside them is the maker's, "v1.2.3" or nothing
        // at all. "" when the file can't be read.
        public static string FixedVersion(string path)
        {
            try
            {
                System.Diagnostics.FileVersionInfo v = System.Diagnostics.FileVersionInfo.GetVersionInfo(path);
                return v.FileMajorPart + "." + v.FileMinorPart + "." + v.FileBuildPart + "." + v.FilePrivatePart;
            }
            catch { return ""; }
        }

        // "" for a file that is none of them. "?" when only its text can tell and it hasn't been read yet: with readText it is read, once for
        // each path, size and time. That has no place on the window's thread.
        public static string Look(string path, bool readText)
        {
            try
            {
                System.Diagnostics.FileVersionInfo v = System.Diagnostics.FileVersionInfo.GetVersionInfo(path);
                // MFG Unlock is built on ReShade's code and has its product name, description and file name. Only this line is its own.
                if (("" + v.ProductVersion).IndexOf("MFG Unlock core", StringComparison.OrdinalIgnoreCase) >= 0) return "MFGUnlock";
                if (("" + v.ProductName + v.FileDescription + v.OriginalFilename).Trim().Length > 0) return "";
                // Any program can write a path into Windows' log, and most games' folders. ZeroHook has administrator rights: it follows no link
                // to a share or to a place that is closed to others.
                if (SecNative.HasUnsafeReparsePointInChain(path)) return "";
                string folder = Path.GetDirectoryName(path), inside = null;
                bool nvngx = Path.GetFileName(path).Equals("_nvngx.dll", StringComparison.OrdinalIgnoreCase);
                foreach (string[] s in Signs)
                {
                    // ANR always has that name and the others never do. A mod's file can hold the name of another one that it looks for.
                    if ((s[0] == "ANR") != nvngx) continue;
                    bool there = false;
                    for (int i = 2; i < s.Length && !there; i++) there = IsBeside(folder + "\\" + s[i]);
                    if (!there) continue;
                    if (inside == null) inside = TextsIn(path, readText);
                    if (inside == "?") return "?";
                    if (inside.Contains("|" + s[0] + "|")) return s[0];
                }
            }
            catch { }
            return "";
        }

        static bool IsBeside(string what)
        {
            if (what.IndexOf('*') < 0) return File.Exists(what) || Directory.Exists(what);
            int cut = what.LastIndexOf('\\');
            string list = what.Substring(0, cut);
            return Directory.Exists(list) && !SecNative.IsUnsafeReparsePoint(list) && Directory.GetFiles(list, what.Substring(cut + 1)).Length > 0;
        }

        // Which of the texts are in the file: "|ANR|". "" for a big file.
        static string TextsIn(string path, bool read)
        {
            FileInfo f = new FileInfo(path);
            string key = path + "|" + f.LastWriteTimeUtc.Ticks + "|", found;
            if (!read)
            {
                if (f.Length > Most) return "";
                lock (texts) { return texts.TryGetValue(key + f.Length, out found) ? found : "?"; }
            }
            // Opened once: the size that is looked at is the size of what is read, whatever is put in its place meanwhile
            byte[] all;
            using (FileStream s = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                if (s.Length > Most) return "";
                key += s.Length;
                lock (texts) { if (texts.TryGetValue(key, out found)) return found; }
                all = new byte[(int)s.Length];
                int got = 0, more;
                while (got < all.Length && (more = s.Read(all, got, all.Length - got)) > 0) got += more;
            }
            found = "|";
            // An ASI Loader can have its text in two bytes for each letter
            foreach (string[] s in Signs) if (Has(all, s[1], 1) || (s[0] == "asi" && Has(all, s[1], 2))) found += s[0] + "|";
            lock (texts) { if (texts.Count >= 512) texts.Clear(); texts[key] = found; }
            return found;
        }

        // step: how many bytes a letter has
        static bool Has(byte[] all, string word, int step)
        {
            for (int i = 0; i <= all.Length - word.Length * step; i++)
            {
                int n = 0;
                while (n < word.Length && all[i + n * step] == word[n] && (step == 1 || all[i + n * step + 1] == 0)) n++;
                if (n == word.Length) return true;
            }
            return false;
        }
    }

    // A file in a game's folder that can be a mod's, whether the game has loaded it or not
    public sealed class BesideFile
    {
        public string Path = "";
        public string Name = "";       // as seen from that folder: "scripts\x.asi"
        public int Bits;               // 64 or 32
        public DateTime CreatedUtc;
        public bool InMain;            // in the game's main folder, while its .exe is in a folder below it
        public string LeftOut = "";    // an add-on that ReShade didn't load, by ReShade's own words: limited, off, version, missing, left
    }

    // What lies in a game's folder, for the mods that the game hasn't loaded. For the background job only. No link is followed, as in ModFileNative.
    public static class BesideNative
    {
        const long MostLog = 16 * 1024 * 1024;
        const int MostFiles = 300, MostNames = 50000;   // far more than a game's folder has

        // names: the file names that mods take. A file with another ending, such as dxgi.dll.disabled, was switched off by somebody.
        public static BesideFile[] Look(string exe, string mainFolder, string[] names, string[] loaded, DateTime startedUtc)
        {
            List<BesideFile> found = new List<BesideFile>();
            try
            {
                string folder = Path.GetDirectoryName(exe), main = ("" + mainFolder).TrimEnd('\\');
                HashSet<string> known = new HashSet<string>(names, StringComparer.OrdinalIgnoreCase);
                Take(found, folder, "", known, false);
                Take(found, folder, "scripts\\", null, false);
                Take(found, folder, "plugins\\", null, false);
                if (main.Length > 3 && folder.StartsWith(main + "\\", StringComparison.OrdinalIgnoreCase) && IsOnlyPlace(exe, main)) Take(found, main, "", known, true);
                HashSet<string> inGame = new HashSet<string>(loaded, StringComparer.OrdinalIgnoreCase);
                foreach (BesideFile f in found)
                {
                    if (f.InMain || !IsAddon(f.Path) || inGame.Contains(f.Path)) continue;
                    AskReShade(found, folder, Path.GetFileName(exe), startedUtc);
                    break;
                }
            }
            catch { }
            return found.ToArray();
        }

        // A mod in the main folder lies wrong only when the game's .exe isn't there. This one can be a launcher or a helper of a game whose .exe is.
        // Sure is an Unreal game (a small .exe in the main folder only starts it), and a main folder without any .exe.
        static bool IsOnlyPlace(string exe, string main)
        {
            if (Path.GetFileName(exe).IndexOf("launcher", StringComparison.OrdinalIgnoreCase) >= 0 || SecNative.HasUnsafeReparsePointInChain(main)) return false;
            string at = Path.GetDirectoryName(exe).ToLowerInvariant();
            if (at.IndexOf("\\engine\\binaries\\", StringComparison.Ordinal) >= 0) return false;
            if (at.EndsWith("\\binaries\\win64", StringComparison.Ordinal) || at.EndsWith("\\binaries\\wingdk", StringComparison.Ordinal) || at.EndsWith("\\binaries\\win32", StringComparison.Ordinal)) return true;
            return Directory.GetFiles(main, "*.exe").Length == 0;
        }

        static bool IsAddon(string path)
        {
            string end = Path.GetExtension(path).ToLowerInvariant();
            return end == ".addon" || end == ".addon64" || end == ".addon32";
        }

        // known: null takes only plug-ins
        static void Take(List<BesideFile> found, string folder, string sub, HashSet<string> known, bool main)
        {
            string from = (folder + "\\" + sub).TrimEnd('\\');
            if (SecNative.HasUnsafeReparsePointInChain(from) || !Directory.Exists(from)) return;
            int names = 0;
            foreach (string path in Directory.EnumerateFiles(from))
            {
                if (found.Count >= MostFiles || ++names > MostNames) return;
                string name = Path.GetFileName(path);
                if (!name.EndsWith(".asi", StringComparison.OrdinalIgnoreCase) && (known == null || (!known.Contains(name) && !IsAddon(name)))) continue;
                try
                {
                    if (SecNative.IsUnsafeReparsePoint(path)) continue;
                    BesideFile f = new BesideFile();
                    f.Path = path; f.Name = sub + name; f.InMain = main; f.Bits = BitsOf(path); f.CreatedUtc = File.GetCreationTimeUtc(path);
                    if (f.Bits != 0) found.Add(f);
                }
                catch { }
            }
        }

        // From the file's header. 0: no program file for these two
        static int BitsOf(string path)
        {
            using (FileStream s = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                byte[] b = new byte[64];
                if (s.Read(b, 0, 64) < 64 || b[0] != 'M' || b[1] != 'Z') return 0;
                int at = BitConverter.ToInt32(b, 60);
                if (at < 64 || at > s.Length - 6) return 0;
                s.Position = at;
                if (s.Read(b, 0, 6) < 6 || b[0] != 'P' || b[1] != 'E' || b[2] != 0 || b[3] != 0) return 0;
                int machine = BitConverter.ToUInt16(b, 4);
                return machine == 0x8664 ? 64 : machine == 0x14c ? 32 : 0;
            }
        }

        // Shared, because the game has them open, and only as far as they went then: a log can grow all the time. null: not there, a link, or too big
        static StreamReader Open(string path, long most)
        {
            if (SecNative.IsUnsafeReparsePoint(path) || !File.Exists(path)) return null;
            using (FileStream s = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                if (s.Length > most) return null;
                byte[] all = new byte[(int)s.Length];
                int got = 0, more;
                while (got < all.Length && (more = s.Read(all, got, all.Length - got)) > 0) got += more;
                return new StreamReader(new MemoryStream(all, 0, got), Encoding.UTF8);
            }
        }

        // Why ReShade didn't load an add-on, by its log of this session and its settings. It loads its add-ons anew several times in a session, so the
        // last round counts. A line that isn't word for word one of ReShade's says nothing, and neither does another session's log.
        static void AskReShade(List<BesideFile> found, string folder, string exe, DateTime startedUtc)
        {
            string log = folder + "\\ReShade.log", line;
            Dictionary<string, string> said = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            using (StreamReader r = Open(log, MostLog))
            {
                if (r == null || !IsThisSession(r.ReadLine(), exe, startedUtc, File.GetLastWriteTimeUtc(log))) return;
                string now = null, thread = "", of;
                while ((line = r.ReadLine()) != null)
                {
                    if (line.IndexOf("dd-on", StringComparison.Ordinal) < 0) continue;
                    System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(line, @"^\d\d:\d\d:\d\d:\d\d\d \[ *(\d+)\] \| (?:ERROR|WARN |INFO ) \| (.+)$");
                    if (!m.Success) continue;
                    string by = m.Groups[1].Value, say = m.Groups[2].Value;
                    int code = say.LastIndexOf("' with error code ", StringComparison.Ordinal);
                    if (say.StartsWith("Searching for add-ons (", StringComparison.Ordinal)) { said.Clear(); now = null; }
                    else if ((of = FileIn(say, "Loading add-on from '", "' ...")) != null) { said[of] = ""; now = of; thread = by; }
                    else if ((of = FileIn(say, "Skipped loading add-on from '", "' because this build of ReShade has only limited add-on functionality.")) != null) said[of] = "limited";
                    else if ((of = FileIn(say, "Failed to load add-on from '", "' because initialization was not successful!")) != null ||
                        (of = FileIn(say, "No add-on was registered by '", "'. Unloading again ...")) != null) LeftOut(said, of, "left");
                    else if (code > 0 && (of = FileIn(say.Substring(0, code + 1), "Failed to load add-on from '", "'")) != null)
                        LeftOut(said, of, say.Substring(code) == "' with error code 126!" ? "missing" : "left");
                    else if (now == null || by != thread) continue;
                    else if (say == "> Add-on failed to initialize or is disabled. Skipped.") LeftOut(said, now, "left");
                    else if (say.StartsWith("Failed to register add-on, because the requested API version (", StringComparison.Ordinal) && say.EndsWith(")!", StringComparison.Ordinal)) said[now] = "version";
                    else if (say.StartsWith("Registered add-on \"", StringComparison.Ordinal)) said[now] = "loaded";
                }
            }
            HashSet<string> off = SwitchedOff(folder + "\\ReShade.ini");
            foreach (BesideFile f in found)
            {
                string why;
                if (f.InMain || !IsAddon(f.Path)) continue;
                if (!said.TryGetValue(f.Path, out why)) why = "";
                if (why == "loaded") continue;
                // ReShade passes one that is switched off without a word, or with the same line as one that failed
                f.LeftOut = (why == "" || why == "left") && off.Contains(Path.GetFileName(f.Path)) ? "off" : why;
            }
        }

        // The reason comes before the line that says it wasn't loaded
        static void LeftOut(Dictionary<string, string> said, string file, string why)
        {
            string had;
            if (!said.TryGetValue(file, out had) || had != "version") said[file] = why;
        }

        // The file between these two texts, null for another line
        static string FileIn(string say, string before, string after)
        {
            if (say.Length <= before.Length + after.Length || !say.StartsWith(before, StringComparison.Ordinal) || !say.EndsWith(after, StringComparison.Ordinal)) return null;
            string file = say.Substring(before.Length, say.Length - before.Length - after.Length);
            try { return Path.GetFullPath(file); } catch { return null; }
        }

        // The log starts with the time of the day and the program it runs in
        static bool IsThisSession(string first, string exe, DateTime startedUtc, DateTime writtenUtc)
        {
            if (first == null || first.Length > 2000) return false;   // two paths; a made-up line of megabytes would keep the search below busy for hours
            System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(first,
                @"^([01]\d|2[0-3]):([0-5]\d):([0-5]\d):\d\d\d \[ *\d+\] \| INFO  \| Initializing crosire's ReShade version '[^']+' \((?:32|64)-bit\) loaded from '.+' into '(.+)' \(0x[0-9A-Fa-f]+\)");
            if (!m.Success || !string.Equals(Path.GetFileName(m.Groups[4].Value), exe, StringComparison.OrdinalIgnoreCase) || writtenUtc < startedUtc.AddMinutes(-1)) return false;
            TimeSpan at = new TimeSpan(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), int.Parse(m.Groups[3].Value));
            double off = Math.Abs((at - startedUtc.ToLocalTime().TimeOfDay).TotalMinutes);
            return Math.Min(off, 1440 - off) <= 3;
        }

        // The add-ons that somebody unticked in ReShade: "Name@file.addon64". Its own two have no file.
        static HashSet<string> SwitchedOff(string ini)
        {
            HashSet<string> off = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                using (StreamReader r = Open(ini, 1024 * 1024))
                {
                    string line; bool addon = false;
                    while (r != null && (line = r.ReadLine()) != null)
                    {
                        if (line.StartsWith("[", StringComparison.Ordinal)) addon = line.Trim().Equals("[ADDON]", StringComparison.OrdinalIgnoreCase);
                        if (!addon || !line.StartsWith("DisabledAddons=", StringComparison.OrdinalIgnoreCase)) continue;
                        // Two commas are one that belongs to a name
                        foreach (string one in line.Substring(15).Replace(",,", "\n").Split(','))
                        {
                            int at = one.IndexOf('@');
                            if (at >= 0) off.Add(one.Substring(at + 1).Replace('\n', ',').Trim());
                        }
                    }
                }
            }
            catch { }
            return off;
        }
    }

    public static class SecNative
    {
        const uint FILE_READ_ATTRIBUTES = 0x00000080u;
        const uint FILE_WRITE_ATTRIBUTES = 0x00000100u;
        const uint DELETE = 0x00010000u;
        const uint READ_CONTROL = 0x00020000u;
        const uint WRITE_DAC = 0x00040000u;
        const uint FILE_SHARE_ALL = 0x00000001u | 0x00000002u | 0x00000004u;
        const uint OPEN_EXISTING = 3u;
        const uint FILE_FLAG_OPEN_REPARSE_POINT = 0x00200000u;
        const uint FILE_FLAG_BACKUP_SEMANTICS = 0x02000000u;
        const uint FILE_ATTRIBUTE_READONLY = 0x00000001u;
        const uint FILE_ATTRIBUTE_DIRECTORY = 0x00000010u;
        const uint FILE_ATTRIBUTE_REPARSE_POINT = 0x00000400u;
        const uint REG_OPTION_OPEN_LINK = 0x00000008u;
        const uint KEY_QUERY_VALUE = 0x0001u;
        const uint KEY_WOW64_64KEY = 0x0100u;
        const uint REG_LINK = 6u;
        const uint TOKEN_ADJUST_PRIVILEGES = 0x0020u;
        const uint TOKEN_QUERY = 0x0008u;
        const uint SE_PRIVILEGE_ENABLED = 0x00000002u;
        const int DENY_READ_EXEC_MASK = 0x000200A9;

        static readonly UIntPtr HKEY_CURRENT_USER = new UIntPtr(0x80000001u);
        static readonly UIntPtr HKEY_LOCAL_MACHINE = new UIntPtr(0x80000002u);
        static readonly UIntPtr HKEY_USERS = new UIntPtr(0x80000003u);
        static readonly IntPtr INVALID_HANDLE_VALUE = new IntPtr(-1);

        [StructLayout(LayoutKind.Sequential)]
        struct BY_HANDLE_FILE_INFORMATION
        {
            public uint dwFileAttributes;
            public uint ftCreationTimeLow, ftCreationTimeHigh;
            public uint ftLastAccessTimeLow, ftLastAccessTimeHigh;
            public uint ftLastWriteTimeLow, ftLastWriteTimeHigh;
            public uint dwVolumeSerialNumber;
            public uint nFileSizeHigh, nFileSizeLow;
            public uint nNumberOfLinks;
            public uint nFileIndexHigh, nFileIndexLow;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct FILE_BASIC_INFO
        {
            public long CreationTime;
            public long LastAccessTime;
            public long LastWriteTime;
            public long ChangeTime;
            public uint FileAttributes;
            public uint Padding;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct FILE_DISPOSITION_INFO
        {
            public byte DeleteFile;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct WIN32_FIND_DATAW
        {
            public uint dwFileAttributes;
            public uint ftCreationTimeLow, ftCreationTimeHigh;
            public uint ftLastAccessTimeLow, ftLastAccessTimeHigh;
            public uint ftLastWriteTimeLow, ftLastWriteTimeHigh;
            public uint nFileSizeHigh, nFileSizeLow;
            public uint dwReserved0, dwReserved1;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string cFileName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 14)] public string cAlternateFileName;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct LUID { public uint LowPart; public int HighPart; }

        [StructLayout(LayoutKind.Sequential)]
        struct TOKEN_PRIVILEGES
        {
            public uint PrivilegeCount;
            public LUID Luid;
            public uint Attributes;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern SafeFileHandle CreateFileW(
            string lpFileName, uint dwDesiredAccess, uint dwShareMode, IntPtr lpSecurityAttributes,
            uint dwCreationDisposition, uint dwFlagsAndAttributes, IntPtr hTemplateFile);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool GetFileInformationByHandle(SafeFileHandle hFile, out BY_HANDLE_FILE_INFORMATION lpFileInformation);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern uint GetFinalPathNameByHandleW(SafeFileHandle hFile, StringBuilder lpszFilePath, uint cchFilePath, uint dwFlags);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool SetFileInformationByHandle(SafeFileHandle hFile, int fileInformationClass, ref FILE_BASIC_INFO info, uint bufferSize);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool SetFileInformationByHandle(SafeFileHandle hFile, int fileInformationClass, ref FILE_DISPOSITION_INFO info, uint bufferSize);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool SetFileInformationByHandle(SafeFileHandle hFile, int fileInformationClass, byte[] info, uint bufferSize);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool MoveFileExW(string lpExistingFileName, string lpNewFileName, uint dwFlags);

        const uint MOVEFILE_REPLACE_EXISTING = 0x00000001u;
        const uint MOVEFILE_WRITE_THROUGH = 0x00000008u;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern IntPtr FindFirstFileExW(string lpFileName, int fInfoLevelId, out WIN32_FIND_DATAW lpFindFileData, int fSearchOp, IntPtr lpSearchFilter, uint dwAdditionalFlags);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool FindNextFileW(IntPtr hFindFile, out WIN32_FIND_DATAW lpFindFileData);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool FindClose(IntPtr hFindFile);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern uint GetLongPathNameW(string lpszShortPath, StringBuilder lpszLongPath, uint cchBuffer);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern uint GetFileAttributesW(string lpFileName);

        [DllImport("kernel32.dll")]
        static extern IntPtr LocalFree(IntPtr hMem);

        [DllImport("kernel32.dll")]
        static extern IntPtr GetCurrentProcess();

        [DllImport("kernel32.dll")]
        static extern IntPtr GetCurrentThread();

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool CloseHandle(IntPtr hObject);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, uint dwProcessId);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool QueryFullProcessImageNameW(IntPtr hProcess, uint dwFlags, StringBuilder lpExeName, ref uint lpdwSize);

        // Returns the full executable path of pid via PROCESS_QUERY_LIMITED_INFORMATION (works across WoW64 from Session 0).
        public static string GetProcessImagePath(int pid)
        {
            if (pid <= 0) return "";
            IntPtr h = OpenProcess(0x1000u, false, (uint)pid);
            if (h == IntPtr.Zero) return "";
            try
            {
                uint size = 1024u;
                StringBuilder sb = new StringBuilder((int)size);
                if (QueryFullProcessImageNameW(h, 0u, sb, ref size)) return sb.ToString();
                if (Marshal.GetLastWin32Error() == 122)
                {
                    size = 32768u;
                    sb = new StringBuilder((int)size);
                    if (QueryFullProcessImageNameW(h, 0u, sb, ref size)) return sb.ToString();
                }
                return "";
            }
            catch { return ""; }
            finally { CloseHandle(h); }
        }

        [DllImport("advapi32.dll", SetLastError = true)]
        static extern bool ImpersonateSelf(int ImpersonationLevel);

        [DllImport("advapi32.dll", SetLastError = true)]
        static extern bool RevertToSelf();

        [DllImport("advapi32.dll", SetLastError = true)]
        static extern bool OpenThreadToken(IntPtr threadHandle, uint desiredAccess, bool openAsSelf, out IntPtr tokenHandle);

        const uint INVALID_FILE_ATTRIBUTES = 0xFFFFFFFFu;
        const uint IO_REPARSE_TAG_CLOUD = 0x9000001Au;
        const uint IO_REPARSE_TAG_CLOUD_MASK = 0x0000F000u;
        static readonly object _privSync = new object();

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
        static extern int RegOpenKeyExW(UIntPtr hKey, string lpSubKey, uint ulOptions, uint samDesired, out IntPtr phkResult);

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
        static extern int RegQueryValueExW(IntPtr hKey, string lpValueName, IntPtr lpReserved, out uint lpType, byte[] lpData, ref uint lpcbData);

        [DllImport("advapi32.dll")]
        static extern int RegCloseKey(IntPtr hKey);

        [DllImport("advapi32.dll")]
        static extern uint GetSecurityInfo(SafeFileHandle handle, int objectType, uint securityInfo, out IntPtr ppsidOwner, IntPtr ppsidGroup, out IntPtr ppDacl, IntPtr ppSacl, out IntPtr ppSecurityDescriptor);

        [DllImport("advapi32.dll")]
        static extern uint GetSecurityDescriptorLength(IntPtr pSecurityDescriptor);

        [DllImport("advapi32.dll", SetLastError = true)]
        static extern bool OpenProcessToken(IntPtr processHandle, uint desiredAccess, out IntPtr tokenHandle);

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool LookupPrivilegeValueW(string lpSystemName, string lpName, out LUID lpLuid);

        [DllImport("advapi32.dll", SetLastError = true)]
        static extern bool AdjustTokenPrivileges(IntPtr tokenHandle, bool disableAllPrivileges, ref TOKEN_PRIVILEGES newState, uint bufferLength, out TOKEN_PRIVILEGES previousState, out uint returnLength);

        [DllImport("advapi32.dll", SetLastError = true)]
        static extern bool AdjustTokenPrivileges(IntPtr tokenHandle, bool disableAllPrivileges, ref TOKEN_PRIVILEGES newState, uint bufferLength, IntPtr previousState, IntPtr returnLength);

        sealed class HandleAccessRule : AccessRule
        {
            public HandleAccessRule(IdentityReference identity, int accessMask, bool isInherited, InheritanceFlags inheritanceFlags, PropagationFlags propagationFlags, AccessControlType type)
                : base(identity, accessMask, isInherited, inheritanceFlags, propagationFlags, type) { }
            public int Mask { get { return AccessMask; } }
        }

        sealed class HandleFileSecurity : NativeObjectSecurity
        {
            public HandleFileSecurity(SafeFileHandle handle)
                : base(false, ResourceType.FileObject, handle, AccessControlSections.Access) { }

            public override Type AccessRightType { get { return typeof(FileSystemRights); } }
            public override Type AccessRuleType { get { return typeof(HandleAccessRule); } }
            public override Type AuditRuleType { get { return typeof(FileSystemAuditRule); } }

            public override AccessRule AccessRuleFactory(IdentityReference identityReference, int accessMask, bool isInherited, InheritanceFlags inheritanceFlags, PropagationFlags propagationFlags, AccessControlType type)
            {
                return new HandleAccessRule(identityReference, accessMask, isInherited, inheritanceFlags, propagationFlags, type);
            }

            public override AuditRule AuditRuleFactory(IdentityReference identityReference, int accessMask, bool isInherited, InheritanceFlags inheritanceFlags, PropagationFlags propagationFlags, AuditFlags flags)
            {
                return new FileSystemAuditRule(identityReference, (FileSystemRights)accessMask, inheritanceFlags, propagationFlags, flags);
            }

            // Takes the block for one SID off: Read & Execute, as every version denied it, and Synchronize, which icacls adds
            // to each deny. Windows loads no DLL that is denied reading (0x1), running (0x20) or Synchronize (0x100000), so a
            // deny with one of them is a block. What else somebody denied by hand (Write, against updates) stays.
            bool RemoveBlock(SecurityIdentifier sid)
            {
                bool found = false;
                foreach (AccessRule r in GetAccessRules(true, false, typeof(SecurityIdentifier)))
                {
                    HandleAccessRule h = r as HandleAccessRule;
                    if (h != null && h.AccessControlType == AccessControlType.Deny && sid.Equals(h.IdentityReference) && (h.Mask & 0x100021) != 0) found = true;
                }
                if (found) RemoveAccessRule(new HandleAccessRule(sid, DENY_READ_EXEC_MASK | 0x100000, false, InheritanceFlags.None, PropagationFlags.None, AccessControlType.Deny));
                return found;
            }

            public bool ApplyOrRestoreDeny(SafeFileHandle handle, bool applyDeny, bool interactiveOnly)
            {
                SecurityIdentifier worldSid = new SecurityIdentifier(WellKnownSidType.WorldSid, null);
                SecurityIdentifier interSid = new SecurityIdentifier(WellKnownSidType.InteractiveSid, null);
                if (applyDeny)
                {
                    if (interactiveOnly)
                    {
                        RemoveBlock(worldSid);
                        AddAccessRule(new HandleAccessRule(interSid, DENY_READ_EXEC_MASK, false, InheritanceFlags.None, PropagationFlags.None, AccessControlType.Deny));
                    }
                    else
                    {
                        RemoveBlock(interSid);
                        AddAccessRule(new HandleAccessRule(worldSid, DENY_READ_EXEC_MASK, false, InheritanceFlags.None, PropagationFlags.None, AccessControlType.Deny));
                    }
                    Persist(handle, AccessControlSections.Access);
                    return true;
                }
                else
                {
                    bool removed = RemoveBlock(worldSid);
                    if (RemoveBlock(interSid)) removed = true;
                    if (removed) Persist(handle, AccessControlSections.Access);
                    return removed;
                }
            }
        }

        static bool IsLocalDrivePath(string p)
        {
            if (string.IsNullOrWhiteSpace(p) || p.Length < 3) return false;
            if (p.StartsWith(@"\\", StringComparison.Ordinal)) return false;
            char c = p[0];
            return ((c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z')) && p[1] == ':' && p[2] == '\\';
        }

        static string ToExtendedPath(string fullPath)
        {
            if (string.IsNullOrEmpty(fullPath)) return fullPath;
            if (fullPath.StartsWith(@"\\?\", StringComparison.Ordinal)) return fullPath;
            return @"\\?\" + fullPath;
        }

        internal static string GetFinalPathClean(SafeFileHandle handle)
        {
            return GetFinalPathClean(handle, new StringBuilder(1024));
        }

        static string GetFinalPathClean(SafeFileHandle handle, StringBuilder sb)
        {
            sb.Clear();
            uint len = GetFinalPathNameByHandleW(handle, sb, (uint)sb.Capacity, 0);
            if (len == 0) return "";
            if (len >= (uint)sb.Capacity)
            {
                if (len > 32768u) return "";
                sb.Clear();
                sb.EnsureCapacity((int)len + 2);
                len = GetFinalPathNameByHandleW(handle, sb, (uint)sb.Capacity, 0);
                if (len == 0 || len >= (uint)sb.Capacity) return "";
            }
            string s = sb.ToString();
            if (s.StartsWith(@"\\?\UNC\", StringComparison.OrdinalIgnoreCase)) return @"\\" + s.Substring(8);
            if (s.StartsWith(@"\\?\", StringComparison.Ordinal)) return s.Substring(4);
            return s;
        }

        static bool IsAdminOrSystemSid(string sid)
        {
            if (string.IsNullOrEmpty(sid)) return false;
            return sid == "S-1-5-32-544" ||
                   sid == "S-1-5-18" ||
                   sid == "S-1-5-80-956008885-3418522649-1831038044-1853292631-2271478464";
        }

        static bool IsCloudPlaceholderTag(uint tag)
        {
            return (tag & ~IO_REPARSE_TAG_CLOUD_MASK) == IO_REPARSE_TAG_CLOUD;
        }

        static bool TryGetReparseTag(string fullPath, out uint tag)
        {
            tag = 0;
            if (string.IsNullOrEmpty(fullPath)) return false;
            string trimmed = fullPath.TrimEnd('\\');
            if (trimmed.Length <= 3) return false;
            WIN32_FIND_DATAW fd;
            IntPtr fh = FindFirstFileExW(ToExtendedPath(trimmed), 1, out fd, 0, IntPtr.Zero, 0);
            if (fh == IntPtr.Zero || fh == new IntPtr(-1)) return false;
            try
            {
                if ((fd.dwFileAttributes & FILE_ATTRIBUTE_REPARSE_POINT) == 0) return false;
                tag = fd.dwReserved0;
                return true;
            }
            finally
            {
                FindClose(fh);
            }
        }

        static bool IsSafeCloudReparsePath(string fullPath, SafeFileHandle existingHandle)
        {
            uint tag;
            if (!TryGetReparseTag(fullPath, out tag) || !IsCloudPlaceholderTag(tag)) return false;
            string expected = ExpandShortPath(fullPath).TrimEnd('\\');
            if (existingHandle != null && !existingHandle.IsInvalid)
            {
                string fin = GetFinalPathClean(existingHandle).TrimEnd('\\');
                return !string.IsNullOrEmpty(fin) && string.Equals(fin, expected, StringComparison.OrdinalIgnoreCase);
            }
            using (SafeFileHandle h = CreateFileW(
                ToExtendedPath(fullPath),
                FILE_READ_ATTRIBUTES,
                FILE_SHARE_ALL,
                IntPtr.Zero,
                OPEN_EXISTING,
                FILE_FLAG_BACKUP_SEMANTICS | FILE_FLAG_OPEN_REPARSE_POINT,
                IntPtr.Zero))
            {
                if (h.IsInvalid) return false;
                string fin = GetFinalPathClean(h).TrimEnd('\\');
                return !string.IsNullOrEmpty(fin) && string.Equals(fin, expected, StringComparison.OrdinalIgnoreCase);
            }
        }

        // Returns true if path is a symlink, junction, mount point, unknown reparse point, or fails access check.
        // Returns false for non-existent paths, normal files/dirs, and in-place OneDrive cloud tags whose final path matches.
        public static bool IsUnsafeReparsePoint(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return false;
            string full;
            try { full = Path.GetFullPath(path); } catch { return true; }
            if (!IsLocalDrivePath(full)) return true;
            uint attrs = GetFileAttributesW(ToExtendedPath(full));
            if (attrs == INVALID_FILE_ATTRIBUTES)
            {
                int err = Marshal.GetLastWin32Error();
                return !(err == 2 || err == 3);
            }
            if ((attrs & FILE_ATTRIBUTE_REPARSE_POINT) == 0) return false;
            return !IsSafeCloudReparsePath(full, null);
        }

        public static bool HasUnsafeReparsePointInChain(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return false;
            try
            {
                string cur = Path.GetFullPath(path).TrimEnd('\\');
                while (cur.Length > 3)
                {
                    if (IsUnsafeReparsePoint(cur)) return true;
                    string par = Path.GetDirectoryName(cur);
                    if (string.IsNullOrEmpty(par) || string.Equals(par, cur, StringComparison.OrdinalIgnoreCase)) break;
                    cur = par;
                }
                return false;
            }
            catch { return true; }
        }

        static bool TryEnablePrivilegeOnToken(IntPtr hToken, string privName, out TOKEN_PRIVILEGES prevState)
        {
            prevState = new TOKEN_PRIVILEGES();
            if (hToken == IntPtr.Zero) return false;
            try
            {
                LUID luid;
                if (!LookupPrivilegeValueW(null, privName, out luid)) return false;
                TOKEN_PRIVILEGES tp = new TOKEN_PRIVILEGES();
                tp.PrivilegeCount = 1u;
                tp.Luid = luid;
                tp.Attributes = SE_PRIVILEGE_ENABLED;
                uint retLen = 0;
                return AdjustTokenPrivileges(hToken, false, ref tp, (uint)Marshal.SizeOf(typeof(TOKEN_PRIVILEGES)), out prevState, out retLen) &&
                       Marshal.GetLastWin32Error() == 0;
            }
            catch
            {
                return false;
            }
        }

        static bool TryEnablePrivilege(string privName, out IntPtr hToken, out TOKEN_PRIVILEGES prevState)
        {
            hToken = IntPtr.Zero;
            prevState = new TOKEN_PRIVILEGES();
            try
            {
                if (!OpenProcessToken(GetCurrentProcess(), TOKEN_ADJUST_PRIVILEGES | TOKEN_QUERY, out hToken) || hToken == IntPtr.Zero)
                    return false;
                if (!TryEnablePrivilegeOnToken(hToken, privName, out prevState))
                {
                    CloseHandle(hToken);
                    hToken = IntPtr.Zero;
                    return false;
                }
                return true;
            }
            catch
            {
                if (hToken != IntPtr.Zero) { CloseHandle(hToken); hToken = IntPtr.Zero; }
                return false;
            }
        }

        static void RestorePrivilege(IntPtr hToken, TOKEN_PRIVILEGES prevState)
        {
            if (hToken == IntPtr.Zero) return;
            try
            {
                if (prevState.PrivilegeCount > 0u)
                    AdjustTokenPrivileges(hToken, false, ref prevState, 0u, IntPtr.Zero, IntPtr.Zero);
            }
            catch { }
            finally
            {
                CloseHandle(hToken);
            }
        }

        // Walks every existing prefix component of subKeyPath with REG_OPTION_OPEN_LINK and returns true if any
        // component is a REG_LINK registry symbolic link (or if input/access fails closed).
        public static bool HasRegistrySymLink(string hiveName, string subKeyPath)
        {
            if (string.IsNullOrWhiteSpace(hiveName) || string.IsNullOrWhiteSpace(subKeyPath)) return true;
            if (subKeyPath.IndexOf('\0') >= 0 || subKeyPath.Contains("..")) return true;
            UIntPtr root;
            string h = hiveName.Trim().TrimEnd(':').ToUpperInvariant();
            if (h == "HKCU" || h == "HKEY_CURRENT_USER") root = HKEY_CURRENT_USER;
            else if (h == "HKU" || h == "HKEY_USERS") root = HKEY_USERS;
            else if (h == "HKLM" || h == "HKEY_LOCAL_MACHINE") root = HKEY_LOCAL_MACHINE;
            else return true;

            string[] parts = subKeyPath.Trim('\\').Split(new char[] { '\\' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return false;
            StringBuilder cur = new StringBuilder(subKeyPath.Length);
            bool isHkcu = (h == "HKCU" || h == "HKEY_CURRENT_USER");
            bool isHku = (h == "HKU" || h == "HKEY_USERS");
            for (int i = 0; i < parts.Length; i++)
            {
                if (i > 0) cur.Append('\\');
                cur.Append(parts[i]);
                bool isBuiltInClassesLink =
                    (isHkcu && i == 1 &&
                     string.Equals(parts[0], "Software", StringComparison.OrdinalIgnoreCase) &&
                     string.Equals(parts[1], "Classes", StringComparison.OrdinalIgnoreCase)) ||
                    (isHku && i == 2 &&
                     parts[0].StartsWith("S-1-", StringComparison.OrdinalIgnoreCase) &&
                     string.Equals(parts[1], "Software", StringComparison.OrdinalIgnoreCase) &&
                     string.Equals(parts[2], "Classes", StringComparison.OrdinalIgnoreCase));
                IntPtr hKey = IntPtr.Zero;
                int rc = RegOpenKeyExW(root, cur.ToString(), REG_OPTION_OPEN_LINK, KEY_QUERY_VALUE | KEY_WOW64_64KEY, out hKey);
                if (rc == 2 || rc == 3) return false; // ERROR_FILE_NOT_FOUND / ERROR_PATH_NOT_FOUND
                if (rc == 5 && isBuiltInClassesLink) continue; // Kernel-protected Windows Software\Classes -> <SID>_Classes link
                if (rc != 0 || hKey == IntPtr.Zero) return true; // fail closed on access denied or error
                try
                {
                    uint valType = 0, cbData = 0;
                    int qrc = RegQueryValueExW(hKey, "SymbolicLinkValue", IntPtr.Zero, out valType, null, ref cbData);
                    if ((qrc == 0 || qrc == 234) && valType == REG_LINK)
                    {
                        if (!isBuiltInClassesLink) return true;
                        // Windows' own HKCU\Software\Classes / HKU\<SID>\Software\Classes is a REG_LINK to \Registry\User\<SID>_Classes;
                        // verify the target strictly stays inside that user's _Classes hive and never redirects to HKLM or another hive.
                        if (cbData == 0 || cbData > 2048u) return true;
                        byte[] buf = new byte[cbData];
                        uint cbRead = cbData;
                        if (RegQueryValueExW(hKey, "SymbolicLinkValue", IntPtr.Zero, out valType, buf, ref cbRead) != 0 || valType != REG_LINK)
                            return true;
                        string linkTarget = Encoding.Unicode.GetString(buf, 0, (int)cbRead).TrimEnd('\0');
                        if (isHku)
                        {
                            string expected = @"\Registry\User\" + parts[0] + "_Classes";
                            if (!string.Equals(linkTarget, expected, StringComparison.OrdinalIgnoreCase)) return true;
                        }
                        else
                        {
                            string curSid = null;
                            try { using (WindowsIdentity wi = WindowsIdentity.GetCurrent()) { if (wi != null && wi.User != null) curSid = wi.User.Value; } } catch { }
                            if (!string.IsNullOrEmpty(curSid))
                            {
                                string expected = @"\Registry\User\" + curSid + "_Classes";
                                if (!string.Equals(linkTarget, expected, StringComparison.OrdinalIgnoreCase)) return true;
                            }
                            else if (!linkTarget.StartsWith(@"\Registry\User\S-1-", StringComparison.OrdinalIgnoreCase) ||
                                !linkTarget.EndsWith("_Classes", StringComparison.OrdinalIgnoreCase) ||
                                linkTarget.IndexOf('\\', @"\Registry\User\".Length) >= 0)
                            {
                                return true;
                            }
                        }
                    }
                }
                finally
                {
                    RegCloseKey(hKey);
                }
            }
            return false;
        }

        // Returns true ONLY when path is not a reparse point, its Owner is Administrators/SYSTEM/TrustedInstaller,
        // and its DACL grants no write/modify/take-ownership rights to any non-admin principal.
        public static bool TestPathAdminOwnedOnly(string path)
        {
            return AdminOnlyState(path) == 3;
        }

        // Who can change a file or folder: 1 when administrators, SYSTEM or Windows' installer own it, plus 2 when its
        // permissions let nobody else change it. An owner can always change the permissions too, so only 3 is safe from every
        // other program. -2 when Windows refuses even to show its permissions: administrators' own files never do that. -1 when
        // it can't be told: not there, a link, or really somewhere else.
        public static int AdminOnlyState(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return -1;
            string full;
            try { full = Path.GetFullPath(path); } catch { return -1; }
            if (!IsLocalDrivePath(full)) return -1;
            try
            {
                using (SafeFileHandle h = CreateFileW(
                    ToExtendedPath(full),
                    READ_CONTROL | FILE_READ_ATTRIBUTES,
                    FILE_SHARE_ALL,
                    IntPtr.Zero,
                    OPEN_EXISTING,
                    FILE_FLAG_OPEN_REPARSE_POINT | FILE_FLAG_BACKUP_SEMANTICS,
                    IntPtr.Zero))
                {
                    if (h.IsInvalid) return Marshal.GetLastWin32Error() == 5 ? -2 : -1; // ERROR_ACCESS_DENIED
                    BY_HANDLE_FILE_INFORMATION fi;
                    if (!GetFileInformationByHandle(h, out fi)) return -1;
                    if ((fi.dwFileAttributes & FILE_ATTRIBUTE_REPARSE_POINT) != 0) return -1;
                    string finalPath = GetFinalPathClean(h).TrimEnd('\\');
                    string expectedFull = ExpandShortPath(full).TrimEnd('\\');
                    if (string.IsNullOrEmpty(finalPath) || !string.Equals(finalPath, expectedFull, StringComparison.OrdinalIgnoreCase))
                        return -1;
                    IntPtr pOwner, pDacl, pSd;
                    uint rc = GetSecurityInfo(h, 1, 1u | 4u, out pOwner, IntPtr.Zero, out pDacl, IntPtr.Zero, out pSd);
                    if (rc != 0 || pSd == IntPtr.Zero) return -1;
                    byte[] sdBytes;
                    try
                    {
                        uint len = GetSecurityDescriptorLength(pSd);
                        if (len == 0 || len > 1048576u) return -1;
                        sdBytes = new byte[len];
                        Marshal.Copy(pSd, sdBytes, 0, (int)len);
                    }
                    finally
                    {
                        LocalFree(pSd);
                    }
                    RawSecurityDescriptor rsd = new RawSecurityDescriptor(sdBytes, 0);
                    int state = (rsd.Owner != null && IsAdminOrSystemSid(rsd.Owner.Value)) ? 1 : 0;
                    if (rsd.DiscretionaryAcl == null) return state;
                    const int WriteBits = 0x00000002 | 0x00000004 | 0x00000010 | 0x00000040 | 0x00000100 |
                                          0x00010000 | 0x00040000 | 0x00080000 | 0x10000000 | 0x40000000;
                    for (int i = 0; i < rsd.DiscretionaryAcl.Count; i++)
                    {
                        GenericAce ace = rsd.DiscretionaryAcl[i];
                        if (ace.AceType == AceType.AccessAllowed || ace.AceType == AceType.AccessAllowedObject ||
                            ace.AceType == AceType.AccessAllowedCallback || ace.AceType == AceType.AccessAllowedCallbackObject)
                        {
                            KnownAce ka = ace as KnownAce;
                            if (ka == null || ka.SecurityIdentifier == null) return state;
                            // Standard Windows admin directories (Program Files, System32) carry an InheritOnly
                            // CREATOR OWNER (S-1-3-0) GenericAll ACE that grants no direct access to this object.
                            if ((ace.AceFlags & AceFlags.InheritOnly) != 0 && ka.SecurityIdentifier.Value == "S-1-3-0")
                                continue;
                            if (!IsAdminOrSystemSid(ka.SecurityIdentifier.Value) && (ka.AccessMask & WriteBits) != 0)
                                return state;
                        }
                    }
                    return state | 2;
                }
            }
            catch
            {
                return -1;
            }
        }

        // The content of a plain file in a folder that other programs can write to, read through the one handle that was
        // checked, so nothing can take the file's place in between: no link, only one name, and really where it was asked for.
        // null when it isn't there, isn't such a file or is larger than maxBytes.
        public static byte[] ReadPlainFile(string path, string rootFolder, int maxBytes)
        {
            if (string.IsNullOrWhiteSpace(path) || string.IsNullOrWhiteSpace(rootFolder)) return null;
            try
            {
                string full = Path.GetFullPath(path);
                if (!IsLocalDrivePath(full)) return null;
                using (SafeFileHandle h = CreateFileW(
                    ToExtendedPath(full),
                    0x80000000u, // GENERIC_READ
                    0x00000001u, // FILE_SHARE_READ
                    IntPtr.Zero,
                    OPEN_EXISTING,
                    FILE_FLAG_OPEN_REPARSE_POINT,
                    IntPtr.Zero))
                {
                    if (h.IsInvalid) return null;
                    BY_HANDLE_FILE_INFORMATION fi;
                    if (!GetFileInformationByHandle(h, out fi)) return null;
                    if ((fi.dwFileAttributes & (FILE_ATTRIBUTE_DIRECTORY | FILE_ATTRIBUTE_REPARSE_POINT)) != 0 || fi.nNumberOfLinks > 1u) return null;
                    if (fi.nFileSizeHigh != 0 || fi.nFileSizeLow > (uint)maxBytes) return null;
                    string finalPath = GetFinalPathClean(h);
                    string root = ExpandShortPath(rootFolder).TrimEnd('\\') + "\\";
                    if (string.IsNullOrEmpty(finalPath) || !finalPath.StartsWith(root, StringComparison.OrdinalIgnoreCase)) return null;
                    if (!string.Equals(finalPath, ExpandShortPath(full), StringComparison.OrdinalIgnoreCase)) return null;
                    byte[] data = new byte[(int)fi.nFileSizeLow];
                    using (FileStream fs = new FileStream(h, FileAccess.Read, 4096, false))
                    {
                        int at = 0;
                        while (at < data.Length)
                        {
                            int n = fs.Read(data, at, data.Length - at);
                            if (n <= 0) return null;
                            at += n;
                        }
                    }
                    return data;
                }
            }
            catch
            {
                return null;
            }
        }

        // True when everything directly in a folder belongs to Administrators, SYSTEM or TrustedInstaller, nobody else may
        // change it, and none of it is a link. Also true for an empty folder.
        public static bool AllEntriesAdminOnly(string folder)
        {
            foreach (string entry in Directory.GetFileSystemEntries(folder))
            {
                if (!TestPathAdminOwnedOnly(entry)) return false;
            }
            return true;
        }

        // One level of a folder that ZeroHook secures: removes the links directly in it (the link itself, never what it points
        // to; nothing ZeroHook keeps there is a link) and returns the real folders in it. Throws when a link stays.
        public static string[] RemoveLinksAndListFolders(string folder)
        {
            List<string> folders = new List<string>();
            foreach (FileSystemInfo entry in new DirectoryInfo(folder).GetFileSystemInfos())
            {
                bool isFolder = (entry.Attributes & FileAttributes.Directory) != 0;
                if ((entry.Attributes & FileAttributes.ReparsePoint) == 0)
                {
                    if (isFolder) folders.Add(entry.FullName);
                }
                else if (isFolder) Directory.Delete(entry.FullName, false);
                else File.Delete(entry.FullName);
            }
            return folders.ToArray();
        }

        // Puts a copy of the running program (OwnProgram.Open in the launcher) in place as a whole: when copying fails half-way
        // (a full drive, a stick pulled out), the file from before is still there as it was. It also stays, and this throws,
        // while it is running or open.
        public static void CopyFileWhole(Stream from, string to)
        {
            if (from == null) throw new IOException("The ZeroHook.exe that is running can't be read, or it was moved while it started. Close ZeroHook and open it again.");
            string part = to + ".new";
            try
            {
                using (from)
                using (FileStream fs = new FileStream(part, FileMode.Create, FileAccess.Write, FileShare.None)) from.CopyTo(fs);
                PutFileInPlace(part, to);
            }
            finally
            {
                try { if (File.Exists(part)) File.Delete(part); } catch { }
            }
        }

        // The second half of it, for a file that lies next to its place already. Not with File.Replace: that also replaces a
        // running program, whose old file stays behind under another name, and hands the old file's internet mark on. The old
        // file is there until the new one takes its place in one step, also when that never works or the power goes.
        public static void PutFileInPlace(string part, string to)
        {
            File.SetAttributes(part, FileAttributes.Normal);
            try
            {
                FileSecurity security = new FileSecurity();
                security.SetOwner(new SecurityIdentifier("S-1-5-32-544"));
                File.SetAccessControl(part, security);
            }
            catch { }
            using (FileStream fs = new FileStream(part, FileMode.Open, FileAccess.ReadWrite, FileShare.Read)) fs.Flush(true);
            if (File.Exists(to))
            {
                File.SetAttributes(to, FileAttributes.Normal);
                using (new FileStream(to, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
            }
            // An antivirus that has just opened one of the two can hold it for a moment longer
            for (int i = 1; ; i++)
            {
                if (MoveFileExW(ToExtendedPath(Path.GetFullPath(part)), ToExtendedPath(Path.GetFullPath(to)), MOVEFILE_REPLACE_EXISTING | MOVEFILE_WRITE_THROUGH)) return;
                int err = Marshal.GetLastWin32Error();
                if (i >= 20) throw new Win32Exception(err);
                System.Threading.Thread.Sleep(50);
            }
        }

        // Writes a plain file in a folder that other programs can write to, through the one handle that was checked, as
        // ReadPlainFile reads one: no link, only one name, and really where it was asked for. expected: the content the caller
        // looked at; when another program has changed the file since, nothing is written. null: there is no such file yet.
        // Returns the new content's SHA-256.
        public static string WritePlainFile(string path, string rootFolder, byte[] expected, byte[] data)
        {
            return PutBackPlainFile(path, rootFolder, expected, data, DateTime.MinValue, (FileAttributes)0);
        }

        // The same for a file that is put back: with the time it was last changed and its attributes from before (0: as they are)
        public static string PutBackPlainFile(string path, string rootFolder, byte[] expected, byte[] data, DateTime changedUtc, FileAttributes attributes)
        {
            string full = Path.GetFullPath(path);
            if (data == null || string.IsNullOrWhiteSpace(rootFolder) || !IsLocalDrivePath(full)) throw new IOException("This file can't be written safely.");
            bool isNew = expected == null;
            using (SafeFileHandle h = CreateFileW(
                ToExtendedPath(full),
                0x80000000u | 0x40000000u | (isNew ? DELETE : 0u), // GENERIC_READ, GENERIC_WRITE
                0x00000001u, // FILE_SHARE_READ
                IntPtr.Zero,
                isNew ? 1u : OPEN_EXISTING, // CREATE_NEW
                FILE_FLAG_OPEN_REPARSE_POINT,
                IntPtr.Zero))
            {
                if (h.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error());
                bool written = false;
                try
                {
                    BY_HANDLE_FILE_INFORMATION fi;
                    string root = ExpandShortPath(rootFolder).TrimEnd('\\') + "\\";
                    string finalPath = GetFinalPathClean(h);
                    if (!GetFileInformationByHandle(h, out fi) || (fi.dwFileAttributes & (FILE_ATTRIBUTE_DIRECTORY | FILE_ATTRIBUTE_REPARSE_POINT)) != 0 ||
                        fi.nNumberOfLinks > 1u || string.IsNullOrEmpty(finalPath) || !finalPath.StartsWith(root, StringComparison.OrdinalIgnoreCase) ||
                        !string.Equals(finalPath, ExpandShortPath(full), StringComparison.OrdinalIgnoreCase))
                        throw new IOException("The file is a link or was moved, so it was left alone.");
                    FileStream fs = new FileStream(h, FileAccess.ReadWrite, 4096, false);
                    if (!isNew)
                    {
                        bool same = fs.Length == expected.Length;
                        byte[] now = new byte[same ? expected.Length : 0];
                        for (int at = 0; same && at < now.Length; )
                        {
                            int n = fs.Read(now, at, now.Length - at);
                            if (n <= 0) same = false;
                            at += n;
                        }
                        for (int i = 0; same && i < now.Length; i++) same = now[i] == expected[i];
                        if (!same) throw new IOException("Another program changed the file at this moment.");
                    }
                    fs.Position = 0;
                    fs.Write(data, 0, data.Length);
                    fs.SetLength(data.Length);
                    fs.Flush(true);
                    if (changedUtc > DateTime.MinValue)
                    {
                        FILE_BASIC_INFO bi = new FILE_BASIC_INFO();
                        bi.LastWriteTime = changedUtc.ToFileTimeUtc();
                        bi.FileAttributes = (uint)attributes;
                        SetFileInformationByHandle(h, 0, ref bi, (uint)Marshal.SizeOf(typeof(FILE_BASIC_INFO)));
                    }
                    written = true;
                }
                finally
                {
                    if (isNew && !written) MarkDeleteOnHandle(h, true);
                }
            }
            return Sha256Hex(data);
        }

        // Deletes a plain file from a folder that other programs can write to, through the one handle that was checked, as
        // ReadPlainFile reads one. expected: the content the caller has kept; a file that was changed since stays.
        public static void DeletePlainFile(string path, string rootFolder, byte[] expected)
        {
            string full = Path.GetFullPath(path);
            if (expected == null || string.IsNullOrWhiteSpace(rootFolder) || !IsLocalDrivePath(full)) throw new IOException("This file can't be deleted safely.");
            using (SafeFileHandle h = CreateFileW(
                ToExtendedPath(full),
                0x80000000u | DELETE | FILE_WRITE_ATTRIBUTES, // GENERIC_READ
                0x00000001u, // FILE_SHARE_READ
                IntPtr.Zero,
                OPEN_EXISTING,
                FILE_FLAG_OPEN_REPARSE_POINT,
                IntPtr.Zero))
            {
                if (h.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error());
                BY_HANDLE_FILE_INFORMATION fi;
                string root = ExpandShortPath(rootFolder).TrimEnd('\\') + "\\";
                string finalPath = GetFinalPathClean(h);
                if (!GetFileInformationByHandle(h, out fi) || (fi.dwFileAttributes & (FILE_ATTRIBUTE_DIRECTORY | FILE_ATTRIBUTE_REPARSE_POINT)) != 0 ||
                    fi.nNumberOfLinks > 1u || string.IsNullOrEmpty(finalPath) || !finalPath.StartsWith(root, StringComparison.OrdinalIgnoreCase) ||
                    !string.Equals(finalPath, ExpandShortPath(full), StringComparison.OrdinalIgnoreCase))
                    throw new IOException("The file is a link or was moved, so it was left alone.");
                using (FileStream fs = new FileStream(h, FileAccess.Read, 4096, false))
                {
                    bool same = fs.Length == expected.Length;
                    for (int i = 0; same && i < expected.Length; i++) same = fs.ReadByte() == expected[i];
                    if (!same) throw new IOException("Another program changed the file at this moment.");
                    ClearReadOnlyOnHandle(h, fi.dwFileAttributes);
                    if (!MarkDeleteOnHandle(h, true)) throw new Win32Exception(Marshal.GetLastWin32Error());
                }
            }
        }

        // Whether the open handle is a plain file with one name only, really where it was asked for, below rootFolder
        static bool IsPlainFileAt(SafeFileHandle h, string full, string rootFolder, out BY_HANDLE_FILE_INFORMATION fi)
        {
            string finalPath = GetFinalPathClean(h);
            return GetFileInformationByHandle(h, out fi) && (fi.dwFileAttributes & (FILE_ATTRIBUTE_DIRECTORY | FILE_ATTRIBUTE_REPARSE_POINT)) == 0 && fi.nNumberOfLinks <= 1u &&
                !string.IsNullOrEmpty(finalPath) && finalPath.StartsWith(ExpandShortPath(rootFolder).TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase) &&
                string.Equals(finalPath, ExpandShortPath(full), StringComparison.OrdinalIgnoreCase);
        }

        // Gives a plain file in a folder that other programs can write to the Read-Only mark, or takes it away, through the one
        // handle that was checked, as ReadPlainFile reads one. Its other attributes stay.
        public static void SetPlainFileReadOnly(string path, string rootFolder, bool readOnly)
        {
            string full = Path.GetFullPath(path);
            if (string.IsNullOrWhiteSpace(rootFolder) || !IsLocalDrivePath(full)) throw new IOException("This file can't be changed safely.");
            using (SafeFileHandle h = CreateFileW(ToExtendedPath(full), FILE_READ_ATTRIBUTES | FILE_WRITE_ATTRIBUTES, FILE_SHARE_ALL, IntPtr.Zero, OPEN_EXISTING, FILE_FLAG_OPEN_REPARSE_POINT, IntPtr.Zero))
            {
                if (h.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error());
                BY_HANDLE_FILE_INFORMATION fi;
                if (!IsPlainFileAt(h, full, rootFolder, out fi)) throw new IOException("The file is a link or was moved, so it was left alone.");
                bool done = true;
                if (!readOnly) done = ClearReadOnlyOnHandle(h, fi.dwFileAttributes);
                else if ((fi.dwFileAttributes & FILE_ATTRIBUTE_READONLY) == 0)
                {
                    FILE_BASIC_INFO bi = new FILE_BASIC_INFO();
                    bi.FileAttributes = (fi.dwFileAttributes & ~0x00000080u) | FILE_ATTRIBUTE_READONLY; // without FILE_ATTRIBUTE_NORMAL
                    done = SetFileInformationByHandle(h, 0, ref bi, (uint)Marshal.SizeOf(typeof(FILE_BASIC_INFO)));
                }
                if (!done) throw new Win32Exception(Marshal.GetLastWin32Error());
            }
        }

        // Writes over a plain file that another program has open right now, as far as that program lets others write to it,
        // through the handle that was checked. What was in it doesn't matter.
        public static void OverwritePlainFile(string path, string rootFolder, byte[] data)
        {
            string full = Path.GetFullPath(path);
            if (data == null || string.IsNullOrWhiteSpace(rootFolder) || !IsLocalDrivePath(full)) throw new IOException("This file can't be written safely.");
            using (SafeFileHandle h = CreateFileW(ToExtendedPath(full), 0x80000000u | 0x40000000u, FILE_SHARE_ALL, IntPtr.Zero, OPEN_EXISTING, FILE_FLAG_OPEN_REPARSE_POINT, IntPtr.Zero)) // GENERIC_READ, GENERIC_WRITE
            {
                if (h.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error());
                BY_HANDLE_FILE_INFORMATION fi;
                if (!IsPlainFileAt(h, full, rootFolder, out fi)) throw new IOException("The file is a link or was moved, so it was left alone.");
                FileStream fs = new FileStream(h, FileAccess.ReadWrite, 4096, false);
                fs.Write(data, 0, data.Length);
                fs.SetLength(data.Length);
                fs.Flush(true);
            }
        }

        // Gives an open file another name, in place of the file that has it now
        static bool RenameOnHandle(SafeFileHandle h, string to)
        {
            // FILE_RENAME_INFO: replace, a folder's handle (none), the name's length in bytes, the name
            byte[] name = Encoding.Unicode.GetBytes(ToExtendedPath(to));
            int at = IntPtr.Size * 2 + 4;
            byte[] info = new byte[at + name.Length + 2];
            info[0] = 1;
            BitConverter.GetBytes(name.Length).CopyTo(info, IntPtr.Size * 2);
            name.CopyTo(info, at);
            return SetFileInformationByHandle(h, 3, info, (uint)info.Length);
        }

        // Like WritePlainFile over a file that is there, but in one step: a program that opens it finds the old file or the
        // whole new one. The new one is made next to it and stays open until it has the old one's place. For as long as it is
        // open, Windows lets nobody rename the folder or put a link there. It takes over the old file's permissions,
        // attributes and time of creation. A file that can't be replaced, because a program has it open, is written over.
        public static void ReplacePlainFile(string path, string rootFolder, byte[] expected, byte[] data)
        {
            string full = Path.GetFullPath(path);
            if (expected == null || data == null || string.IsNullOrWhiteSpace(rootFolder) || !IsLocalDrivePath(full)) throw new IOException("This file can't be written safely.");
            BY_HANDLE_FILE_INFORMATION old, fi;
            FileSecurity rights = new FileSecurity();
            using (SafeFileHandle h = CreateFileW(ToExtendedPath(full), 0x80000000u, 0x00000001u, IntPtr.Zero, OPEN_EXISTING, FILE_FLAG_OPEN_REPARSE_POINT, IntPtr.Zero)) // GENERIC_READ, FILE_SHARE_READ
            {
                if (h.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error());
                if (!IsPlainFileAt(h, full, rootFolder, out old)) throw new IOException("The file is a link or was moved, so it was left alone.");
                if ((old.dwFileAttributes & FILE_ATTRIBUTE_READONLY) != 0) throw new IOException("The file is write-protected.");
                using (FileStream fs = new FileStream(h, FileAccess.Read, 4096, false))
                {
                    bool same = fs.Length == expected.Length;
                    for (int i = 0; same && i < expected.Length; i++) same = fs.ReadByte() == expected[i];
                    if (!same) throw new IOException("Another program changed the file at this moment.");
                    IntPtr pOwner, pDacl, pSd;
                    uint rc = GetSecurityInfo(h, 1, 4u, out pOwner, IntPtr.Zero, out pDacl, IntPtr.Zero, out pSd);
                    if (rc != 0 || pSd == IntPtr.Zero) throw new Win32Exception((int)rc);
                    try
                    {
                        byte[] sd = new byte[GetSecurityDescriptorLength(pSd)];
                        Marshal.Copy(pSd, sd, 0, sd.Length);
                        rights.SetSecurityDescriptorBinaryForm(sd, AccessControlSections.Access);
                    }
                    finally
                    {
                        LocalFree(pSd);
                    }
                }
            }
            string part = full + ".zh." + Guid.NewGuid().ToString("N").Substring(0, 8) + ".tmp";
            using (SafeFileHandle h = CreateFileW(ToExtendedPath(part), 0x80000000u | 0x40000000u | DELETE | WRITE_DAC, 0u, IntPtr.Zero, 1u, FILE_FLAG_OPEN_REPARSE_POINT, IntPtr.Zero)) // CREATE_NEW
            {
                if (h.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error());
                bool placed = false;
                try
                {
                    if (!IsPlainFileAt(h, part, rootFolder, out fi)) throw new IOException("The file is a link or was moved, so it was left alone.");
                    FileStream fs = new FileStream(h, FileAccess.ReadWrite, 4096, false);
                    fs.Write(data, 0, data.Length);
                    fs.Flush(true);
                    fs.SetAccessControl(rights);
                    FILE_BASIC_INFO bi = new FILE_BASIC_INFO();
                    bi.CreationTime = ((long)old.ftCreationTimeHigh << 32) | old.ftCreationTimeLow;
                    bi.FileAttributes = old.dwFileAttributes;
                    SetFileInformationByHandle(h, 0, ref bi, (uint)Marshal.SizeOf(typeof(FILE_BASIC_INFO)));
                    for (int i = 1; !placed && i <= 3; i++)
                    {
                        placed = RenameOnHandle(h, full);
                        if (!placed) System.Threading.Thread.Sleep(40);
                    }
                }
                finally
                {
                    if (!placed) MarkDeleteOnHandle(h, true);
                }
                if (placed) return;
            }
            WritePlainFile(path, rootFolder, expected, data);
        }

        // As Get-FileSha256Hex writes it
        public static string Sha256Hex(byte[] data)
        {
            using (System.Security.Cryptography.SHA256 sha = System.Security.Cryptography.SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(data)).Replace("-", "");
        }

        // What File.WriteAllText would write: the encoding's mark at the start, when it has one, and the text
        public static byte[] TextBytes(string text, Encoding encoding)
        {
            byte[] mark = encoding.GetPreamble();
            byte[] body = encoding.GetBytes(text ?? "");
            byte[] all = new byte[mark.Length + body.Length];
            Buffer.BlockCopy(mark, 0, all, 0, mark.Length);
            Buffer.BlockCopy(body, 0, all, mark.Length, body.Length);
            return all;
        }

        // Verifies on an open FILE_FLAG_OPEN_REPARSE_POINT handle that path is a regular non-reparse file,
        // optionally single-link, whose canonical final path matches fullPath (and expectedRootPrefix if provided).
        public static bool CheckFileSafeHandle(string path, string expectedRootPrefix, bool requireSingleLink)
        {
            if (string.IsNullOrWhiteSpace(path)) return false;
            string full;
            try { full = Path.GetFullPath(path); } catch { return false; }
            if (!IsLocalDrivePath(full)) return false;
            try
            {
                using (SafeFileHandle h = CreateFileW(
                    ToExtendedPath(full),
                    FILE_READ_ATTRIBUTES,
                    FILE_SHARE_ALL,
                    IntPtr.Zero,
                    OPEN_EXISTING,
                    FILE_FLAG_OPEN_REPARSE_POINT,
                    IntPtr.Zero))
                {
                    if (h.IsInvalid) return false;
                    BY_HANDLE_FILE_INFORMATION fi;
                    if (!GetFileInformationByHandle(h, out fi)) return false;
                    if ((fi.dwFileAttributes & FILE_ATTRIBUTE_DIRECTORY) != 0) return false;
                    if ((fi.dwFileAttributes & FILE_ATTRIBUTE_REPARSE_POINT) != 0 && !IsSafeCloudReparsePath(full, h)) return false;
                    if (requireSingleLink && fi.nNumberOfLinks > 1u) return false;
                    string finalPath = GetFinalPathClean(h);
                    string expectedFull = ExpandShortPath(full);
                    if (string.IsNullOrEmpty(finalPath)) return false;
                    if (!string.Equals(finalPath, expectedFull, StringComparison.OrdinalIgnoreCase)) return false;
                    if (!string.IsNullOrWhiteSpace(expectedRootPrefix))
                    {
                        string root = ExpandShortPath(expectedRootPrefix).TrimEnd('\\') + "\\";
                        if (!finalPath.StartsWith(root, StringComparison.OrdinalIgnoreCase)) return false;
                    }
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }

        static bool IsProtectedRootRedirect(string finalPath, string expectedFull)
        {
            string[] roots = new string[] {
                Environment.GetFolderPath(Environment.SpecialFolder.Windows),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData)
            };
            for (int i = 0; i < roots.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(roots[i])) continue;
                string r = roots[i].TrimEnd('\\') + "\\";
                if (finalPath.StartsWith(r, StringComparison.OrdinalIgnoreCase) &&
                    !expectedFull.StartsWith(r, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        // Opens the target DLL with FILE_FLAG_OPEN_REPARSE_POINT, validates handle attributes/link-count/final path,
        // and applies or removes ZeroHook's Deny ReadAndExecute ACE directly on that open handle (zero TOCTOU).
        public static bool ApplyOrRestoreDenyReadExecHandle(
            string path, bool applyDeny, bool interactiveOnly, bool requireSingleLink, bool requireExactFinalPath)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("Empty DLL path.");
            string full = Path.GetFullPath(path);
            if (!IsLocalDrivePath(full)) throw new UnauthorizedAccessException("Refused non-local DLL path: " + path);
            string expectedFull = ExpandShortPath(full);

            bool impersonated = false;
            IntPtr threadToken = IntPtr.Zero;
            bool lockTaken = false;
            IntPtr procToken = IntPtr.Zero;
            TOKEN_PRIVILEGES prevBackup = new TOKEN_PRIVILEGES();
            bool backupEnabled = false;
            TOKEN_PRIVILEGES prevRestore = new TOKEN_PRIVILEGES();
            bool restoreEnabled = false;
            try
            {
                SafeFileHandle h = CreateFileW(
                    ToExtendedPath(full),
                    READ_CONTROL | WRITE_DAC | FILE_READ_ATTRIBUTES,
                    FILE_SHARE_ALL,
                    IntPtr.Zero,
                    OPEN_EXISTING,
                    FILE_FLAG_OPEN_REPARSE_POINT | FILE_FLAG_BACKUP_SEMANTICS,
                    IntPtr.Zero);
                int openErr = h.IsInvalid ? Marshal.GetLastWin32Error() : 0;
                if (h.IsInvalid && openErr == 5)
                {
                    h.Dispose();
                    // Prefer thread-scoped impersonation token so SeBackupPrivilege/SeRestorePrivilege never mutate
                    // the process-wide token across concurrent threads; fall back to locked process token only if needed.
                    if (ImpersonateSelf(2)) // SecurityImpersonation
                    {
                        impersonated = true;
                        if (OpenThreadToken(GetCurrentThread(), TOKEN_ADJUST_PRIVILEGES | TOKEN_QUERY, true, out threadToken) && threadToken != IntPtr.Zero)
                        {
                            TOKEN_PRIVILEGES tmp1, tmp2;
                            TryEnablePrivilegeOnToken(threadToken, "SeBackupPrivilege", out tmp1);
                            TryEnablePrivilegeOnToken(threadToken, "SeRestorePrivilege", out tmp2);
                        }
                    }
                    else
                    {
                        System.Threading.Monitor.Enter(_privSync, ref lockTaken);
                        if (OpenProcessToken(GetCurrentProcess(), TOKEN_ADJUST_PRIVILEGES | TOKEN_QUERY, out procToken) && procToken != IntPtr.Zero)
                        {
                            backupEnabled = TryEnablePrivilegeOnToken(procToken, "SeBackupPrivilege", out prevBackup);
                            restoreEnabled = TryEnablePrivilegeOnToken(procToken, "SeRestorePrivilege", out prevRestore);
                        }
                    }
                    h = CreateFileW(
                        ToExtendedPath(full),
                        READ_CONTROL | WRITE_DAC | FILE_READ_ATTRIBUTES,
                        FILE_SHARE_ALL,
                        IntPtr.Zero,
                        OPEN_EXISTING,
                        FILE_FLAG_OPEN_REPARSE_POINT | FILE_FLAG_BACKUP_SEMANTICS,
                        IntPtr.Zero);
                    openErr = h.IsInvalid ? Marshal.GetLastWin32Error() : 0;
                }
                if (h.IsInvalid)
                {
                    h.Dispose();
                    throw new Win32Exception(openErr);
                }
                using (h)
                {
                    BY_HANDLE_FILE_INFORMATION fi;
                    if (!GetFileInformationByHandle(h, out fi))
                        throw new Win32Exception(Marshal.GetLastWin32Error());
                    if ((fi.dwFileAttributes & FILE_ATTRIBUTE_REPARSE_POINT) != 0)
                        throw new UnauthorizedAccessException("Refused reparse-point DLL path: " + path);
                    if ((fi.dwFileAttributes & FILE_ATTRIBUTE_DIRECTORY) != 0)
                        throw new UnauthorizedAccessException("Refused directory target for DLL ACL: " + path);
                    if (requireSingleLink && fi.nNumberOfLinks > 1u)
                        throw new UnauthorizedAccessException("Refused multi-link DLL path: " + path);

                    string finalPath = GetFinalPathClean(h);
                    if (string.IsNullOrEmpty(finalPath) || !IsLocalDrivePath(finalPath))
                        throw new UnauthorizedAccessException("Refused unverifiable final DLL path: " + path);

                    if (!requireSingleLink && fi.nNumberOfLinks > 1u)
                    {
                        // Legitimate admin-owned hardlink (e.g. DriverStore <-> System32): GetFinalPathNameByHandleW
                        // returns one of the sibling link names; verify same DLL filename and admin-owned canonical folder.
                        if (!string.Equals(Path.GetFileName(finalPath), Path.GetFileName(expectedFull), StringComparison.OrdinalIgnoreCase))
                            throw new UnauthorizedAccessException("Refused renamed hardlinked DLL target: " + path);
                        string finalDir = Path.GetDirectoryName(finalPath);
                        if (string.IsNullOrEmpty(finalDir) || !TestPathAdminOwnedOnly(finalDir))
                            throw new UnauthorizedAccessException("Refused hardlinked DLL resolving outside admin-owned directory: " + path);
                    }
                    else if (requireExactFinalPath)
                    {
                        if (!string.Equals(finalPath, expectedFull, StringComparison.OrdinalIgnoreCase))
                            throw new UnauthorizedAccessException("Refused redirected DLL path: " + path);
                    }
                    else
                    {
                        if (!string.Equals(Path.GetFileName(finalPath), Path.GetFileName(expectedFull), StringComparison.OrdinalIgnoreCase))
                            throw new UnauthorizedAccessException("Refused renamed final DLL target: " + path);
                        if (IsProtectedRootRedirect(finalPath, expectedFull))
                            throw new UnauthorizedAccessException("Refused DLL target redirecting into protected system directory: " + path);
                    }

                    HandleFileSecurity sec = new HandleFileSecurity(h);
                    return sec.ApplyOrRestoreDeny(h, applyDeny, interactiveOnly);
                }
            }
            finally
            {
                if (threadToken != IntPtr.Zero) CloseHandle(threadToken);
                if (impersonated) try { RevertToSelf(); } catch { }
                if (procToken != IntPtr.Zero)
                {
                    try
                    {
                        if (restoreEnabled && prevRestore.PrivilegeCount > 0u)
                            AdjustTokenPrivileges(procToken, false, ref prevRestore, 0u, IntPtr.Zero, IntPtr.Zero);
                        if (backupEnabled && prevBackup.PrivilegeCount > 0u)
                            AdjustTokenPrivileges(procToken, false, ref prevBackup, 0u, IntPtr.Zero, IntPtr.Zero);
                    }
                    catch { }
                    finally { CloseHandle(procToken); }
                }
                if (lockTaken) System.Threading.Monitor.Exit(_privSync);
            }
        }

        // Expands 8.3 short filenames (e.g. C:\PROGRA~1\...) even if trailing path segments do not yet exist.
        public static string ExpandShortPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return path;
            string full;
            try { full = Path.GetFullPath(path); } catch { return path; }
            if (!IsLocalDrivePath(full)) return full;
            string cur = full.TrimEnd('\\');
            if (cur.Length == 2 && cur[1] == ':') cur += "\\";
            List<string> tail = new List<string>();
            while (cur.Length > 3 && !File.Exists(cur) && !Directory.Exists(cur))
            {
                string leaf = Path.GetFileName(cur);
                string par = Path.GetDirectoryName(cur);
                if (string.IsNullOrEmpty(par) || string.Equals(par, cur, StringComparison.OrdinalIgnoreCase)) break;
                tail.Add(leaf);
                cur = par;
            }
            if (File.Exists(cur) || Directory.Exists(cur))
            {
                StringBuilder sb = new StringBuilder(1024);
                uint len = GetLongPathNameW(cur, sb, (uint)sb.Capacity);
                if (len >= (uint)sb.Capacity && len <= 32768u)
                {
                    sb.EnsureCapacity((int)len + 2);
                    len = GetLongPathNameW(cur, sb, (uint)sb.Capacity);
                }
                if (len > 0 && len < (uint)sb.Capacity) cur = sb.ToString();
            }
            for (int i = tail.Count - 1; i >= 0; i--)
                cur = Path.Combine(cur, tail[i]);
            return cur;
        }

        static bool HasAnyAncestorReparsePoint(string fullPath)
        {
            try
            {
                string cur = fullPath.TrimEnd('\\');
                while (cur.Length > 3)
                {
                    uint attrs = GetFileAttributesW(ToExtendedPath(cur));
                    if (attrs == INVALID_FILE_ATTRIBUTES)
                    {
                        int err = Marshal.GetLastWin32Error();
                        if (err != 2 && err != 3) return true; // fail closed on ERROR_ACCESS_DENIED etc.
                    }
                    else if ((attrs & FILE_ATTRIBUTE_REPARSE_POINT) != 0)
                    {
                        return true;
                    }
                    string par = Path.GetDirectoryName(cur);
                    if (string.IsNullOrEmpty(par) || string.Equals(par, cur, StringComparison.OrdinalIgnoreCase)) break;
                    cur = par;
                }
            }
            catch { return true; }
            return false;
        }

        static bool ClearReadOnlyOnHandle(SafeFileHandle h, uint curAttrs)
        {
            if ((curAttrs & FILE_ATTRIBUTE_READONLY) == 0) return true;
            FILE_BASIC_INFO bi = new FILE_BASIC_INFO();
            uint nextAttrs = curAttrs & ~FILE_ATTRIBUTE_READONLY;
            if (nextAttrs == 0) nextAttrs = 0x00000080u; // FILE_ATTRIBUTE_NORMAL
            bi.FileAttributes = nextAttrs;
            return SetFileInformationByHandle(h, 0, ref bi, (uint)Marshal.SizeOf(typeof(FILE_BASIC_INFO)));
        }

        // delete false takes the mark off again
        static bool MarkDeleteOnHandle(SafeFileHandle h, bool delete)
        {
            FILE_DISPOSITION_INFO di = new FILE_DISPOSITION_INFO();
            if (delete) di.DeleteFile = 1;
            return SetFileInformationByHandle(h, 4, ref di, (uint)Marshal.SizeOf(typeof(FILE_DISPOSITION_INFO)));
        }

        // What the files of one cache entry have in common: DirectX keeps a database with a -wal and a -shm file (before
        // late 2025: .idx, .val and .lock), NVIDIA's OpenGL and Vulkan cache a .toc and a .bin. Null for any other file.
        static readonly string[] CacheSetEnds = new string[] { ".dxcache-wal", ".dxcache-shm", ".dxcache-journal", ".dxcache", ".idx", ".val", ".lock", ".toc", ".bin" };

        static string GetCacheSetName(string name)
        {
            for (int i = 0; i < CacheSetEnds.Length; i++)
                if (name.Length > CacheSetEnds[i].Length && name.EndsWith(CacheSetEnds[i], StringComparison.OrdinalIgnoreCase))
                    return name.Substring(0, name.Length - CacheSetEnds[i].Length);
            return null;
        }

        // Opens one cache file for deleting, without following links, and checks on the open handle that it is a plain file
        // in its place below the cache's folder. Null when it isn't (isUnsafe) or can't be opened. share 0: not while any
        // program has it open.
        static SafeFileHandle OpenCacheFile(string path, string rootPrefix, uint share, StringBuilder pathSb, out BY_HANDLE_FILE_INFORMATION info, out bool isUnsafe)
        {
            isUnsafe = false;
            info = new BY_HANDLE_FILE_INFORMATION();
            string ext = ToExtendedPath(path);
            SafeFileHandle h = CreateFileW(ext, DELETE | FILE_READ_ATTRIBUTES | FILE_WRITE_ATTRIBUTES, share, IntPtr.Zero, OPEN_EXISTING, FILE_FLAG_OPEN_REPARSE_POINT, IntPtr.Zero);
            if (h.IsInvalid && Marshal.GetLastWin32Error() == 5)
            {
                h.Dispose();
                h = CreateFileW(ext, DELETE | FILE_READ_ATTRIBUTES, share, IntPtr.Zero, OPEN_EXISTING, FILE_FLAG_OPEN_REPARSE_POINT, IntPtr.Zero);
            }
            if (h.IsInvalid) { h.Dispose(); return null; }
            if (GetFileInformationByHandle(h, out info) && (info.dwFileAttributes & (FILE_ATTRIBUTE_REPARSE_POINT | FILE_ATTRIBUTE_DIRECTORY)) == 0)
            {
                string final = GetFinalPathClean(h, pathSb);
                if (string.Equals(final, path, StringComparison.OrdinalIgnoreCase) && final.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase)) return h;
            }
            h.Dispose();
            isUnsafe = true;
            return null;
        }

        // Deletes the files of one cache entry: all of them, or none when a program has one of them open. A file that
        // stands alone is also deleted while a program that allows it has it open.
        static void DeleteCacheSet(List<string> files, string rootPrefix, StringBuilder pathSb, CacheCleanResult res)
        {
            List<SafeFileHandle> open = new List<SafeFileHandle>();
            try
            {
                long bytes = 0;
                uint share = files.Count > 1 ? 0u : FILE_SHARE_ALL;
                List<uint> attrs = new List<uint>();
                foreach (string f in files)
                {
                    BY_HANDLE_FILE_INFORMATION fi;
                    bool isUnsafe;
                    SafeFileHandle h = OpenCacheFile(f, rootPrefix, share, pathSb, out fi, out isUnsafe);
                    if (h == null)
                    {
                        if (isUnsafe) res.SkippedUnsafe++;
                        res.SkippedFiles += files.Count;
                        return;
                    }
                    open.Add(h);
                    attrs.Add(fi.dwFileAttributes);
                    bytes += ((long)fi.nFileSizeHigh << 32) | fi.nFileSizeLow;
                }
                int marked = 0;
                while (marked < open.Count)
                {
                    ClearReadOnlyOnHandle(open[marked], attrs[marked]);
                    if (!MarkDeleteOnHandle(open[marked], true)) break;
                    marked++;
                }
                if (marked < open.Count)
                {
                    for (int i = 0; i < marked; i++) MarkDeleteOnHandle(open[i], false);
                    res.SkippedFiles += files.Count;
                    return;
                }
                res.DeletedFiles += files.Count;
                res.FreedBytes += bytes;
            }
            finally
            {
                foreach (SafeFileHandle h in open) h.Dispose();
            }
        }

        // Removes a folder of a cache when nothing is left in it (Windows refuses otherwise), on a checked open handle
        static void DeleteEmptyCacheFolder(string sub, string rootPrefix, StringBuilder pathSb)
        {
            if (!sub.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase)) return;
            try
            {
                using (SafeFileHandle sh = CreateFileW(
                    ToExtendedPath(sub),
                    DELETE | FILE_READ_ATTRIBUTES | FILE_WRITE_ATTRIBUTES,
                    FILE_SHARE_ALL,
                    IntPtr.Zero,
                    OPEN_EXISTING,
                    FILE_FLAG_BACKUP_SEMANTICS | FILE_FLAG_OPEN_REPARSE_POINT,
                    IntPtr.Zero))
                {
                    if (sh.IsInvalid) return;
                    BY_HANDLE_FILE_INFORMATION sfi;
                    if (!GetFileInformationByHandle(sh, out sfi) ||
                        (sfi.dwFileAttributes & FILE_ATTRIBUTE_DIRECTORY) == 0 ||
                        (sfi.dwFileAttributes & FILE_ATTRIBUTE_REPARSE_POINT) != 0)
                        return;
                    string sFinal = GetFinalPathClean(sh, pathSb).TrimEnd('\\');
                    if (!string.Equals(sFinal, sub, StringComparison.OrdinalIgnoreCase) ||
                        !sFinal.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase))
                        return;
                    if ((sfi.dwFileAttributes & FILE_ATTRIBUTE_READONLY) != 0)
                        ClearReadOnlyOnHandle(sh, sfi.dwFileAttributes);
                    MarkDeleteOnHandle(sh, true);
                }
            }
            catch { }
        }

        // Counts the files of one cache folder and its subfolders. Follows no links. Only looks.
        public static CacheFolderInfo MeasureCacheDirectory(string rootPath)
        {
            CacheFolderInfo info = new CacheFolderInfo();
            if (string.IsNullOrWhiteSpace(rootPath)) return info;
            Stack<DirectoryInfo> todo = new Stack<DirectoryInfo>();
            try
            {
                string rootFull = ExpandShortPath(rootPath).TrimEnd('\\');
                if (!IsLocalDrivePath(rootFull + "\\") || rootFull.Length <= 3 || !Directory.Exists(rootFull)) return info;
                info.Moved = HasAnyAncestorReparsePoint(rootFull);
                if (info.Moved) return info;
                info.Exists = true;
                todo.Push(new DirectoryInfo(rootFull));
            }
            catch { return info; }
            while (todo.Count > 0)
            {
                try
                {
                    foreach (FileSystemInfo e in todo.Pop().EnumerateFileSystemInfos())
                    {
                        if ((e.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                        DirectoryInfo sub = e as DirectoryInfo;
                        if (sub != null) { todo.Push(sub); continue; }
                        try { info.Bytes += ((FileInfo)e).Length; info.Files++; } catch { }
                    }
                }
                catch { }
            }
            return info;
        }

        // Windows' own SQLite, for the databases of DirectX's shader cache
        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.StdCall)]
        static extern int sqlite3_open_v2(byte[] name, out IntPtr db, int flags, IntPtr vfs);
        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.StdCall)]
        static extern int sqlite3_close_v2(IntPtr db);
        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.StdCall)]
        static extern int sqlite3_prepare_v2(IntPtr db, byte[] sql, int bytes, out IntPtr query, IntPtr tail);
        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.StdCall)]
        static extern int sqlite3_step(IntPtr query);
        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.StdCall)]
        static extern int sqlite3_finalize(IntPtr query);
        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.StdCall)]
        static extern IntPtr sqlite3_column_text(IntPtr query, int column);
        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.StdCall)]
        static extern int sqlite3_column_bytes(IntPtr query, int column);
        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.StdCall)]
        static extern int sqlite3_limit(IntPtr db, int id, int newValue);

        // The first column of a query's rows as text. Null when SQLite can't run it.
        static List<string> ReadSql(IntPtr db, string sql)
        {
            IntPtr query = IntPtr.Zero;
            try
            {
                if (sqlite3_prepare_v2(db, Encoding.UTF8.GetBytes(sql + "\0"), -1, out query, IntPtr.Zero) != 0) return null;
                List<string> rows = new List<string>();
                int rc;
                while ((rc = sqlite3_step(query)) == 100) // SQLITE_ROW
                {
                    IntPtr text = sqlite3_column_text(query, 0);
                    int bytes = sqlite3_column_bytes(query, 0);
                    if (text == IntPtr.Zero || bytes <= 0 || bytes > 65536) { rows.Add(""); continue; }
                    byte[] raw = new byte[bytes];
                    Marshal.Copy(text, raw, 0, bytes);
                    rows.Add(Encoding.UTF8.GetString(raw));
                }
                return rc == 101 ? rows : null; // SQLITE_DONE
            }
            finally
            {
                if (query != IntPtr.Zero) sqlite3_finalize(query);
            }
        }

        // The programs that a DirectX shader cache says it belongs to. Only reads, without locking the file or touching the
        // ones next to it ("immutable"). Null when it can't be read.
        static List<string> ReadCachePrograms(string database)
        {
            IntPtr db = IntPtr.Zero;
            try
            {
                string uri = "file:///" + database.Replace("%", "%25").Replace("?", "%3f").Replace("#", "%23").Replace('\\', '/') + "?immutable=1";
                if (sqlite3_open_v2(Encoding.UTF8.GetBytes(uri + "\0"), out db, 0x1 | 0x40, IntPtr.Zero) != 0) return null; // READONLY | URI
                // Any program of the user can write these files: only a plain table is read, with no text over 1 MB
                sqlite3_limit(db, 0, 1000000); // SQLITE_LIMIT_LENGTH
                ReadSql(db, "PRAGMA trusted_schema=OFF");
                List<string> plain = ReadSql(db, "SELECT 1 FROM sqlite_master WHERE type='table' AND name='app_id' AND rootpage>0");
                if (plain == null || plain.Count != 1) return null;
                return ReadSql(db, "SELECT exe_path FROM app_id LIMIT 1000");
            }
            catch (DllNotFoundException) { return null; }
            catch (EntryPointNotFoundException) { return null; }
            finally
            {
                if (db != IntPtr.Zero) sqlite3_close_v2(db);
            }
        }

        // The program of a DirectX shader cache when it is gone for sure: every path that the cache names is on a drive that
        // is there and goes through no link (its target could be away), and Windows says that the file isn't there. Null in
        // every other case.
        static string GetGoneProgram(string database)
        {
            List<string> paths = ReadCachePrograms(database);
            if (paths == null || paths.Count == 0) return null;
            foreach (string p in paths)
            {
                if (!IsLocalDrivePath(p)) return null;
                DriveInfo drive = new DriveInfo(p.Substring(0, 1));
                if ((drive.DriveType != DriveType.Fixed && drive.DriveType != DriveType.Removable) || !drive.IsReady) return null;
                if (GetFileAttributesW(ToExtendedPath(p)) != INVALID_FILE_ATTRIBUTES) return null;
                int err = Marshal.GetLastWin32Error();
                if ((err != 2 && err != 3) || HasAnyAncestorReparsePoint(p)) return null; // only "file not found" and "path not found" count
            }
            return paths[0];
        }

        static GoneCacheInfo WalkGoneCaches(string rootPath, CacheCleanResult res)
        {
            GoneCacheInfo info = new GoneCacheInfo();
            if (string.IsNullOrWhiteSpace(rootPath)) return info;
            string rootFull;
            string[] dirs;
            try
            {
                rootFull = ExpandShortPath(rootPath).TrimEnd('\\');
                if (!IsLocalDrivePath(rootFull + "\\") || rootFull.Length <= 3 || !Directory.Exists(rootFull) || HasAnyAncestorReparsePoint(rootFull)) return info;
                dirs = Directory.GetDirectories(rootFull);
            }
            catch { return info; }
            string rootPrefix = rootFull + "\\";
            StringBuilder pathSb = new StringBuilder(1024);
            List<string> programs = new List<string>();
            foreach (string dir in dirs)
            {
                bool deleted = false;
                try
                {
                    if ((File.GetAttributes(dir) & FileAttributes.ReparsePoint) != 0) continue;
                    string[] all = Directory.GetFiles(dir);
                    foreach (string database in all)
                    {
                        if (!database.EndsWith(".dxcache", StringComparison.OrdinalIgnoreCase) || (File.GetAttributes(database) & FileAttributes.ReparsePoint) != 0) continue;
                        string setName = GetCacheSetName(Path.GetFileName(database));
                        if (setName == null) continue;
                        string gone = GetGoneProgram(database);
                        if (gone == null) continue;
                        List<string> files = new List<string>();
                        foreach (string f in all)
                        {
                            if (!string.Equals(GetCacheSetName(Path.GetFileName(f)), setName, StringComparison.OrdinalIgnoreCase)) continue;
                            files.Add(f);
                            info.Bytes += new FileInfo(f).Length;
                        }
                        info.Caches++;
                        info.Files += files.Count;
                        string program = gone.Substring(gone.LastIndexOf('\\') + 1);
                        if (program.Length > 0 && !programs.Contains(program)) programs.Add(program);
                        if (res != null) { DeleteCacheSet(files, rootPrefix, pathSb, res); deleted = true; }
                    }
                }
                catch { }
                if (deleted) DeleteEmptyCacheFolder(dir, rootPrefix, pathSb);
            }
            info.Programs = programs.ToArray();
            return info;
        }

        // DirectX's shader caches of programs that are gone. rootPath: the D3DSCache folder. Only looks.
        public static GoneCacheInfo FindGoneCaches(string rootPath)
        {
            return WalkGoneCaches(rootPath, null);
        }

        // Deletes them, after looking again, each with the files that belong to it
        public static CacheCleanResult CleanGoneCaches(string rootPath)
        {
            CacheCleanResult res = new CacheCleanResult();
            WalkGoneCaches(rootPath, res);
            return res;
        }

        // Handle-based recursive cache cleaner: verifies every directory and file on an open FILE_FLAG_OPEN_REPARSE_POINT
        // handle (GetFileInformationByHandle + GetFinalPathNameByHandleW) and clears ReadOnly / deletes via
        // SetFileInformationByHandle on that same verified handle (immune to junction-swap TOCTOU).
        public static CacheCleanResult CleanCacheDirectorySafe(string rootPath)
        {
            CacheCleanResult res = new CacheCleanResult();
            if (string.IsNullOrWhiteSpace(rootPath)) { res.AbortedRootUnsafe = true; return res; }
            string rootFull;
            try { rootFull = ExpandShortPath(rootPath).TrimEnd('\\'); }
            catch { res.AbortedRootUnsafe = true; return res; }
            if (!IsLocalDrivePath(rootFull + "\\") || rootFull.Length <= 3) { res.AbortedRootUnsafe = true; return res; }
            if (!Directory.Exists(rootFull)) return res;
            if (HasAnyAncestorReparsePoint(rootFull)) { res.AbortedRootUnsafe = true; return res; }
            StringBuilder pathSb = new StringBuilder(1024);

            using (SafeFileHandle rootH = CreateFileW(
                ToExtendedPath(rootFull),
                FILE_READ_ATTRIBUTES,
                FILE_SHARE_ALL,
                IntPtr.Zero,
                OPEN_EXISTING,
                FILE_FLAG_BACKUP_SEMANTICS | FILE_FLAG_OPEN_REPARSE_POINT,
                IntPtr.Zero))
            {
                if (rootH.IsInvalid) { res.AbortedRootUnsafe = true; return res; }
                BY_HANDLE_FILE_INFORMATION rfi;
                if (!GetFileInformationByHandle(rootH, out rfi) ||
                    (rfi.dwFileAttributes & FILE_ATTRIBUTE_DIRECTORY) == 0 ||
                    (rfi.dwFileAttributes & FILE_ATTRIBUTE_REPARSE_POINT) != 0)
                {
                    res.AbortedRootUnsafe = true;
                    return res;
                }
                string rootFinal = GetFinalPathClean(rootH, pathSb).TrimEnd('\\');
                if (!string.Equals(rootFinal, rootFull, StringComparison.OrdinalIgnoreCase))
                {
                    res.AbortedRootUnsafe = true;
                    return res;
                }
            }

            string rootPrefix = rootFull + "\\";
            Stack<KeyValuePair<string, int>> stack = new Stack<KeyValuePair<string, int>>();
            List<string> subDirs = new List<string>();
            stack.Push(new KeyValuePair<string, int>(rootFull, 0));
            int visited = 0;

            while (stack.Count > 0 && visited < 250000)
            {
                KeyValuePair<string, int> item = stack.Pop();
                string curDir = item.Key;
                int depth = item.Value;
                if (depth > 32) { res.SkippedUnsafe++; continue; }

                // Verify the directory itself on a no-follow handle before enumerating it.
                using (SafeFileHandle dirH = CreateFileW(
                    ToExtendedPath(curDir),
                    FILE_READ_ATTRIBUTES,
                    FILE_SHARE_ALL,
                    IntPtr.Zero,
                    OPEN_EXISTING,
                    FILE_FLAG_BACKUP_SEMANTICS | FILE_FLAG_OPEN_REPARSE_POINT,
                    IntPtr.Zero))
                {
                    if (dirH.IsInvalid) continue;
                    BY_HANDLE_FILE_INFORMATION dfi;
                    if (!GetFileInformationByHandle(dirH, out dfi) ||
                        (dfi.dwFileAttributes & FILE_ATTRIBUTE_DIRECTORY) == 0 ||
                        (dfi.dwFileAttributes & FILE_ATTRIBUTE_REPARSE_POINT) != 0)
                    {
                        res.SkippedUnsafe++;
                        continue;
                    }
                    string dirFinal = GetFinalPathClean(dirH, pathSb).TrimEnd('\\');
                    if (!string.Equals(dirFinal, curDir, StringComparison.OrdinalIgnoreCase) ||
                        (!string.Equals(dirFinal, rootFull, StringComparison.OrdinalIgnoreCase) &&
                         !dirFinal.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase)))
                    {
                        res.SkippedUnsafe++;
                        continue;
                    }
                }

                Dictionary<string, List<string>> sets = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
                WIN32_FIND_DATAW fd;
                IntPtr hFind = FindFirstFileExW(ToExtendedPath(curDir) + @"\*", 1, out fd, 0, IntPtr.Zero, 2u);
                if (hFind == INVALID_HANDLE_VALUE) continue;
                try
                {
                    do
                    {
                        string name = fd.cFileName;
                        if (string.IsNullOrEmpty(name) || name == "." || name == "..") continue;
                        visited++;
                        if (visited > 250000) break;

                        if ((fd.dwFileAttributes & FILE_ATTRIBUTE_REPARSE_POINT) != 0)
                        {
                            res.SkippedUnsafe++;
                            if ((fd.dwFileAttributes & FILE_ATTRIBUTE_DIRECTORY) == 0) res.SkippedFiles++;
                            continue;
                        }

                        string childPath = curDir + "\\" + name;
                        if ((fd.dwFileAttributes & FILE_ATTRIBUTE_DIRECTORY) != 0)
                        {
                            stack.Push(new KeyValuePair<string, int>(childPath, depth + 1));
                            subDirs.Add(childPath);
                        }
                        else
                        {
                            // Files that belong together are deleted together, once the whole folder was listed
                            string setName = GetCacheSetName(name);
                            if (setName == null)
                            {
                                DeleteCacheSet(new List<string>(new string[] { childPath }), rootPrefix, pathSb, res);
                                continue;
                            }
                            List<string> set;
                            if (!sets.TryGetValue(setName, out set)) { set = new List<string>(); sets.Add(setName, set); }
                            set.Add(childPath);
                        }
                    } while (FindNextFileW(hFind, out fd));
                }
                finally
                {
                    FindClose(hFind);
                }
                foreach (List<string> files in sets.Values) DeleteCacheSet(files, rootPrefix, pathSb, res);
            }

            // Bottom-up empty subdirectory removal via verified open handle (never deletes rootFull).
            for (int si = subDirs.Count - 1; si >= 0; si--) DeleteEmptyCacheFolder(subDirs[si], rootPrefix, pathSb);

            return res;
        }
    }
}

namespace ZeroHook
{
    using System.Collections;
    using System.Diagnostics;
    using System.ServiceProcess;
    using System.Text.RegularExpressions;
    using System.Threading;
    using Microsoft.Win32;

    // One entry of the PC's list of installed programs
    public sealed class InstalledProgram
    {
        public string SubKeyName { get; set; }
        public string DisplayName { get; set; }
        public string DisplayVersion { get; set; }
        public string Publisher { get; set; }
        public string InstallLocation { get; set; }
        public string DisplayIcon { get; set; }
        public string UninstallString { get; set; }
    }

    public sealed class ServiceEntry
    {
        public string Name;
        public string DisplayName;
        public string Status;
    }

    // The folder of a launcher or an overlay tool that was found outside the default paths
    public sealed class AppFolder
    {
        public string Group { get; set; }
        public string Path { get; set; }
        public string PathLower { get; set; }
        public string Source { get; set; }
    }

    // What the search has to say in ZeroHook's log, in the order it happened: a line (Message), something that couldn't be read
    // (Context, Target, Error), a drive that isn't there (Drive), or a list that wasn't handed in (Missing)
    public sealed class SearchNote
    {
        public string Message;
        public string Context;
        public string Target;
        public Exception Error;
        public string Drive;
        public string Missing;
    }

    // The search for overlay DLLs: which folders belong to launchers and overlay tools, and the walk through them. It only reads.
    // ZeroHook.ps1 hands in the lists and the rules that it needs elsewhere too (New-OverlaySearch), keeps what was found, and
    // looks itself at what is blocked. The first check of the start gets its answer from a thread of its own (Start).
    public sealed class OverlaySearch
    {
        // --- Handed in ---
        public Hashtable[] Sources;             // $AppFolderSources
        public string[] BasePaths;              // the default folders
        public string[] LayerKeys;              // where Vulkan layers are registered
        public string UserRoot;                 // the registry of the account ZeroHook works for
        public string[] Names;                  // the files to look for
        public HashSet<string> SkipNames;       // names of folders that never hold a DLL
        public string LeftOutPattern;           // folders the search never goes into, such as game libraries
        public string[] MoreBroadFolders;       // another account's folders that are too broad to search
        public Func<string, bool> AccountPath;  // set when the account can't be trusted with paths: whether one that its registry names may be used
        public bool AsSystem;                   // programs of every session count, not only those of ZeroHook's own
        public bool Debug;
        public InstalledProgram[] Programs;     // read here when nobody hands them in

        // --- Found ---
        public AppFolder[] AppFolders;          // the longest path first, so that the most specific folder decides
        public HashSet<string> LeftOutFolders;  // subfolders of these apps that are never searched
        public string[] RtssFolders;
        public string RtssSign;                 // changes with everything FindRenamedHooks goes by
        public string[] HookCandidates;         // RTSS hooks under another name, before the rule for files ZeroHook may change
        public string SteamRoot;
        public HashSet<string> Shallow;         // folders of which only their own files are looked at
        public string[] SearchPaths;
        public readonly List<FileInfo> Files = new List<FileInfo>();
        public readonly HashSet<string> Seen = Set();
        public int Skipped;                     // folders that couldn't be read
        public ServiceEntry[] Services;

        const string RtssGroup = "RTSS / RIVATUNER";
        static readonly string[] UninstallKeys = new string[]
        {
            @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"
        };
        readonly Dictionary<string, bool> drives = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        List<SearchNote> notes = new List<SearchNote>();
        List<string> paths = new List<string>();
        HashSet<string> pathsSeen = Set();
        Regex leftOut;

        static HashSet<string> Set() { return new HashSet<string>(StringComparer.OrdinalIgnoreCase); }
        // As PowerShell's -match: the case doesn't matter, by the rules of the user's language
        static Regex Rx(string pattern) { return new Regex(pattern, RegexOptions.IgnoreCase); }
        // As PowerShell's -ieq
        static bool Same(string a, string b) { return string.Equals(a, b, StringComparison.InvariantCultureIgnoreCase); }
        static bool Starts(string text, string with) { return text.StartsWith(with, StringComparison.OrdinalIgnoreCase); }
        static bool Within(string path, string folder) { return Same(path, folder) || Starts(path, folder + "\\"); }

        readonly HashSet<string> missing = Set();

        // A list that wasn't handed in counts as an empty one. What only it names isn't found then, which looks as if there were nothing: the log says it
        T[] Have<T>(T[] list, string name) where T : class
        {
            T[] all = list == null ? new T[0] : Array.FindAll(list, delegate(T x) { return x != null; });
            if (all.Length == 0) Lacks(name);
            return all;
        }

        void Lacks(string name) { if (missing.Add(name)) notes.Add(new SearchNote { Missing = name }); }
        void Say(string text) { notes.Add(new SearchNote { Message = text }); }
        void NotRead(string context, string target, Exception e) { notes.Add(new SearchNote { Context = context, Target = target, Error = e }); }

        // What has to be said since the last call
        public SearchNote[] TakeNotes()
        {
            SearchNote[] all = notes.ToArray();
            notes.Clear();
            return all;
        }

        // ---- Paths. The same rules as Normalize-StorePath, Test-IsReparsePoint and Test-PathHasReparsePoint, which the rest of
        // ZeroHook.ps1 needs without this helper (a suite compares them).

        // Cleans up a path from the registry or a list. "" for a share, for anything without a drive letter, and on a drive that isn't there
        public string Clean(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return "";
            string p = path.Trim().Trim('"').Replace('/', '\\');
            if (p.StartsWith(@"\\?\", StringComparison.Ordinal)) p = p.Substring(4);
            if (p.Length < 3 || !IsDriveLetter(p[0]) || p[1] != ':' || p[2] != '\\') return "";
            StringBuilder b = new StringBuilder(p.Length);
            foreach (char c in p) if (c != '\\' || b.Length == 0 || b[b.Length - 1] != '\\') b.Append(c);
            while (b.Length > 3 && b[b.Length - 1] == '\\') b.Length--;
            p = b.ToString();
            return DriveThere(p) ? p : "";
        }

        static bool IsDriveLetter(char c) { return (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z'); }

        bool DriveThere(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || path.Length < 2 || path[1] != ':' || !IsDriveLetter(path[0])) return true;
            string letter = path.Substring(0, 1).ToUpperInvariant();
            bool there;
            if (drives.TryGetValue(letter, out there)) return there;
            there = Directory.Exists(letter + @":\");
            drives[letter] = there;
            if (!there) notes.Add(new SearchNote { Drive = letter });
            return there;
        }

        // Whether a folder is there. One that isn't is remembered (see Changed)
        bool There(string folder)
        {
            if (Directory.Exists(folder)) return true;
            absent.Add(folder);
            return false;
        }

        static bool IsLink(string path)
        {
            try { return SecNative.IsUnsafeReparsePoint(path); } catch { return true; }
        }

        // Every folder on the way as it is written, so also a link that ".." leaves again
        static bool HasLink(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return false;
            try
            {
                for (string at = path.TrimEnd('\\'); !string.IsNullOrEmpty(at) && at.Length > 3; at = Path.GetDirectoryName(at)) if (IsLink(at)) return true;
                return false;
            }
            catch { return true; }
        }

        static readonly Regex InProfiles = Rx(@"^[A-Za-z]:\\Users\\");

        bool IsLeftOut(string path)
        {
            if (leftOut == null)
            {
                if (string.IsNullOrEmpty(LeftOutPattern)) Lacks("ExcludedPathRegex");
                leftOut = new Regex(LeftOutPattern ?? "", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            }
            return leftOut.IsMatch(path);
        }

        static readonly Regex InstallerCache = Rx(@"\\(Package Cache|Installer|Temp)(\\|$)");

        // False for folders that must never become a search root: drive roots, Windows, the top of Program Files, ProgramData or
        // the user profile, installer caches, and game libraries
        public bool IsUsable(string path)
        {
            string p = Clean(path);
            if (p.Length <= 3 || !Path.IsPathRooted(p)) return false;
            if (!There(p) || IsLink(p)) return false;
            if (InProfiles.IsMatch(p) && HasLink(p)) return false;
            // The rest by where it leads: "C:\Program Files\App\.." and "C:\PROGRA~1" are Program Files too
            p = Path.GetFullPath(p).TrimEnd('\\');
            if (p.Length <= 3 || (InProfiles.IsMatch(p) && HasLink(p))) return false;
            if (IsLeftOut(p + "\\") || InstallerCache.IsMatch(p)) return false;
            if (Directory.Exists(p + @"\steamapps") || File.Exists(p + @"\steamapps")) return false;
            string windows = Clean(Environment.GetEnvironmentVariable("SystemRoot"));
            if (windows.Length > 0 && Within(p, windows)) return false;
            string profile = Environment.GetEnvironmentVariable("USERPROFILE");
            List<string> broad = new List<string>();
            foreach (string name in new string[] { "ProgramFiles", "ProgramFiles(x86)", "ProgramData", "USERPROFILE", "LOCALAPPDATA", "APPDATA", "PUBLIC" }) broad.Add(Environment.GetEnvironmentVariable(name));
            broad.Add(Environment.GetEnvironmentVariable("LOCALAPPDATA") + @"\Programs");
            if (!string.IsNullOrEmpty(profile)) broad.Add(Path.GetDirectoryName(profile));
            // Working for another account or from SYSTEM (see WHOSE ACCOUNT): its folders are as broad as the running account's
            if (MoreBroadFolders != null) broad.AddRange(MoreBroadFolders);
            foreach (string b in broad)
            {
                string n = Clean(b);
                // The folder itself, or a folder above it, is too broad to search
                if (n.Length > 0 && Within(n, p)) return false;
            }
            return true;
        }

        // ---- The registry ----

        // A key by PowerShell's name for it (HKLM:\, HKCU:\ or HKU:\), for reading. null when it isn't there
        static RegistryKey Open(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return null;
            if (Starts(path, @"HKLM:\")) return Registry.LocalMachine.OpenSubKey(path.Substring(6), false);
            if (Starts(path, @"HKCU:\")) return Registry.CurrentUser.OpenSubKey(path.Substring(6), false);
            if (Starts(path, @"HKU:\")) return Registry.Users.OpenSubKey(path.Substring(5), false);
            return null;
        }

        // A value as text, as PowerShell's [string] makes it: the parts of a list with a space between them
        static string Text(object value)
        {
            if (value == null) return "";
            string s = value as string;
            if (s != null) return s;
            IEnumerable list = value as IEnumerable;
            if (list == null) return Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture);
            StringBuilder b = new StringBuilder();
            foreach (object o in list) b.Append(b.Length > 0 ? " " : "").Append(Text(o));
            return b.ToString();
        }

        // The first of these values that holds any text, "" when none does. "(default)" is the key's own value
        static string FirstText(string path, params object[] names)
        {
            foreach (object name in names)
            {
                try
                {
                    using (RegistryKey k = Open(path))
                    {
                        if (k == null) return "";
                        string n = (string)name;
                        string text = Text(k.GetValue(n == "(default)" ? "" : n, null));
                        if (!string.IsNullOrWhiteSpace(text)) return text;
                    }
                }
                catch { }
            }
            return "";
        }

        // The programs of the PC's own list, in both of its places
        public static InstalledProgram[] ListPrograms()
        {
            List<InstalledProgram> list = new List<InstalledProgram>();
            foreach (string sub in UninstallKeys)
            {
                try
                {
                    using (RegistryKey root = Registry.LocalMachine.OpenSubKey(sub, false))
                    {
                        if (root == null) continue;
                        foreach (string name in root.GetSubKeyNames())
                        {
                            try
                            {
                                using (RegistryKey k = root.OpenSubKey(name, false))
                                {
                                    if (k == null) continue;
                                    list.Add(new InstalledProgram
                                    {
                                        SubKeyName = name,
                                        DisplayName = Text(k.GetValue("DisplayName", "")),
                                        DisplayVersion = Text(k.GetValue("DisplayVersion", "")),
                                        Publisher = Text(k.GetValue("Publisher", "")),
                                        InstallLocation = Text(k.GetValue("InstallLocation", "")),
                                        DisplayIcon = Text(k.GetValue("DisplayIcon", "")),
                                        UninstallString = Text(k.GetValue("UninstallString", ""))
                                    });
                                }
                            }
                            catch { }
                        }
                    }
                }
                catch { }
            }
            return list.ToArray();
        }

        // ---- App folders outside the default paths ----

        static readonly Regex ExeAtStart = Rx(@"^([a-z]:\\.+?\.exe)");
        static readonly Regex ExeAtEnd = Rx(@"\.exe$");
        static readonly Regex JsonAtEnd = Rx(@"\.json$");

        sealed class Place { public string Name; public string Folder; }

        void AddInstallFolder(List<Place> found, Regex wanted, string name, string folder, string icon, string uninstall, bool fromAccount)
        {
            if (string.IsNullOrWhiteSpace(name) || !wanted.IsMatch(name)) return;
            if (string.IsNullOrWhiteSpace(folder))
            {
                folder = null;
                foreach (string v in new string[] { icon, uninstall })
                {
                    if (string.IsNullOrWhiteSpace(v)) continue;
                    Match m = ExeAtStart.Match(v.Split(',')[0].Trim().Trim('"'));
                    if (m.Success) { folder = Path.GetDirectoryName(m.Groups[1].Value); break; }
                }
            }
            if (string.IsNullOrEmpty(folder)) return;
            if (fromAccount)
            {
                if (AccountPath != null && !AccountPath(folder))
                {
                    Say("Left out an install folder the account's registry names: '" + name + "' -> " + folder);
                    return;
                }
                if (HasLink(folder)) return;
            }
            found.Add(new Place { Name = name, Folder = folder });
        }

        // Install folders from uninstall entries (both registry views, machine and user) whose name matches one of the sources
        List<Place> InstallFolders()
        {
            List<Place> found = new List<Place>();
            StringBuilder any = new StringBuilder();
            foreach (Hashtable s in Sources)
            {
                string u = (string)s["Uninstall"];
                if (!string.IsNullOrEmpty(u)) any.Append(any.Length > 0 ? "|" : "").Append("(?:").Append(u).Append(')');
            }
            if (any.Length == 0) return found;
            Regex wanted = new Regex(any.ToString(), RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (Programs == null) Programs = ListPrograms();
            foreach (InstalledProgram p in Programs)
            {
                if (p == null) continue;
                try { AddInstallFolder(found, wanted, p.DisplayName, p.InstallLocation, p.DisplayIcon, p.UninstallString, false); }
                catch (Exception e) { NotRead("Read uninstall entry", p.SubKeyName, e); }
            }
            foreach (string sub in UninstallKeys)
            {
                string at = UserRoot + "\\" + sub;
                try
                {
                    using (RegistryKey root = Open(at))
                    {
                        if (root == null) continue;
                        foreach (string name in root.GetSubKeyNames())
                        {
                            try
                            {
                                using (RegistryKey k = root.OpenSubKey(name, false))
                                {
                                    if (k == null) continue;
                                    AddInstallFolder(found, wanted, Text(k.GetValue("DisplayName", "")), Text(k.GetValue("InstallLocation", "")),
                                        Text(k.GetValue("DisplayIcon", "")), Text(k.GetValue("UninstallString", "")), true);
                                }
                            }
                            catch (Exception e) { NotRead("Read uninstall entry", at + "\\" + name, e); }
                        }
                    }
                }
                catch { }
            }
            return found;
        }

        // The manifests of the registered Vulkan layers
        List<string> LayerFiles()
        {
            List<string> files = new List<string>();
            foreach (string key in Have(LayerKeys, "VulkanKeys"))
            {
                try
                {
                    using (RegistryKey k = Open(key))
                    {
                        if (k == null) continue;
                        bool ofAccount = !Starts(key, @"HKLM:\");
                        foreach (string name in k.GetValueNames())
                        {
                            if (!JsonAtEnd.IsMatch(name)) continue;
                            if (ofAccount && ((AccountPath != null && !AccountPath(name)) || HasLink(name))) continue;
                            files.Add(name);
                        }
                    }
                }
                catch (Exception e) { NotRead("Read Vulkan layers for app folders", key, e); }
            }
            return files;
        }

        // The running programs with one of these names, all from one look at the list of processes. The lowest process ID first
        static Dictionary<string, List<Process>> Running(HashSet<string> names, List<Process> all)
        {
            Dictionary<string, List<Process>> byName = new Dictionary<string, List<Process>>(StringComparer.OrdinalIgnoreCase);
            if (names.Count == 0) return byName;
            all.AddRange(Process.GetProcesses());
            all.Sort(delegate(Process a, Process b) { return a.Id.CompareTo(b.Id); });
            foreach (Process p in all)
            {
                string name;
                try { name = p.ProcessName; } catch { continue; }
                if (!names.Contains(name)) continue;
                List<Process> list;
                if (!byName.TryGetValue(name, out list)) { list = new List<Process>(); byName[name] = list; }
                list.Add(p);
            }
            return byName;
        }

        static int SessionOf(Process p) { try { return p.SessionId; } catch { return -1; } }
        static string FileOf(Process p) { try { return p.MainModule.FileName; } catch { return ""; } }

        // Fills AppFolders and LeftOutFolders
        public void FindAppFolders()
        {
            Sources = Have(Sources, "AppFolderSources");
            List<AppFolder> found = new List<AppFolder>();
            HashSet<string> seen = Set();
            LeftOutFolders = Set();
            List<Place> installed = InstallFolders();
            List<string> layers = LayerFiles();
            HashSet<string> wanted = Set();
            foreach (Hashtable s in Sources) if (s["Processes"] != null) foreach (object name in ((Hashtable)s["Processes"]).Keys) wanted.Add((string)name);
            List<Process> all = new List<Process>();
            try
            {
                Dictionary<string, List<Process>> running = Running(wanted, all);
                int mySession;
                using (Process me = Process.GetCurrentProcess()) mySession = SessionOf(me);
                foreach (Hashtable s in Sources)
                {
                    List<Place> candidates = new List<Place>();
                    if (!string.IsNullOrEmpty((string)s["Uninstall"]))
                    {
                        Regex rx = Rx((string)s["Uninstall"]);
                        foreach (Place p in installed) if (rx.IsMatch(p.Name)) candidates.Add(new Place { Folder = p.Folder, Name = "uninstall entry '" + p.Name + "'" });
                    }
                    if (s["Processes"] != null) AddRunning(candidates, (Hashtable)s["Processes"], running, mySession);
                    if (!string.IsNullOrEmpty((string)s["Layer"])) AddLayers(candidates, Rx((string)s["Layer"]), (string)s["LayerRootMarker"], layers);
                    foreach (object o in Items(s["Registry"]))
                    {
                        Hashtable reg = (Hashtable)o;
                        string key = (string)reg["Path"];
                        string val = FirstText(key, Items(reg["Names"]));
                        if (val.Length == 0) continue;
                        try
                        {
                            val = val.Trim().Trim('"');
                            // Some values hold the exe path rather than the folder
                            if (ExeAtEnd.IsMatch(val)) val = Path.GetDirectoryName(val);
                            candidates.Add(new Place { Folder = val, Name = "registry " + key });
                        }
                        catch (Exception e) { NotRead("Read an app's folder from the registry", key, e); }
                    }
                    foreach (Place c in candidates)
                    {
                        // Each entry is looked at on its own: one that can't be read is left out, and never stops the whole search
                        try
                        {
                            string root = Clean(c.Folder);
                            if (!IsUsable(root)) continue;
                            List<string> folders = new List<string>();
                            foreach (object sub in Items(s["SubFolders"])) if (There(root + "\\" + (string)sub)) folders.Add(root + "\\" + (string)sub);
                            if (folders.Count == 0) folders.Add(root);
                            foreach (string f in folders)
                            {
                                if (seen.Add(f)) found.Add(new AppFolder { Group = (string)s["Group"], Path = f, PathLower = f.ToLowerInvariant() + "\\", Source = c.Name });
                                foreach (object ex in Items(s["ExcludeSubFolders"])) LeftOutFolders.Add(f + "\\" + (string)ex);
                            }
                        }
                        catch (Exception e) { NotRead("Check an app's folder", c.Folder, e); }
                    }
                }
            }
            finally { foreach (Process p in all) p.Dispose(); }
            // The default folders of apps with excluded subfolders get the same exclusions
            foreach (Hashtable s in Sources)
            {
                foreach (object d in Items(s["DefaultFolders"]))
                {
                    string f = Clean((string)d);
                    if (f.Length > 0) foreach (object ex in Items(s["ExcludeSubFolders"])) LeftOutFolders.Add(f + "\\" + (string)ex);
                }
            }
            AppFolders = ByLength(found, true).ToArray();
        }

        // A table's list, or the one thing that stands there without a list around it
        static object[] Items(object value)
        {
            if (value == null) return new object[0];
            object[] list = value as object[];
            return list ?? new object[] { value };
        }

        // Sorted by the length of the path; folders of the same length keep their order
        static List<AppFolder> ByLength(IEnumerable<AppFolder> folders, bool longestFirst)
        {
            List<AppFolder> sorted = new List<AppFolder>();
            foreach (AppFolder f in folders)
            {
                int at = sorted.Count;
                while (at > 0 && (longestFirst ? sorted[at - 1].Path.Length < f.Path.Length : sorted[at - 1].Path.Length > f.Path.Length)) at--;
                sorted.Insert(at, f);
            }
            return sorted;
        }

        // The number says how many folders to go up from the program's file
        void AddRunning(List<Place> candidates, Hashtable names, Dictionary<string, List<Process>> running, int mySession)
        {
            foreach (DictionaryEntry e in names)
            {
                List<Process> list;
                if (!running.TryGetValue((string)e.Key, out list)) continue;
                foreach (Process p in list)
                {
                    if (!AsSystem && mySession >= 0)
                    {
                        int session = SessionOf(p);
                        if (session >= 0 && session != mySession) continue;
                    }
                    string file = FileOf(p);
                    if (string.IsNullOrEmpty(file) || file.StartsWith("\\\\", StringComparison.Ordinal) || HasLink(file)) continue;
                    string dir = Path.GetDirectoryName(file);
                    for (int i = 0; i < (int)e.Value && !string.IsNullOrEmpty(dir); i++) dir = Path.GetDirectoryName(dir);
                    if (string.IsNullOrEmpty(dir)) continue;
                    if (AccountPath != null && !AdminOwned(dir) && !AccountPath(dir)) continue;
                    candidates.Add(new Place { Folder = dir, Name = "running process " + (string)e.Key });
                }
            }
        }

        // Whether only administrators can change a file or folder. A field, so that a suite can say it of folders of its own
        static readonly Func<string, bool> OnlyAdmins = SecNative.TestPathAdminOwnedOnly;

        static bool AdminOwned(string path)
        {
            try { return OnlyAdmins(path); } catch { return false; }
        }

        void AddLayers(List<Place> candidates, Regex wanted, string rootMarker, List<string> layers)
        {
            foreach (string file in layers)
            {
                if (!wanted.IsMatch(file)) continue;
                try
                {
                    string dir = Path.GetDirectoryName(file);
                    // A layer can stay registered on a drive that is gone: an unplugged disk, or another letter since Windows was
                    // set up again
                    if (string.IsNullOrEmpty(dir) || !DriveThere(dir)) continue;
                    if (!string.IsNullOrEmpty(rootMarker))
                    {
                        string parent = Path.GetDirectoryName(dir);
                        if (!string.IsNullOrEmpty(parent) && !File.Exists(Path.Combine(dir, rootMarker)))
                        {
                            if (File.Exists(Path.Combine(parent, rootMarker))) dir = parent; else absent.Add(Path.Combine(parent, rootMarker));
                        }
                    }
                    candidates.Add(new Place { Folder = dir, Name = "Vulkan layer manifest" });
                }
                catch (Exception e) { NotRead("Read a Vulkan layer's folder", file, e); }
            }
        }

        // ---- RivaTuner Statistics Server ----

        // Fills RtssFolders (the default paths, then the ones among the app folders) and RtssSign
        public void FindRtss(AppFolder[] appFolders)
        {
            List<string> all = new List<string>();
            all.Add(Environment.GetEnvironmentVariable("ProgramFiles(x86)") + @"\RivaTuner Statistics Server");
            all.Add(Environment.GetEnvironmentVariable("ProgramFiles") + @"\RivaTuner Statistics Server");
            if (appFolders != null) foreach (AppFolder a in appFolders) if (a != null && Same(a.Group, RtssGroup)) all.Add(a.Path);
            List<string> folders = new List<string>();
            HashSet<string> seen = Set();
            foreach (string p in all)
            {
                string f = Clean(p);
                if (f.Length == 0 || !There(f) || !seen.Add(f)) continue;
                folders.Add(f);
            }
            RtssFolders = folders.ToArray();
            RtssSign = SignOf(RtssFolders);
        }

        // RTSS's configuration files lie in its folder and in these two below it
        static string[] SettingFolders(string folder) { return new string[] { folder, folder + @"\Config", folder + @"\Profiles" }; }
        static bool IsSetting(FileInfo f) { return Same(f.Extension, ".cfg") || Same(f.Name, "Global"); }

        // The DLLs and the configuration files of these folders with their times and sizes, and whether only administrators can change a folder.
        // No file is opened for it
        static string SignOf(string[] folders)
        {
            StringBuilder sign = new StringBuilder();
            foreach (string folder in folders)
            {
                sign.Append(sign.Length > 0 ? ";" : "").Append(folder.ToLowerInvariant()).Append(AdminOwned(folder) ? "|1" : "|0");
                foreach (string dir in SettingFolders(folder))
                {
                    sign.Append('|');
                    if (!Directory.Exists(dir) || IsLink(dir)) continue;
                    foreach (FileInfo f in PlainFiles(dir, "*"))
                    {
                        if (IsSetting(f) || (dir == folder && DllAtEnd.IsMatch(f.Name))) sign.Append(f.Name).Append(':').Append(f.LastWriteTimeUtc.Ticks).Append(':').Append(f.Length).Append('/');
                    }
                }
            }
            return sign.ToString();
        }

        static readonly Regex SettingLine = Rx(@"^\s*[^;=\[]+=\s*(.+?)\s*$");
        static readonly Regex DllAtEnd = Rx(@"\.dll$");

        // The files of a folder that aren't hidden, in the order Windows lists them. A folder that can't be read has none
        static List<FileInfo> PlainFiles(string folder, string pattern)
        {
            List<FileInfo> files = new List<FileInfo>();
            try { foreach (FileInfo f in new DirectoryInfo(char.ToUpperInvariant(folder[0]) + folder.Substring(1)).EnumerateFiles(pattern)) if ((f.Attributes & FileAttributes.Hidden) == 0) files.Add(f); }
            catch { }
            return files;
        }

        // RTSS 7.3.7+ can load RTSSHooks64.dll under another name set in its configuration file. A renamed hook is a DLL in the RTSS
        // folder that is named RTSSHooks*.dll, or is named in an RTSS configuration file and is a 64-bit DLL. The rule for files that
        // ZeroHook may change (Test-DllPathSafeForAcl) is applied to them afterwards, in Get-RtssRenamedHookFiles.
        public string[] FindRenamedHooks(string[] folders)
        {
            List<string> result = new List<string>();
            HashSet<string> seen = Set();
            HashSet<string> known = Set();
            foreach (string n in Have(Names, "TargetDLLs")) known.Add(n);
            if (folders != null)
            {
                foreach (string folder in folders)
                {
                    if (string.IsNullOrWhiteSpace(folder) || IsLink(folder)) continue;
                    foreach (FileInfo f in PlainFiles(folder, "RTSSHooks*.dll"))
                    {
                        if (!known.Contains(f.Name) && !IsLink(f.FullName) && seen.Add(f.FullName)) result.Add(f.FullName);
                    }
                    // Only trust arbitrary DLL names parsed from RTSS .cfg files when the RTSS install folder itself is admin-owned
                    // (e.g. Program Files (x86)\RivaTuner Statistics Server), preventing non-admin .cfg poisoning.
                    if (!AdminOwned(folder)) continue;
                    foreach (string dir in SettingFolders(folder))
                    {
                        if (!Directory.Exists(dir) || IsLink(dir)) continue;
                        foreach (FileInfo cfg in PlainFiles(dir, "*"))
                        {
                            if (!IsSetting(cfg)) continue;
                            try
                            {
                                if (cfg.Length >= 1048576 || (cfg.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                                foreach (string hook in HooksNamedIn(File.ReadAllLines(cfg.FullName), folder, known)) if (seen.Add(hook)) result.Add(hook);
                            }
                            catch (Exception e) { NotRead("Read RTSS configuration", cfg.FullName, e); }
                        }
                    }
                }
            }
            return result.ToArray();
        }

        // The 64-bit DLLs of this folder that the lines of a configuration file name, except RTSS's own (known)
        public static List<string> HooksNamedIn(string[] lines, string folder, HashSet<string> known)
        {
            List<string> result = new List<string>();
            foreach (string line in lines)
            {
                Match m = SettingLine.Match(line);
                if (!m.Success) continue;
                foreach (string token in m.Groups[1].Value.Split(',', ';'))
                {
                    // GetFileName throws at characters that no path can have, and the lines after this one would be lost
                    string named = token.Trim().Trim('"');
                    if (!DllAtEnd.IsMatch(named) || named.IndexOfAny(Path.GetInvalidPathChars()) >= 0) continue;
                    string leaf = Path.GetFileName(named);
                    if (!DllAtEnd.IsMatch(leaf) || known.Contains(leaf)) continue;
                    string candidate = folder + "\\" + leaf;
                    // A blocked file cannot be read; keep it so it can still be listed and restored
                    if (File.Exists(candidate) && IsX64Dll(candidate) != false) result.Add(candidate);
                }
            }
            return result;
        }

        // True for a PE file built for x64. null when the file cannot be read (for example, already blocked)
        static bool? IsX64Dll(string path)
        {
            try
            {
                using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    BinaryReader r = new BinaryReader(fs);
                    if (fs.Length < 0x40 || r.ReadUInt16() != 0x5A4D) return false;
                    fs.Position = 0x3C;
                    int pe = r.ReadInt32();
                    if (pe <= 0 || (long)pe + 6 > fs.Length) return false;
                    fs.Position = pe;
                    return r.ReadUInt32() == 0x00004550 && r.ReadUInt16() == 0x8664;
                }
            }
            catch { return null; }
        }

        // ---- The folders to search ----

        void AddPath(string path)
        {
            string p = Clean(path);
            if (p.Length > 0 && pathsSeen.Add(p)) paths.Add(p);
        }

        // The default folders, Steam's and GOG Galaxy's. FinishPaths adds the rest
        public void BeginPaths()
        {
            paths = new List<string>();
            pathsSeen = Set();
            Shallow = Set();
            SteamRoot = "";
            foreach (string p in Have(BasePaths, "BaseSearchPaths")) AddPath(p);
            // Custom Steam install root (overlay DLLs live in Steam's root and \bin, never in secondary game library drives).
            // Walk looks at just those two places, also when Steam sits in a drive's root.
            foreach (string key in new string[] { UserRoot + @"\Software\Valve\Steam", @"HKLM:\SOFTWARE\Valve\Steam", @"HKLM:\SOFTWARE\WOW6432Node\Valve\Steam" })
            {
                string root = Clean(FirstText(key, "SteamPath", "InstallPath"));
                if (root.Length == 0 || !(File.Exists(root) || There(root))) continue;
                if (!Starts(key, @"HKLM:\"))
                {
                    if (AccountPath != null && !AccountPath(root))
                    {
                        Say("Left out the Steam folder the account's registry names: " + root);
                        continue;
                    }
                    if (HasLink(root)) continue;
                }
                SteamRoot = root;
                AddPath(root);
                break;
            }
            // GOG Galaxy installed in a custom folder. Its registry entry can name a folder that must not be walked with everything
            // below it: a drive's root would mean the whole drive at every launch and scan, and every overlay-named DLL anywhere on
            // it listed as GOG Galaxy's. Of such a folder only its own files are looked at.
            foreach (string key in new string[] { @"HKLM:\SOFTWARE\WOW6432Node\GOG.com\GalaxyClient\paths", @"HKLM:\SOFTWARE\GOG.com\GalaxyClient\paths" })
            {
                string client = FirstText(key, "client");
                if (client.Length == 0) continue;
                string root = Clean(client);
                if (root.Length > 0 && Directory.Exists(root) && !pathsSeen.Contains(root) && !IsUsable(root))
                {
                    Shallow.Add(root);
                    Say("GOG Galaxy's folder is too broad to search with its subfolders, only its own files are looked at: " + root);
                }
                AddPath(client);
            }
        }

        // Launchers and overlay tools installed in custom folders (RTSS included), and then SearchPaths
        public void FinishPaths(string[] rtssFolders, AppFolder[] appFolders)
        {
            if (rtssFolders != null) foreach (string p in rtssFolders) AddPath(p);
            if (appFolders != null && appFolders.Length > 0)
            {
                appFolders = Array.FindAll(appFolders, delegate(AppFolder x) { return x != null && !string.IsNullOrEmpty(x.Path); });
                List<string> covers = new List<string>();
                foreach (string p in paths)
                {
                    // A folder of which only its own files are looked at covers nothing below it, and of Steam's folder only \bin
                    if (Shallow.Contains(p)) continue;
                    if (IsSteam(p, SteamRoot)) covers.Add(p + @"\bin\");
                    else if (Directory.Exists(p)) covers.Add(p + "\\");
                }
                foreach (AppFolder a in ByLength(appFolders, false))
                {
                    // Skip a folder that an existing search path already covers
                    bool covered = false;
                    foreach (string c in covers) if (Starts(a.Path, c)) { covered = true; break; }
                    if (covered) continue;
                    AddPath(a.Path);
                    if (Directory.Exists(a.Path)) covers.Add(a.Path + "\\");
                }
            }
            SearchPaths = paths.ToArray();
        }

        static bool IsSteam(string path, string steamRoot)
        {
            return path.EndsWith(@"\Steam", StringComparison.OrdinalIgnoreCase) || (!string.IsNullOrEmpty(steamRoot) && Same(path, steamRoot));
        }

        // ---- The walk ----

        // The files with one of these names in a folder and below it. It never descends into excluded folders (game libraries hold
        // hundreds of thousands of files) and never follows a junction or link: EA's "EA Desktop\EA Desktop" link points at the
        // versioned folder, which would list (and block/restore) the same DLL twice. A file that is a link is left out too.
        public List<FileInfo> Find(string root, HashSet<string> names, int maxDepth, HashSet<string> leftOutFolders)
        {
            List<FileInfo> found = new List<FileInfo>();
            if (string.IsNullOrWhiteSpace(root) || root.StartsWith("\\\\", StringComparison.Ordinal)) return found;
            if (IsLink(root) || (InProfiles.IsMatch(root) && HasLink(root))) return found;
            Stack<KeyValuePair<DirectoryInfo, int>> open = new Stack<KeyValuePair<DirectoryInfo, int>>();
            open.Push(new KeyValuePair<DirectoryInfo, int>(Begin(root), 0));
            while (open.Count > 0)
            {
                KeyValuePair<DirectoryInfo, int> next = open.Pop();
                DirectoryInfo dir = next.Key;
                try
                {
                    bool below = next.Value < maxDepth;
                    bool phoenix = Same(dir.Name, "phoenix");
                    // One listing per folder gives its files and its subfolders
                    foreach (FileSystemInfo entry in dir.EnumerateFileSystemInfos())
                    {
                        FileAttributes attr = entry.Attributes;
                        if ((attr & FileAttributes.ReparsePoint) != 0) continue;
                        if ((attr & FileAttributes.Directory) != 0)
                        {
                            if (!below || (SkipNames != null && SkipNames.Contains(entry.Name)) || (phoenix && Same(entry.Name, "media"))) continue;
                            if (leftOutFolders != null && leftOutFolders.Contains(entry.FullName)) continue;
                            if (IsLeftOut(entry.FullName + "\\")) continue;
                            walked.Add((DirectoryInfo)entry);
                            open.Push(new KeyValuePair<DirectoryInfo, int>((DirectoryInfo)entry, next.Value + 1));
                        }
                        else if (names.Contains(entry.Name) && !IsLeftOut(entry.FullName)) found.Add((FileInfo)entry);
                    }
                    if (!below && Debug) Say("Depth limit (" + maxDepth + ") reached, not searching below: " + dir.FullName);
                }
                catch (Exception e)
                {
                    // Access denied or folder removed during the scan: skip it, but count it, because a skipped folder is a common
                    // reason for "app folder exists but no DLL found"
                    Skipped++;
                    NotRead("Enumerate folder (skipped)", dir.FullName, e);
                }
            }
            return found;
        }

        // A folder the walk begins with, with the time it has now
        DirectoryInfo Begin(string folder)
        {
            DirectoryInfo d = new DirectoryInfo(folder);
            d.Refresh();
            begins.Add(d);
            return d;
        }

        void Add(FileInfo f)
        {
            if ((f.Attributes & FileAttributes.ReparsePoint) == 0 && Seen.Add(f.FullName)) Files.Add(f);
        }

        // One file by its path, when it is there
        public void AddFile(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return;
            try { Add(new FileInfo(path)); } catch { }
        }

        static readonly Regex StoreApps = Rx(@"[\\/]WindowsApps([\\/]|$)");

        // Fills Files from these folders, in their order
        public void Walk(string[] searchPaths, string steamRoot, HashSet<string> shallow, HashSet<string> leftOutFolders)
        {
            HashSet<string> names = Set();
            foreach (string n in Have(Names, "TargetDLLs")) names.Add(n);
            string system = Clean(Environment.GetEnvironmentVariable("SystemRoot") + @"\System32");
            string wow = Clean(Environment.GetEnvironmentVariable("SystemRoot") + @"\SysWOW64");
            foreach (string path in Have(searchPaths, "SearchPaths"))
            {
                string p = Clean(path);
                if (p.Length == 0 || StoreApps.IsMatch(p)) continue;
                if (!There(p))
                {
                    if (Debug) Say("Search path not present: " + p);
                    continue;
                }
                int before = Files.Count, skippedBefore = Skipped;
                // System32 / SysWOW64 are never searched recursively: only check the known NVIDIA and AMD files
                if (Same(p, system) || Same(p, wow))
                {
                    foreach (string known in new string[] { system + @"\nvspcap64.dll", system + @"\amddvr64.dll", wow + @"\nvspcap.dll" })
                    {
                        if (File.Exists(known)) AddFile(known); else absent.Add(known);
                    }
                }
                else if (IsSteam(p, steamRoot))
                {
                    try { foreach (FileInfo f in Begin(p).EnumerateFiles()) if (names.Contains(f.Name)) Add(f); } catch { }
                    if (Directory.Exists(p + @"\bin")) foreach (FileInfo f in Find(p + @"\bin", names, 16, leftOutFolders)) Add(f);
                }
                else
                {
                    // Too broad to walk (BeginPaths): only the files in the folder itself
                    int depth = shallow != null && shallow.Contains(p) ? 0 : 16;
                    foreach (FileInfo f in Find(p, names, depth, leftOutFolders)) Add(f);
                }
                if (Debug) Say("Searched " + p + " | NewDLLs=" + (Files.Count - before) + " | UnreadableFolders=" + (Skipped - skippedBefore));
            }
        }

        static readonly Regex GraphicsDriver = Rx(@"^u\d+\.inf_amd64_");

        void AddAmdHooks(DirectoryInfo dir)
        {
            foreach (FileInfo f in dir.EnumerateFiles("amdihk*.dll")) if (Same(f.Name, "amdihk64.dll") || Same(f.Name, "amdihk32.dll")) Add(f);
        }

        // AMD's overlay hook: the copies in System32 and SysWOW64, and the ones in the display driver's DriverStore folders
        public void AddAmdOverlay()
        {
            string windows = Environment.GetEnvironmentVariable("SystemRoot");
            AddFile(Clean(windows + @"\System32") + @"\amdihk64.dll");
            AddFile(Clean(windows + @"\SysWOW64") + @"\amdihk32.dll");
            string store = windows + @"\System32\DriverStore\FileRepository";
            if (!Directory.Exists(store)) return;
            try
            {
                foreach (DirectoryInfo driver in new DirectoryInfo(store).EnumerateDirectories("u*.inf_amd64_*"))
                {
                    if (!GraphicsDriver.IsMatch(driver.Name) || (driver.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                    try
                    {
                        AddAmdHooks(driver);
                        foreach (DirectoryInfo sub in driver.EnumerateDirectories())
                        {
                            if ((sub.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                            try { AddAmdHooks(sub); } catch { }
                        }
                    }
                    catch { }
                }
            }
            catch { }
        }

        // RTX Dynamic Vibrance plugins from the driver's NGX updates
        public void AddVibrance()
        {
            string models = Environment.GetEnvironmentVariable("ProgramData") + @"\NVIDIA\NGX\models";
            if (!Directory.Exists(models)) return;
            try
            {
                foreach (DirectoryInfo plugin in new DirectoryInfo(models).EnumerateDirectories("sl_deepdvc_*"))
                {
                    if ((plugin.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                    string versions = plugin.FullName + @"\versions";
                    if (!Directory.Exists(versions)) continue;
                    Queue<KeyValuePair<DirectoryInfo, int>> open = new Queue<KeyValuePair<DirectoryInfo, int>>();
                    open.Enqueue(new KeyValuePair<DirectoryInfo, int>(new DirectoryInfo(versions), 0));
                    while (open.Count > 0)
                    {
                        KeyValuePair<DirectoryInfo, int> next = open.Dequeue();
                        if ((next.Key.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                        try
                        {
                            foreach (FileInfo f in next.Key.EnumerateFiles("*.dll")) Add(f);
                            if (next.Value >= 2) continue;
                            foreach (DirectoryInfo sub in next.Key.EnumerateDirectories())
                            {
                                if ((sub.Attributes & FileAttributes.ReparsePoint) == 0) open.Enqueue(new KeyValuePair<DirectoryInfo, int>(sub, next.Value + 1));
                            }
                        }
                        catch { }
                    }
                }
            }
            catch { }
        }

        // ---- Services ----

        // One question to Windows for all of them. How each one starts is only read for those that ZeroHook looks at
        public static ServiceEntry[] ListServices()
        {
            ServiceController[] all = ServiceController.GetServices();
            try
            {
                ServiceEntry[] list = new ServiceEntry[all.Length];
                for (int i = 0; i < all.Length; i++) list[i] = new ServiceEntry { Name = all[i].ServiceName, DisplayName = all[i].DisplayName, Status = all[i].Status.ToString() };
                return list;
            }
            finally { foreach (ServiceController s in all) s.Dispose(); }
        }

        // ---- On a thread of its own, for the first check of the start ----

        readonly ManualResetEvent done = new ManualResetEvent(false);
        DateTime begun;
        long foldersAt, doneAt;
        bool filesTaken;
        readonly List<DirectoryInfo> begins = new List<DirectoryInfo>(), walked = new List<DirectoryInfo>();    // where the walk began, and the folders below
        readonly HashSet<string> absent = Set();                                                                // folders and files it looked for in vain
        public Exception Failed;

        public void Start()
        {
            System.Globalization.CultureInfo culture = Thread.CurrentThread.CurrentCulture;
            begun = DateTime.UtcNow;
            Thread t = new Thread(delegate()
            {
                try
                {
                    Thread.CurrentThread.CurrentCulture = culture;
                    BeginPaths();
                    FindAppFolders();
                    foldersAt = Stopwatch.GetTimestamp();
                    FindRtss(AppFolders);
                    HookCandidates = FindRenamedHooks(RtssFolders);
                    FinishPaths(RtssFolders, AppFolders);
                    Walk(SearchPaths, SteamRoot, Shallow, LeftOutFolders);
                    Services = ListServices();
                }
                catch (Exception e)
                {
                    // The check does it all again and says there what it has to say: from here only that this went wrong
                    Failed = e;
                    notes.Clear();
                    NotRead("Search for overlay files on a thread of its own", "", e);
                }
                doneAt = Stopwatch.GetTimestamp();
                done.Set();
            });
            t.IsBackground = true;
            t.Start();
        }

        public bool Wait(int milliseconds) { return done.WaitOne(milliseconds); }

        static double Since(long at) { return (Stopwatch.GetTimestamp() - at) / (double)Stopwatch.Frequency; }
        // Seconds since that thread was done, and since it had the installed programs and the app folders
        public double Age { get { return Since(doneAt); } }
        public double FoldersAge { get { return Since(foldersAt); } }

        // Whether the files of that thread can be used: once, only while they are young, and only when nothing has changed around them.
        // Otherwise its services aren't used either
        public bool TakeFiles(double seconds)
        {
            bool good = !filesTaken && SearchPaths != null && Failed == null && Age < seconds;
            filesTaken = true;
            try { good = good && !Changed(); } catch { good = false; }
            if (!good) Services = null;
            return good;
        }

        // Whether a folder is gone, or has another time than at the walk, and one since then. Asked once: from then on it holds the new time.
        // (Of a folder that is gone it still holds the old one)
        static bool Moved(DirectoryInfo d, DateTime since)
        {
            DateTime then = d.LastWriteTimeUtc;
            d.Refresh();
            return !d.Exists || (d.LastWriteTimeUtc != then && d.LastWriteTimeUtc >= since);
        }

        // Here a folder's own time tells that something came or went in it. FAT and exFAT, as on sticks and cards, keep it to two seconds at best,
        // and a server goes by its own clock
        static readonly string[] Telling = new string[] { "NTFS", "ReFS" };

        static bool Tells(string drive)
        {
            DriveInfo d = new DriveInfo(drive);
            return d.DriveType != DriveType.Network && Array.IndexOf(Telling, d.DriveFormat) >= 0;
        }

        // Some launchers update themselves right when Windows starts: the old version goes, and the new one comes a moment later. So: a file that is
        // gone, any folder of the walk in which something came or went, anything it looked for in vain that is there now, or RTSS's settings
        bool Changed()
        {
            foreach (FileInfo f in Files) if (!File.Exists(f.FullName)) return true;
            // An update can also swap a whole folder for one that was made before. That changes the time of the folder above it, but nobody looks
            // above those where the walk began: for them any other time counts
            HashSet<string> asked = Set();
            foreach (DirectoryInfo d in begins) if ((asked.Add(d.Root.FullName) && !Tells(d.Root.FullName)) || Moved(d, DateTime.MinValue)) return true;
            foreach (DirectoryInfo d in walked) if (Moved(d, begun)) return true;
            foreach (string path in absent) if (Directory.Exists(path) || File.Exists(path)) return true;
            return SignOf(RtssFolders) != RtssSign;
        }

        // The same for its services. null: read them again
        public ServiceEntry[] TakeServices(double seconds)
        {
            ServiceEntry[] list = Age < seconds ? Services : null;
            Services = null;
            return list;
        }
    }
}

// --- 8. PowerPlanNative (Windows power plans and power mode through powrprof.dll) ---
namespace ZeroHook
{
    // One setting of a power plan and the number ZeroHook's plan has for it
    public sealed class PowerPlanValue
    {
        public Guid Group;
        public Guid Setting;
        public long Value;
    }

    // Windows' power plans through Windows' own functions (powrprof.dll), as Control Panel and powercfg use them.
    // Numbers are the plugged-in ones unless a name says battery; -1: this PC doesn't have the setting. Other results
    // are Windows error codes, 0 = fine.
    public static class PowerPlanNative
    {
        const string Dll = "powrprof.dll";
        [DllImport(Dll)] static extern uint PowerGetActiveScheme(IntPtr root, out IntPtr scheme);
        [DllImport(Dll)] static extern uint PowerSetActiveScheme(IntPtr root, ref Guid scheme);
        [DllImport(Dll)] static extern uint PowerDuplicateScheme(IntPtr root, ref Guid from, ref IntPtr to);
        [DllImport(Dll)] static extern uint PowerDeleteScheme(IntPtr root, ref Guid scheme);
        [DllImport(Dll, CharSet = CharSet.Unicode)] static extern uint PowerWriteFriendlyName(IntPtr root, ref Guid scheme, IntPtr group, IntPtr setting, string text, uint bytes);
        [DllImport(Dll, CharSet = CharSet.Unicode)] static extern uint PowerWriteDescription(IntPtr root, ref Guid scheme, IntPtr group, IntPtr setting, string text, uint bytes);
        [DllImport(Dll)] static extern uint PowerReadFriendlyName(IntPtr root, ref Guid scheme, IntPtr group, IntPtr setting, byte[] text, ref uint bytes);
        [DllImport(Dll)] static extern uint PowerReadACDefaultIndex(IntPtr root, ref Guid type, ref Guid group, ref Guid setting, out uint value);
        [DllImport(Dll)] static extern uint PowerReadACValueIndex(IntPtr root, ref Guid scheme, ref Guid group, ref Guid setting, out uint value);
        [DllImport(Dll)] static extern uint PowerReadDCValueIndex(IntPtr root, ref Guid scheme, ref Guid group, ref Guid setting, out uint value);
        [DllImport(Dll)] static extern uint PowerWriteACValueIndex(IntPtr root, ref Guid scheme, ref Guid group, ref Guid setting, uint value);
        [DllImport(Dll)] static extern uint PowerWriteDCValueIndex(IntPtr root, ref Guid scheme, ref Guid group, ref Guid setting, uint value);
        [DllImport(Dll, EntryPoint = "PowerEnumerate")] static extern uint PowerEnumeratePlans(IntPtr root, IntPtr scheme, IntPtr group, uint access, uint index, byte[] buffer, ref uint bytes);
        [DllImport(Dll, EntryPoint = "PowerEnumerate")] static extern uint PowerEnumerateSettings(IntPtr root, IntPtr scheme, ref Guid group, uint access, uint index, byte[] buffer, ref uint bytes);
        [DllImport(Dll)] static extern uint PowerSettingAccessCheck(uint access, IntPtr setting);
        [DllImport(Dll)] static extern uint PowerSetActiveOverlayScheme(Guid mode);
        [DllImport(Dll)] static extern uint PowerGetActualOverlayScheme(out Guid mode);
        [DllImport("kernel32.dll")] static extern IntPtr LocalAlloc(uint flags, UIntPtr bytes);
        [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr memory);

        public static readonly Guid Balanced = new Guid("381b4222-f694-41f0-9685-ff5bb260df2e");
        public static readonly Guid HighPerformance = new Guid("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c");
        public static readonly Guid BestPerformanceMode = new Guid("ded574b5-45a0-4f42-8737-46345c09c238");
        public static readonly Guid CpuGroup = new Guid("54533251-82be-4824-96c1-47b60b740d00");
        static readonly Guid PlainGroup = new Guid("fea3413e-7e05-4911-9a71-700331f1c294");
        static readonly Guid PlanType = new Guid("245d8541-3943-4422-b025-13a784f679b7");
        static readonly Guid DiskGroup = new Guid("0012ee47-9041-4b5d-9b77-535fba8b1442");
        static readonly Guid UsbGroup = new Guid("2a737441-1930-4402-8d77-b2bebba308a3");
        static readonly Guid PcieGroup = new Guid("501a4d13-42af-4429-9fd1-a8218c268e20");
        static readonly Guid PcieLinks = new Guid("ee12f906-d277-404b-b6da-e5fa1a576df5");

        // Set for a PC with an Intel Arc graphics card: without the power saving of its PCIe link, the card can't save power
        // while it has nothing to do (Intel's support article 000092564). ZeroHook's plan then has that setting as it is on
        // the plan in use.
        public static bool KeepLinkSaving;

        // Set where a comparison in a game was for it and the user then chose it: tasks that take only a moment start on any
        // CPU (0) instead of the fastest ones first. One game gets faster with that and another one less smooth, so
        // ZeroHook's plan has Windows' own value otherwise.
        public static bool ShortTasks;
        public static readonly Guid ShortTaskPolicy = new Guid("bae08b81-2d5e-4688-ad6a-13243356654b");

        // How quickly the CPU goes to a high clock: ZeroHook's plan takes these from High performance
        static readonly Guid[] SpeedSettings = new Guid[] {
            new Guid("36687f9e-e3a5-4dbf-b1dc-15eb381c6863"), new Guid("36687f9e-e3a5-4dbf-b1dc-15eb381c6864"), new Guid("36687f9e-e3a5-4dbf-b1dc-15eb381c6865"), // speed or saving power, for each type of core
            new Guid("45bcc044-d885-43e2-8605-ee0ec6e96b59"),                                                   // boost
            new Guid("06cadf0e-64ed-448a-8927-ce7bf90eb35d"), new Guid("06cadf0e-64ed-448a-8927-ce7bf90eb35e"), // from which load the clock goes up
            new Guid("465e1f50-b610-473a-ab58-00d1077dc418"), new Guid("465e1f50-b610-473a-ab58-00d1077dc419"), // how far it goes up
            new Guid("40fbefc7-2e9d-4d25-a185-0cfd8574bac6"), new Guid("40fbefc7-2e9d-4d25-a185-0cfd8574bac7"), // how far it goes down
            new Guid("4d2b0152-7d5c-498b-88e2-34345392a2c5")                                                    // how often Windows checks it
        };
        // The lowest clock for each type of core: 100%, as Windows itself sets it on Balanced while a game runs
        static readonly Guid[] LowestClock = new Guid[] {
            new Guid("893dee8e-2bef-41e0-89c6-b55d0929964c"), new Guid("893dee8e-2bef-41e0-89c6-b55d0929964d"), new Guid("893dee8e-2bef-41e0-89c6-b55d0929964e")
        };
        // Power saving of devices, off (0) in ZeroHook's plan: pairs of group and setting
        static readonly Guid[] DeviceSettings = new Guid[] {
            PcieGroup, PcieLinks,                                                                               // PCI Express links
            UsbGroup, new Guid("48e6b7a6-50f5-4782-a5d4-53bb8f07e226"),                                         // USB devices
            UsbGroup, new Guid("d4e98f31-5ffe-4ce1-be31-1b38b384c009"),                                         // USB 3 links
            DiskGroup, new Guid("fc95af4d-40e7-4b6d-835a-56d131dbc80e"),                                        // NVMe: no time to wake up allowed
            DiskGroup, new Guid("dbc9e238-6de9-49e3-92cd-8c2b4946b472"),
            DiskGroup, new Guid("0b2d69d7-a2a1-449c-9680-f91c70521c60"),                                        // SATA links
            DiskGroup, new Guid("dab60367-53fe-4fbc-825e-521d069d2456"),
            DiskGroup, new Guid("6738e2c4-e8a5-4a42-b16a-e040e769756e"),                                        // hard disks don't spin down
            new Guid("19cbb8fa-5279-450e-9fac-8a3d5fedd0c1"), new Guid("12bbebe6-58d6-4636-95bb-3217ef867c1a")  // Wi-Fi (off in Windows' own plans too)
        };
        // What a user sees of a plan, taken over from the plan in use: screen, sleep, power buttons and lid, background
        // slide show, media sharing, and the two settings without a group (password after sleep, network in standby)
        static readonly Guid[] UserGroups = new Guid[] {
            new Guid("7516b95f-f776-4464-8c53-06167f40cc99"), new Guid("238c9fa8-0aad-41ed-83f4-97be242c8f20"), new Guid("4f971e89-eebd-4455-a8de-9e59040e7347"),
            new Guid("0d7dbae2-4294-402a-ba8e-26777e8488cd"), new Guid("9596fb26-9850-41fd-ac3e-f7c3c00afd4b")
        };
        static readonly Guid[] UserSettings = new Guid[] { new Guid("0e796bdb-100d-47d6-a2d5-f7d2daa51f51"), new Guid("f15576e8-98b7-4186-b944-eafa664402d9") };

        public static Guid Active()
        {
            IntPtr p;
            if (PowerGetActiveScheme(IntPtr.Zero, out p) != 0 || p == IntPtr.Zero) return Guid.Empty;
            try { return (Guid)Marshal.PtrToStructure(p, typeof(Guid)); }
            finally { LocalFree(p); }
        }

        public static int Use(Guid plan) { return (int)PowerSetActiveScheme(IntPtr.Zero, ref plan); }

        public static int Copy(Guid from, Guid to)
        {
            IntPtr p = LocalAlloc(0x40, (UIntPtr)16);
            if (p == IntPtr.Zero) return 14;
            try
            {
                Marshal.StructureToPtr(to, p, false);
                return (int)PowerDuplicateScheme(IntPtr.Zero, ref from, ref p);
            }
            finally { LocalFree(p); }
        }

        public static int Delete(Guid plan) { return (int)PowerDeleteScheme(IntPtr.Zero, ref plan); }

        public static int SetName(Guid plan, string name, string description)
        {
            uint r = PowerWriteFriendlyName(IntPtr.Zero, ref plan, IntPtr.Zero, IntPtr.Zero, name, (uint)(name.Length + 1) * 2);
            if (r != 0) return (int)r;
            return (int)PowerWriteDescription(IntPtr.Zero, ref plan, IntPtr.Zero, IntPtr.Zero, description, (uint)(description.Length + 1) * 2);
        }

        // The plan's name as Control Panel shows it, "" when Windows has no such plan
        public static string NameOf(Guid plan)
        {
            uint n = 0;
            uint r = PowerReadFriendlyName(IntPtr.Zero, ref plan, IntPtr.Zero, IntPtr.Zero, null, ref n);
            if ((r != 0 && r != 234) || n < 2 || n > 65536) return "";
            byte[] b = new byte[n];
            if (PowerReadFriendlyName(IntPtr.Zero, ref plan, IntPtr.Zero, IntPtr.Zero, b, ref n) != 0) return "";
            return System.Text.Encoding.Unicode.GetString(b, 0, (int)n).TrimEnd('\0').Trim();
        }

        public static Guid[] Plans()
        {
            List<Guid> found = new List<Guid>();
            for (uint i = 0; i < 1000; i++)
            {
                byte[] g = new byte[16];
                uint n = 16;
                if (PowerEnumeratePlans(IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 16, i, g, ref n) != 0) break;
                found.Add(new Guid(g));
            }
            return found.ToArray();
        }

        public static bool Exists(Guid plan) { return Array.IndexOf(Plans(), plan) >= 0; }

        // The settings of one group on this PC, also the ones Control Panel hides
        public static Guid[] SettingsOf(Guid group)
        {
            List<Guid> found = new List<Guid>();
            for (uint i = 0; i < 1000; i++)
            {
                byte[] g = new byte[16];
                uint n = 16;
                if (PowerEnumerateSettings(IntPtr.Zero, IntPtr.Zero, ref group, 18, i, g, ref n) != 0) break;
                found.Add(new Guid(g));
            }
            return found.ToArray();
        }

        // The same list from the registry, where Windows keeps it: PowerEnumerate gets slower with every entry, and
        // the CPU has almost a hundred. Asks Windows when the registry gives none.
        static Guid[] SettingsListed(Guid group)
        {
            List<Guid> found = new List<Guid>();
            try
            {
                using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey("SYSTEM\\CurrentControlSet\\Control\\Power\\PowerSettings\\" + group, false))
                {
                    if (k != null) foreach (string name in k.GetSubKeyNames()) { Guid g; if (Guid.TryParse(name, out g)) found.Add(g); }
                }
            }
            catch { found.Clear(); }
            return found.Count > 0 ? found.ToArray() : SettingsOf(group);
        }

        // A setting's number on a plan, and the one that Windows and the CPU's maker have for a type of plan on this PC
        // (the type is named by the GUID of Windows' own plan, or of its power mode)
        public static long Value(Guid plan, Guid group, Guid setting) { uint v; return PowerReadACValueIndex(IntPtr.Zero, ref plan, ref group, ref setting, out v) == 0 ? (long)v : -1L; }
        public static long BatteryValue(Guid plan, Guid group, Guid setting) { uint v; return PowerReadDCValueIndex(IntPtr.Zero, ref plan, ref group, ref setting, out v) == 0 ? (long)v : -1L; }
        public static long DefaultValue(Guid type, Guid group, Guid setting) { uint v; return PowerReadACDefaultIndex(IntPtr.Zero, ref type, ref group, ref setting, out v) == 0 ? (long)v : -1L; }
        public static int SetValue(Guid plan, Guid group, Guid setting, long value) { return (int)PowerWriteACValueIndex(IntPtr.Zero, ref plan, ref group, ref setting, (uint)value); }
        public static int SetBatteryValue(Guid plan, Guid group, Guid setting, long value) { return (int)PowerWriteDCValueIndex(IntPtr.Zero, ref plan, ref group, ref setting, (uint)value); }

        // Windows' power mode lies over Balanced and every copy of it: whether a plan is of that type
        public static bool UsesMode(Guid plan) { return Value(plan, PlainGroup, PlanType) == 2; }

        // The number that counts with this power mode (Guid.Empty: the mode "Balanced", which changes nothing). A mode has
        // numbers of its own for a few settings only, such as "Best performance" for two of the CPU's; they count more
        // than the plan's, also when the plan was changed by hand. A mode's own number can be changed like a plan's, and
        // Windows uses the changed one, so that is what is read; the shipped one only when there is no answer.
        public static long ValueInMode(Guid plan, Guid mode, Guid group, Guid setting)
        {
            long own = Value(plan, group, setting);
            if (own < 0 || mode == Guid.Empty || !ModeHas(mode, group, setting) || !UsesMode(plan)) return own;
            long over = Value(mode, group, setting);
            if (over < 0) over = DefaultValue(mode, group, setting);
            return over >= 0 ? over : own;
        }
        // Whether a mode has a number of its own for mains power: one that somebody set, or a shipped one. Windows itself
        // doesn't say so: asked about any other setting, it answers with Balanced's number.
        static bool ModeHas(Guid mode, Guid group, Guid setting)
        {
            const string At = "SYSTEM\\CurrentControlSet\\Control\\Power\\";
            return HasNumber(At + "User\\PowerSchemes\\" + mode + "\\" + group + "\\" + setting)
                || HasNumber(At + "PowerSettings\\" + group + "\\" + setting + "\\DefaultPowerSchemeValues\\" + mode);
        }
        static bool HasNumber(string at)
        {
            try
            {
                using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(at, false))
                    return k != null && (k.GetValue("ACSettingIndex") != null || k.GetValue("ProvAcSettingIndex") != null);
            }
            catch { return false; }
        }

        // Windows' power mode now, Guid.Empty for "Balanced" and on a Windows without power modes. SetMode: 127 there.
        public static Guid Mode()
        {
            try { Guid g; return PowerGetActualOverlayScheme(out g) == 0 ? g : Guid.Empty; }
            catch (EntryPointNotFoundException) { return Guid.Empty; }
        }
        public static int SetMode(Guid mode)
        {
            try { return (int)PowerSetActiveOverlayScheme(mode); }
            catch (EntryPointNotFoundException) { return 127; }
        }

        // Whether Windows' energy saver is on now, which holds the PC back whatever the plan says
        [StructLayout(LayoutKind.Sequential)] struct PowerStatus { public byte Line; public byte Battery; public byte Percent; public byte Saver; public uint LifeTime; public uint FullLifeTime; }
        [DllImport("kernel32.dll")] [return: MarshalAs(UnmanagedType.Bool)] static extern bool GetSystemPowerStatus(out PowerStatus status);
        public static bool SaverOn() { PowerStatus s; return GetSystemPowerStatus(out s) && s.Saver == 1; }
        public static bool OnBattery() { PowerStatus s; return GetSystemPowerStatus(out s) && s.Line == 0; }

        // Whether a company policy lets a user choose another plan (0: yes) and make one
        public static int MayChoose() { return (int)PowerSettingAccessCheck(19, IntPtr.Zero); }
        public static int MayCreate() { return (int)PowerSettingAccessCheck(20, IntPtr.Zero); }

        // Every number ZeroHook's plan sets for speed, as this PC has them: the CPU's from High performance where they
        // are about speed, 100% as the lowest clock and Balanced's own for the rest (also when a tool changed Balanced),
        // and no power saving for devices. Settings this PC doesn't have are left out.
        public static PowerPlanValue[] Wanted()
        {
            List<PowerPlanValue> list = new List<PowerPlanValue>();
            foreach (Guid s in SettingsListed(CpuGroup))
            {
                long v;
                if (Array.IndexOf(LowestClock, s) >= 0) v = 100;
                else if (ShortTasks && s == ShortTaskPolicy) v = 0;
                else v = DefaultValue(Array.IndexOf(SpeedSettings, s) >= 0 ? HighPerformance : Balanced, CpuGroup, s);
                if (v < 0 || Value(Balanced, CpuGroup, s) < 0) continue;
                PowerPlanValue w = new PowerPlanValue();
                w.Group = CpuGroup; w.Setting = s; w.Value = v;
                list.Add(w);
            }
            for (int i = 0; i + 1 < DeviceSettings.Length; i += 2)
            {
                if (KeepLinkSaving && DeviceSettings[i + 1] == PcieLinks) continue;
                if (Value(Balanced, DeviceSettings[i], DeviceSettings[i + 1]) < 0) continue;
                PowerPlanValue w = new PowerPlanValue();
                w.Group = DeviceSettings[i]; w.Setting = DeviceSettings[i + 1]; w.Value = 0;
                list.Add(w);
            }
            return list.ToArray();
        }

        // Whether this PC has the setting for short tasks, with another value on Balanced than "any CPU"
        public static bool HasShortTasks() { return Value(Balanced, CpuGroup, ShortTaskPolicy) >= 0 && DefaultValue(Balanced, CpuGroup, ShortTaskPolicy) > 0; }

        // How many of these numbers a plan has differently
        public static int Differences(Guid plan)
        {
            int n = 0;
            foreach (PowerPlanValue w in Wanted()) { if (Value(plan, w.Group, w.Setting) != w.Value) n++; }
            return n;
        }

        // Writes these numbers into a plan. Returns how many it changed, or -1 with the error.
        public static int WriteWanted(Guid plan, out int error)
        {
            error = 0;
            int n = 0;
            foreach (PowerPlanValue w in Wanted())
            {
                if (Value(plan, w.Group, w.Setting) == w.Value) continue;
                int r = SetValue(plan, w.Group, w.Setting, w.Value);
                if (r != 0) { error = r; return -1; }
                n++;
            }
            return n;
        }

        static int CopyUserSetting(Guid from, Guid to, Guid group, Guid setting)
        {
            long v = Value(from, group, setting);
            if (v >= 0 && v != Value(to, group, setting)) { int r = SetValue(to, group, setting, v); if (r != 0) return r; }
            v = BatteryValue(from, group, setting);
            if (v >= 0 && v != BatteryValue(to, group, setting)) { int r = SetBatteryValue(to, group, setting, v); if (r != 0) return r; }
            return 0;
        }

        // Builds ZeroHook's plan under this GUID: a copy of Balanced with the numbers above, and with the screen, sleep
        // and button settings of the plan in use. The plan is not set active. A half-made one is deleted. Returns a
        // Windows error code.
        public static int Build(Guid plan, Guid userSettingsFrom, string name, string description)
        {
            if (!Exists(Balanced)) return 2;
            if (Active() == plan) return 170;
            if (Exists(plan)) { int d = Delete(plan); if (d != 0) return d; }
            int r = Copy(Balanced, plan);
            if (r != 0) return r;
            r = SetName(plan, name, description);
            if (r == 0) WriteWanted(plan, out r);
            if (r == 0 && userSettingsFrom != Balanced && Exists(userSettingsFrom))
            {
                foreach (Guid g in UserGroups)
                {
                    foreach (Guid s in SettingsOf(g)) { if (r == 0) r = CopyUserSetting(userSettingsFrom, plan, g, s); }
                }
                foreach (Guid s in UserSettings) { if (r == 0) r = CopyUserSetting(userSettingsFrom, plan, PlainGroup, s); }
                if (r == 0 && KeepLinkSaving) r = CopyUserSetting(userSettingsFrom, plan, PcieGroup, PcieLinks);
            }
            if (r != 0) Delete(plan);
            return r;
        }
    }
}

// --- 9. DiskWritesNative (what each program wrote to the drives, and an NVMe drive's health log) ---
namespace ZeroHook
{
    // A program in the Disk Writes window, with all its processes
    public sealed class DiskWriter
    {
        public string Name;      // steam.exe, System, Registry ...
        public string Path;      // \Device\HarddiskVolume3\...\steam.exe
        public string Service;   // svchost.exe, which has a row per process: the Windows services in it
        public int Pid;          // svchost.exe only
        public int Count;        // its processes that run now
        public double Hours;     // since the oldest of them started
        public double Total;     // bytes that reached a drive since they started
        public double Recent;    // the same for the last part of the time (Covered), with processes that have closed since
    }

    // What an NVMe drive says about itself in its health log
    public sealed class DriveLog
    {
        public int Used;         // % of the life it is rated for; can go past 100
        public int Spare;        // % of its spare blocks that are left
        public int Warning;      // its critical warning bits: 1 spare below its limit, 4 less reliable, 8 read-only
        public int Celsius;
        public double Hours;     // switched on
        public double Written;   // bytes in its life
        public double Read;
        public double MediaErrors;   // how often it couldn't read data back
        public double HotMinutes;    // of its life, above the temperature that its maker calls too hot
    }

    // Which programs write to the drives, from the counters Windows keeps for every process. They count what reached a
    // drive, not what a program wrote to files in memory, to pipes or to the network. Not in them: the file system's own
    // records and the copies that restore points make, which Windows books to nobody. Read-only.
    public sealed class DiskWriteReader
    {
        [DllImport("ntdll.dll")] static extern int NtQuerySystemInformation(int infoClass, IntPtr info, int length, out int needed);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern SafeFileHandle CreateFileW(string name, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool DeviceIoControl(SafeFileHandle device, uint code, byte[] input, int inputLength, byte[] output, int outputLength, out int got, IntPtr overlapped);

        sealed class Proc { public string Name, Image; public int Pid; public long Start; public ulong Written; }
        sealed class Step { public long From; public Dictionary<string, double> Bytes = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase); }

        public Dictionary<int, string> Services = new Dictionary<int, string>();   // by process ID, for svchost.exe
        public int Seconds = 60;      // how far Recent goes back
        public string Error = "";

        byte[] buffer = new byte[1 << 20];
        Dictionary<string, Proc> last;
        readonly LinkedList<Step> steps = new LinkedList<Step>();
        long lastAt;

        // Seconds that Recent covers now
        public double Covered
        {
            get { return steps.Count == 0 ? 0 : (lastAt - steps.First.Value.From) / (double)Stopwatch.Frequency; }
        }

        // SystemFullProcessInformation (148): a process's entry, its threads, then its disk counters
        List<Proc> Read()
        {
            if (IntPtr.Size != 8) { Error = "not a 64-bit process"; return null; }
            while (true)
            {
                int needed, status;
                GCHandle pin = GCHandle.Alloc(buffer, GCHandleType.Pinned);
                try
                {
                    long start = pin.AddrOfPinnedObject().ToInt64();
                    status = NtQuerySystemInformation(148, pin.AddrOfPinnedObject(), buffer.Length, out needed);
                    if (status == 0) return Parse(start);
                }
                finally { pin.Free(); }
                if (status != unchecked((int)0xC0000004) || buffer.Length >= (64 << 20)) { Error = "0x" + status.ToString("X8"); return null; }
                buffer = new byte[Math.Max(needed + (256 << 10), buffer.Length * 2)];
            }
        }

        List<Proc> Parse(long start)
        {
            var list = new List<Proc>(256);
            int at = 0;
            while (at + 256 <= buffer.Length)
            {
                int next = BitConverter.ToInt32(buffer, at), bytes = BitConverter.ToUInt16(buffer, at + 56);
                long name = BitConverter.ToInt64(buffer, at + 64) - start, counters = at + 256 + (long)BitConverter.ToUInt32(buffer, at + 4) * 136;
                if (counters + 40 > buffer.Length) break;
                string image = bytes > 0 && name >= 0 && name + bytes <= buffer.Length ? Encoding.Unicode.GetString(buffer, (int)name, bytes) : "";
                int pid = (int)BitConverter.ToInt64(buffer, at + 80);
                if (pid != 0) list.Add(new Proc
                {
                    Name = image.Substring(image.LastIndexOf('\\') + 1),
                    Image = image,
                    Pid = pid,
                    Start = BitConverter.ToInt64(buffer, at + 32),
                    Written = BitConverter.ToUInt64(buffer, (int)counters + 8)
                });
                if (next <= 0) break;
                at += next;
            }
            return list;
        }

        // Processes of the same program share a row. svchost.exe has one per process: each runs other services.
        static string KeyOf(Proc p)
        {
            return p.Name.Equals("svchost.exe", StringComparison.OrdinalIgnoreCase) ? p.Name + "|" + p.Pid : p.Name;
        }

        // One more look at the counters. False: Windows didn't give them (Error).
        public bool Take()
        {
            long now = Stopwatch.GetTimestamp();
            List<Proc> read = Read();
            if (read == null) return false;
            var seen = new Dictionary<string, Proc>(read.Count);
            var step = new Step { From = lastAt };
            foreach (Proc p in read)
            {
                string id = p.Pid + "|" + p.Start;
                seen[id] = p;
                Proc before;
                ulong had = last != null && last.TryGetValue(id, out before) ? before.Written : 0;
                if (last == null || p.Written <= had) continue;
                double sum;
                step.Bytes.TryGetValue(KeyOf(p), out sum);
                step.Bytes[KeyOf(p)] = sum + (p.Written - had);
            }
            if (last != null) steps.AddLast(step);
            last = seen;
            lastAt = now;
            while (steps.Count > 1 && Covered > Seconds + 0.5) steps.RemoveFirst();
            return true;
        }

        // After a pause: the last part of the time starts again at the next look
        public void Restart()
        {
            steps.Clear();
            last = null;
        }

        // Every program, the ones that wrote the most since they started first
        public List<DiskWriter> Rows()
        {
            var rows = new Dictionary<string, DiskWriter>(StringComparer.OrdinalIgnoreCase);
            if (last != null)
            {
                long now = DateTime.UtcNow.ToFileTimeUtc();
                foreach (Proc p in last.Values)
                {
                    DiskWriter w = Row(rows, KeyOf(p));
                    if (w.Path.Length == 0) w.Path = p.Image;
                    w.Count++;
                    w.Total += p.Written;
                    if (p.Start > 0 && now > p.Start) w.Hours = Math.Max(w.Hours, (now - p.Start) / 36e9);
                }
            }
            foreach (Step s in steps)
                foreach (KeyValuePair<string, double> b in s.Bytes) Row(rows, b.Key).Recent += b.Value;
            var list = new List<DiskWriter>(rows.Values);
            list.Sort((a, b) => a.Total != b.Total ? b.Total.CompareTo(a.Total) : string.CompareOrdinal(a.Name, b.Name));
            return list;
        }

        DiskWriter Row(Dictionary<string, DiskWriter> rows, string key)
        {
            DiskWriter w;
            if (rows.TryGetValue(key, out w)) return w;
            int cut = key.IndexOf('|');
            w = new DiskWriter { Name = cut < 0 ? key : key.Substring(0, cut), Path = "", Service = "" };
            if (cut > 0)
            {
                string services;
                w.Pid = int.Parse(key.Substring(cut + 1));
                if (Services.TryGetValue(w.Pid, out services)) w.Service = services;
            }
            rows[key] = w;
            return w;
        }

        // An NVMe drive's health log (page 2), null when the drive doesn't give one. Device: its name as Windows reports it
        // (Win32_DiskDrive.DeviceID), opened without the right to read or write anything on it.
        public static DriveLog Health(string device)
        {
            using (SafeFileHandle h = CreateFileW(device, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero))
            {
                if (h.IsInvalid) return null;
                // IOCTL_STORAGE_QUERY_PROPERTY with StorageDeviceProtocolSpecificProperty (50): NVMe (3), a log page (2), page 2,
                // the answer 40 bytes further on, 512 bytes of it
                var b = new byte[8 + 40 + 512];
                Buffer.BlockCopy(new int[] { 50, 0, 3, 2, 2, 0, 40, 512 }, 0, b, 0, 32);
                int got;
                if (!DeviceIoControl(h, 0x2D1400, b, b.Length, b, b.Length, out got, IntPtr.Zero) || got < 8 + 40 + 512) return null;
                return ParseHealthReply(b, got);
            }
        }

        public static DriveLog ParseHealthReply(byte[] b, int got)
        {
            if (b == null || b.Length < 8 + 40 + 512 || got < 8 + 40 + 512 || got > b.Length) return null;
            uint descrVer = BitConverter.ToUInt32(b, 0);
            uint descrSize = BitConverter.ToUInt32(b, 4);
            uint protoType = BitConverter.ToUInt32(b, 8);
            uint dataType = BitConverter.ToUInt32(b, 12);
            uint dataOff = BitConverter.ToUInt32(b, 24);
            uint dataLen = BitConverter.ToUInt32(b, 28);
            if (descrVer < 48u || descrSize < 48u || descrSize > (uint)got ||
                protoType != 3u || dataType != 2u || dataOff < 40u || dataLen < 512u ||
                dataLen > (uint)(got - 8) || dataOff > (uint)(got - 8) - dataLen ||
                dataLen > (uint)(b.Length - 8) || dataOff > (uint)(b.Length - 8) - dataLen) return null;
            int At = 8 + (int)dataOff;
            // Nothing but ones: the drive, or what stands between it and Windows, didn't fill the page in
            if (BitConverter.ToUInt64(b, At + 128) == ulong.MaxValue || BitConverter.ToUInt64(b, At + 48) == ulong.MaxValue) return null;
            ushort rawK = BitConverter.ToUInt16(b, At + 1);
            var log = new DriveLog
            {
                Celsius = rawK == 0 ? 0 : rawK - 273,
                Spare = b[At + 3],
                Warning = b[At],
                Used = b[At + 5],
                MediaErrors = BitConverter.ToUInt64(b, At + 160),
                HotMinutes = (double)BitConverter.ToUInt32(b, At + 192) + BitConverter.ToUInt32(b, At + 196),
                Read = BitConverter.ToUInt64(b, At + 32) * 512000.0,
                Written = BitConverter.ToUInt64(b, At + 48) * 512000.0,
                Hours = BitConverter.ToUInt64(b, At + 128)
            };
            // Every bit set, or hot for longer than it was ever on: a drive that doesn't fill these in
            if (log.MediaErrors >= ulong.MaxValue) log.MediaErrors = 0;
            if (log.HotMinutes > (log.Hours + 1) * 60) log.HotMinutes = 0;
            bool hasCriticalWarning = (log.Warning & 0xC0) == 0 && (log.Warning & 0x0D) != 0;
            return log.Hours > 0 || log.Written > 0 || hasCriticalWarning ? log : null;
        }
    }
}

// --- 10. SearchIndexNative (how big Windows' search index is, and which folder fills it) ---
namespace ZeroHook
{
    using F = System.Reflection.BindingFlags;

    // What the Windows Search service says about its index
    public sealed class SearchIndexInfo
    {
        public bool Ok;             // it answered
        public int State;           // 0 idle, 1 paused, 2 recovering, 3 and 4 going through the folders, 5 taking in changes, 6 ending
        public int Items;           // files, mail, Start menu entries and so on
        public int ToDo;            // changes it hasn't taken in yet
        public int Files = -1;      // how many of the items are files and folders, -1 when nobody counted them
        public string Folder = "";  // the folder that most of those are in (SearchIndexNative.FolderOf), "" for none
        public int InFolder;        // how many it holds, with the folders in it
        public string Error = "";
    }

    // How big the index of Windows Search is and which folder fills it, asked of the service itself. Read-only. For a service
    // that runs: asking a stopped one would start it.
    public static class SearchIndexNative
    {
        // From searchapi.h. The methods that nobody needs here only keep their place in the table.
        [ComImport, Guid("AB310581-AC80-11D1-8DF3-00C04FB6EF69"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ISearchManager
        {
            void Unused1(); void Unused2(); void Unused3(); void Unused4(); void Unused5(); void Unused6(); void Unused7();
            ISearchCatalogManager GetCatalog([MarshalAs(UnmanagedType.LPWStr)] string catalog);
        }

        [ComImport, Guid("AB310581-AC80-11D1-8DF3-00C04FB6EF50"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ISearchCatalogManager
        {
            void Unused1(); void Unused2(); void Unused3();
            void GetCatalogStatus(out int status, out int pausedReason);
            void Unused5(); void Unused6(); void Unused7(); void Unused8(); void Unused9(); void Unused10(); void Unused11(); void Unused12();
            void NumberOfItems(out int count);
            void NumberOfItemsToIndex(out int incremental, out int notifications, out int highPriority);
        }

        [ComImport, Guid("7D096C5F-AC08-4F1F-BEB7-5C22C517CE39")]
        class SearchManager { }

        const int Large = 100000;   // from this many items on, the files are counted by folder too (half a second for 220,000)

        // Waits 5 seconds at most: a service that is busy or hangs must not hold up the rest of PC Health Check
        public static SearchIndexInfo Look()
        {
            var now = new SearchIndexInfo { Error = "no answer within 5 seconds" };
            var asker = new Thread(delegate()
            {
                var i = new SearchIndexInfo();
                try
                {
                    ISearchCatalogManager index = ((ISearchManager)new SearchManager()).GetCatalog("SystemIndex");
                    int why, a, b, c;
                    index.GetCatalogStatus(out i.State, out why);
                    index.NumberOfItems(out i.Items);
                    index.NumberOfItemsToIndex(out a, out b, out c);
                    i.ToDo = a + b + c;
                    i.Ok = true;
                }
                catch (Exception e) { i.Error = e.Message; }
                Interlocked.Exchange(ref now, i);
                if (!i.Ok || i.Items < Large) return;
                var more = new SearchIndexInfo { Ok = true, State = i.State, Items = i.Items, ToDo = i.ToDo };
                try { CountFiles(more); } catch (Exception e) { more.Error = e.Message; }
                Interlocked.Exchange(ref now, more);
            });
            asker.SetApartmentState(ApartmentState.STA);
            asker.IsBackground = true;
            asker.Start();
            asker.Join(5000);
            return Volatile.Read(ref now);
        }

        // The files in the index by folder. Through ADODB: the OLE DB reader of .NET stops at the second row of a grouped
        // answer. The index calls folders what Explorer does, and in the language of the service, which isn't always the
        // user's ("C:\Benutzer\..."). So it is asked for its name of the users' folder, and the folder that FolderOf found
        // gets its real path from the address of one file in it.
        static void CountFiles(SearchIndexInfo i)
        {
            Type t = Type.GetTypeFromProgID("ADODB.Connection");
            if (t == null) { i.Error = "no ADODB"; return; }
            object connection = Activator.CreateInstance(t);
            try
            {
                t.InvokeMember("CommandTimeout", F.SetProperty, null, connection, new object[] { 10 });
                t.InvokeMember("Open", F.InvokeMethod, null, connection, new object[] { "Provider=Search.CollatorDSO;Extended Properties=\"Application=Windows\"" });
                object[,] rows = Ask(connection, "GROUP ON System.ItemFolderPathDisplay AGGREGATE COUNT() as 'n' OVER (SELECT System.ItemUrl FROM SystemIndex WHERE SCOPE='file:')", "SYSTEM.ITEMFOLDERPATHDISPLAY", "n");
                int n = rows.GetLength(1), all = 0;
                var folders = new string[n];
                var files = new int[n];
                for (int k = 0; k < n; k++)
                {
                    folders[k] = rows[0, k] as string ?? "";
                    files[k] = Convert.ToInt32(rows[1, k]);
                    all += files[k];
                }
                i.Files = all;

                string users = Path.GetDirectoryName(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)) ?? "", shown = "";
                object[,] some = Ask(connection, "SELECT TOP 9 System.ItemFolderPathDisplay FROM SystemIndex WHERE SCOPE='file:" + users.Replace('\\', '/').Replace("'", "''") + "/'", "SYSTEM.ITEMFOLDERPATHDISPLAY");
                for (int k = 0; k < some.GetLength(1) && shown.Length == 0; k++) shown = Start(some[0, k] as string, users.Split('\\').Length);

                string found = FolderOf(folders, files, new[] { users, shown }, out i.InFolder);
                if (found.Length == 0) return;
                string real = "", one = Array.Find(folders, f => (f + "\\").StartsWith(found + "\\", StringComparison.OrdinalIgnoreCase));
                some = Ask(connection, "SELECT TOP 1 System.ItemUrl FROM SystemIndex WHERE System.ItemFolderPathDisplay='" + one.Replace("'", "''") + "'", "SYSTEM.ITEMURL");
                if (some.GetLength(1) > 0) real = Start(PathOf(some[0, 0] as string), found.Split('\\').Length);
                i.Folder = WithoutUser(real.Length > 0 ? real : found, new[] { users, shown });
            }
            finally
            {
                try { t.InvokeMember("Close", F.InvokeMethod, null, connection, null); } catch (Exception) { }
                Marshal.FinalReleaseComObject(connection);
            }
        }

        // One question to Windows Search: [field, row]
        static object[,] Ask(object connection, string question, params object[] fields)
        {
            object answer = connection.GetType().InvokeMember("Execute", F.InvokeMethod, null, connection, new object[] { question });
            try
            {
                Type t = answer.GetType();
                if ((bool)t.InvokeMember("EOF", F.GetProperty, null, answer, null)) return new object[fields.Length, 0];
                return (object[,])t.InvokeMember("GetRows", F.InvokeMethod, null, answer, new object[] { -1, 0, fields });
            }
            finally { Marshal.FinalReleaseComObject(answer); }
        }

        // The first parts of a path, "" when it has fewer
        static string Start(string path, int parts)
        {
            string[] p = (path ?? "").Split('\\');
            return p.Length < parts || p[parts - 1].Length == 0 ? "" : string.Join("\\", p, 0, parts);
        }

        // "file:C:/Users/..." as a path
        static string PathOf(string address)
        {
            return address != null && address.StartsWith("file:", StringComparison.OrdinalIgnoreCase) ? address.Substring(5).Replace('/', '\\') : "";
        }

        // Of a folder inside a user's own one only the part after it ("Desktop\Scans"), which has no name of a person in it
        public static string WithoutUser(string folder, string[] users)
        {
            foreach (string u in users)
            {
                if (u.Length == 0 || !folder.StartsWith(u + "\\", StringComparison.OrdinalIgnoreCase)) continue;
                int cut = folder.IndexOf('\\', u.Length + 1);
                return cut < 0 ? "" : folder.Substring(cut + 1);
            }
            return folder;
        }

        // A drive, a server, the folder of all users or one user's own folder: too much to take out of the index
        static bool TooWide(string folder, string[] users)
        {
            int cut = folder.LastIndexOf('\\');
            if (cut < 2) return true;
            foreach (string u in users)
                if (u.Length > 0 && (folder.Equals(u, StringComparison.OrdinalIgnoreCase) || folder.Substring(0, cut).Equals(u, StringComparison.OrdinalIgnoreCase))) return true;
            return false;
        }

        // The folder that fills an index, "" when there is none. It goes down from the drive with the most files, always to the
        // folder with the most. The first one that isn't too wide counts when it has 10,000 files and a third of all; a folder
        // inside it is the better answer as long as it has 4 of 5 of those. Files: in each folder itself, without the folders
        // in it. Users: the folder with all users' folders, by every name it has.
        public static string FolderOf(string[] folders, int[] files, string[] users, out int inFolder)
        {
            inFolder = 0;
            int all = 0, first = 0;
            var sums = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var inside = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            for (int k = 0; k < folders.Length; k++)
            {
                string at = folders[k].TrimEnd('\\');
                if (at.Length == 0 || files[k] <= 0) continue;
                all += files[k];
                while (at.Length > 0)
                {
                    int sum, cut = at.LastIndexOf('\\');
                    string up = cut < 2 ? "" : at.Substring(0, cut);
                    if (!sums.TryGetValue(at, out sum))
                    {
                        List<string> there;
                        if (!inside.TryGetValue(up, out there)) inside[up] = there = new List<string>();
                        there.Add(at);
                    }
                    sums[at] = sum + files[k];
                    at = up;
                }
            }
            string here = "";
            while (true)
            {
                string next = null;
                int most = 0;
                List<string> there;
                if (inside.TryGetValue(here, out there))
                    foreach (string f in there) if (sums[f] > most) { most = sums[f]; next = f; }
                if (here.Length == 0 || TooWide(here, users))
                {
                    if (next == null || most < 10000 || most * 3L < all) return "";
                }
                else
                {
                    if (first == 0) first = sums[here];
                    if (next == null || most * 5L < first * 4L) break;
                }
                here = next;
            }
            inFolder = sums[here];
            return here;
        }
    }
}

// --- 20. ProgramUseNative (what each program did during a check: disk, page faults, thread switches) ---
namespace ZeroHook
{
    // What a program did between two looks, all its processes together
    public sealed class ProgramUse
    {
        public string Name;     // steam.exe; "Windows (System)" for process 4
        public double ReadMB;   // read from the drives
        public double Faults;   // times it had to wait for memory that was on the disk (hard page faults)
        public double Wakes;    // how often Windows switched to one of its threads, per second
    }

    // Windows' own counters of every process, looked at before and after a check: nothing runs in between. Read-only.
    // The kernel trace can't tell who reads: Windows' own threads do most of the reading for the programs.
    public sealed class ProgramUseSnap
    {
        [DllImport("ntdll.dll")] static extern int NtQuerySystemInformation(int infoClass, IntPtr info, int length, out int needed);

        sealed class Proc { public int Pid; public string Name; public ulong Read; public uint Faults; public ulong Wakes; }

        public bool Ok;
        public string Error = "";
        long tick;
        // The key is the process' number and its start: Windows uses a number again once it is free
        readonly Dictionary<string, Proc> all = new Dictionary<string, Proc>();

        public ProgramUseSnap()
        {
            if (IntPtr.Size != 8) { Error = "not a 64-bit process"; return; }
            int size = 2 << 20;
            for (int turn = 0; turn < 4; turn++)
            {
                IntPtr p = Marshal.AllocHGlobal(size);
                try
                {
                    int needed;
                    tick = Stopwatch.GetTimestamp();
                    int status = NtQuerySystemInformation(148, p, size, out needed);
                    if (status == 0) { Parse(p, size); Ok = all.Count > 0; Error = Ok ? "" : "no processes"; return; }
                    Error = "0x" + status.ToString("X8");
                    if (status != unchecked((int)0xC0000004) || size >= (64 << 20)) return;  // anything but "too small"
                    size = Math.Max(needed + (512 << 10), size * 2);
                }
                finally { Marshal.FreeHGlobal(p); }
            }
        }

        // SystemFullProcessInformation (148): each process has an entry (256 bytes), its threads (136 bytes each), its disk
        // counters (40 bytes) and how often its threads were switched to, also the ones that have ended since
        void Parse(IntPtr info, int size)
        {
            byte[] b = new byte[size];
            Marshal.Copy(info, b, 0, size);
            long start = info.ToInt64();
            int at = 0;
            while (at + 256 <= size)
            {
                int next = BitConverter.ToInt32(b, at), threads = BitConverter.ToInt32(b, at + 4), bytes = BitConverter.ToUInt16(b, at + 56);
                long name = BitConverter.ToInt64(b, at + 64) - start, disk = at + 256 + (long)threads * 136;
                if (threads < 0 || disk + 48 > size) break;
                long pid = BitConverter.ToInt64(b, at + 80);
                if (pid != 0)
                {
                    Proc q = new Proc();
                    string image = bytes > 0 && name >= 0 && name + bytes <= size ? Encoding.Unicode.GetString(b, (int)name, bytes) : "";
                    image = pid == 4 ? "Windows (System)" : image.Substring(image.LastIndexOf('\\') + 1);
                    q.Pid = (int)pid;
                    q.Name = image.Length > 64 ? image.Substring(0, 64) : image;
                    q.Faults = BitConverter.ToUInt32(b, at + 16);
                    q.Read = BitConverter.ToUInt64(b, (int)disk);
                    q.Wakes = BitConverter.ToUInt64(b, (int)disk + 40);
                    all[pid + "|" + BitConverter.ToInt64(b, at + 32)] = q;
                }
                if (next <= 0) break;
                at += next;
            }
        }

        // Seconds from an earlier look to this one, 0 without one
        public double SecondsSince(ProgramUseSnap a)
        {
            return a == null || !a.Ok || !Ok || tick <= a.tick ? 0.0 : (tick - a.tick) / (double)Stopwatch.Frequency;
        }

        // What the programs did between two looks, the one that read the most first. Without: a process that is left out
        // (the check's own), 0 for none. A program that closed in between is missing, one that was started counts from
        // its start.
        public static ProgramUse[] Diff(ProgramUseSnap a, ProgramUseSnap b, int without)
        {
            return Diff(a, b, without, null);
        }

        // Services: the names for svchost.exe by process (ZhServiceHost.Now), null for none
        public static ProgramUse[] Diff(ProgramUseSnap a, ProgramUseSnap b, int without, Dictionary<int, string> services)
        {
            double secs = b == null ? 0.0 : b.SecondsSince(a);
            if (secs <= 0.0) return new ProgramUse[0];
            Dictionary<string, ProgramUse> by = new Dictionary<string, ProgramUse>(StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<string, Proc> kv in b.all)
            {
                Proc now = kv.Value, had;
                if (now.Name.Length == 0 || now.Pid == without) continue;
                a.all.TryGetValue(kv.Key, out had);
                ProgramUse u;
                string name = now.Name, service;
                if (services != null && name.Equals("svchost.exe", StringComparison.OrdinalIgnoreCase) && services.TryGetValue(now.Pid, out service)) name = service;
                if (!by.TryGetValue(name, out u)) { u = new ProgramUse(); u.Name = name; by[name] = u; }
                u.ReadMB += (now.Read - (had == null ? 0UL : Math.Min(had.Read, now.Read))) / 1048576.0;
                u.Faults += unchecked(now.Faults - (had == null ? 0U : had.Faults));
                u.Wakes += (now.Wakes - (had == null ? 0UL : Math.Min(had.Wakes, now.Wakes))) / secs;
            }
            List<ProgramUse> l = new List<ProgramUse>(by.Values);
            l.Sort(delegate(ProgramUse x, ProgramUse y) { int c = y.ReadMB.CompareTo(x.ReadMB); return c != 0 ? c : string.CompareOrdinal(x.Name, y.Name); });
            return l.ToArray();
        }
    }
}

// --- 18. DpcWatchNative (the CPU's speed, programs on the graphics card and USB drop-outs during a check) ---
namespace ZeroHook.DpcWatch
{
    // One program's time on one engine of a graphics card while a check measured
    public sealed class ZhGpuUse
    {
        public int Pid;
        // The program's full path, "" when Windows didn't give it, "*" when the program had closed by then. It can hold the
        // account's name: a report gets the file name.
        public string Path = "";
        // The graphics card (0x00000000_0x0000ABCD_phys_0) and its engine: 3D, Compute_0, Copy, VideoDecode...
        public string Adapter = "";
        public int Engine;
        public string EngineType = "";
        // Share of the measured time in percent
        public double AvgPct;
    }

    public sealed class ZhUsageResult
    {
        // GpuOk: Gpu has the programs' times on the graphics card. GpuError: why it has none, for the log.
        public bool GpuOk;
        public string GpuError = "";
        public ZhGpuUse[] Gpu = new ZhGpuUse[0];
        // How fast the CPU ran while it worked, in percent of its base speed over the measured time (-1: unknown): all cores
        // together, and the fastest one
        public double CpuSpeedPct = -1.0;
        public double CpuFastestPct = -1.0;
        // CpuOk: Windows said how fast the CPU may run. In how many of the samples that was below 100%, their share, and the
        // middle one of those limits.
        public bool CpuOk;
        public int CpuSamples;
        public int CpuLimitedSamples;
        public double CpuLimitedShare;
        public double CpuLimitPct = 100.0;
        // Windows' reasons for a limit, seen meanwhile. What they mean isn't documented for this counter: for the log only.
        public int CpuLimitFlags;
        public int Samples;
        public double Seconds;
    }

    // Reads two of Windows' performance counter sets while a check measures: how fast the CPU ran and may run (Processor
    // Information), and with a game each program's time on the graphics card (GPU Engine). All averages come from running
    // totals, so a sample every few seconds is enough. One thread opens the counters, reads them and closes them; the methods
    // only tell it what to do. So each of them can be called from any thread, at any time and more than once, nothing starts
    // again after Stop or Dispose, and a check only has to dispose this, however it ends.
    public sealed class ZhUsageSampler : IDisposable
    {
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
        static extern uint PdhOpenQueryW(IntPtr source, IntPtr user, out IntPtr query);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
        static extern uint PdhAddEnglishCounterW(IntPtr query, string path, IntPtr user, out IntPtr counter);
        [DllImport("pdh.dll")]
        static extern uint PdhCollectQueryData(IntPtr query);
        [DllImport("pdh.dll")]
        static extern uint PdhCloseQuery(IntPtr query);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
        static extern uint PdhGetRawCounterArrayW(IntPtr counter, ref uint size, out uint count, IntPtr buffer);
        [DllImport("pdh.dll")]
        static extern uint PdhGetRawCounterValue(IntPtr counter, IntPtr type, out Raw value);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
        [DllImport("kernel32.dll")]
        static extern bool CloseHandle(IntPtr handle);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        static extern bool QueryFullProcessImageNameW(IntPtr process, uint flags, StringBuilder name, ref uint size);

        // PDH_RAW_COUNTER: 40 bytes. In an array (PDH_RAW_COUNTER_ITEM_W, 48 bytes) the name's pointer comes before it.
        [StructLayout(LayoutKind.Explicit, Size = 40)]
        struct Raw
        {
            [FieldOffset(0)] public uint Status;
            [FieldOffset(4)] public long Time;
            [FieldOffset(16)] public long First;
            [FieldOffset(24)] public long Second;
            [FieldOffset(32)] public uint Multi;
        }

        // One program's engine: its running total at the last sample, and what came on top while it was measured (100 ns)
        sealed class Engine
        {
            public int Pid, Index;
            public string Type, Adapter;
            public string Path;    // the program, once it was asked for
            public long Last, Sum;
        }

        const uint MoreData = 0x800007D2u;
        const int ItemSize = 48;
        const uint MaxBuffer = 8u * 1024u * 1024u;
        // Loaded, but the measurement never began: the counters aren't kept longer than this
        const int IdleMs = 60000;

        // What the callers and the thread tell each other
        readonly object sync = new object();
        Thread worker;
        bool withGpu, ready, go, last, quit, done;
        int everyMs;
        long endAt;
        ZhUsageResult result;
        // Why Prepare gave false, for the log
        public string Problem = "";

        // From here on only the thread's
        readonly Dictionary<string, Engine> engines = new Dictionary<string, Engine>(1024, StringComparer.Ordinal);
        // What programs had used whose number Windows gave to another one meanwhile
        readonly List<Engine> gone = new List<Engine>();
        readonly Dictionary<int, string> names = new Dictionary<int, string>();
        readonly List<double> limits = new List<double>();
        // Each core's two running totals at the last sample ("% Processor Performance" is the change of the first over the
        // change of the second), and what came on top of each since the first sample
        readonly Dictionary<string, long[]> cores = new Dictionary<string, long[]>(StringComparer.Ordinal);
        IntPtr query, gpuTime, speed, limit, flags, buffer;
        uint bufferSize;
        long firstQpc, lastQpc, gpuFirst, gpuLast;
        int samples, limitFlags;
        string gpuError = "";

        // Loads the counters. That takes over 0.1 s of CPU time, so it runs before the measurement. False when they aren't
        // there after waitMs, or not at all (Problem).
        public bool Prepare(bool gpu, int waitMs)
        {
            lock (sync)
            {
                if (worker == null && !last && !quit)
                {
                    withGpu = gpu;
                    Thread t = new Thread(Run);
                    t.IsBackground = true;
                    t.Name = "ZeroHook usage";
                    t.Start();
                    worker = t;
                    long until = After(waitMs);
                    while (!ready && !done && !last && !quit && WaitUntil(until)) { }
                    if (!ready)
                    {
                        // Nobody asks for it any more: it closes what it has opened
                        quit = true;
                        if (Problem.Length == 0) Problem = "no answer in time";
                    }
                }
                return ready && !last && !quit;
            }
        }

        // The first sample now, then one every so many seconds until Stop or Dispose, at the latest until atMostSeconds from now
        public bool Start(int everySeconds, int atMostSeconds)
        {
            lock (sync)
            {
                if (!ready || go || last || quit) return false;
                everyMs = 1000 * Math.Max(1, everySeconds);
                endAt = After(1000.0 * Math.Max(1, atMostSeconds));
                go = true;
                Monitor.PulseAll(sync);
                return true;
            }
        }

        // Takes the last sample and gives the result; a second call gives the same one
        public ZhUsageResult Stop() { return End(false, 2000); }

        public void Dispose() { End(true, 1000); }

        ZhUsageResult End(bool drop, int waitMs)
        {
            lock (sync)
            {
                if (drop) quit = true; else last = true;
                Monitor.PulseAll(sync);
                if (worker != null)
                {
                    long until = After(waitMs);
                    while (!done && WaitUntil(until)) { }
                }
                if (result != null) return result;
                ZhUsageResult none = new ZhUsageResult();
                // Not done: still inside one of Windows' calls. When that comes back, the thread closes everything itself.
                if (worker != null && !done) { quit = true; none.GpuError = "timeout"; }
                else none.GpuError = Problem;
                return none;
            }
        }

        static long After(double ms) { return Stopwatch.GetTimestamp() + (long)(ms * Stopwatch.Frequency / 1000.0); }

        // Lets sync go until somebody pulses it, at most until then. False when that time has come.
        bool WaitUntil(long until)
        {
            double left = 1000.0 * (until - Stopwatch.GetTimestamp()) / Stopwatch.Frequency;
            if (left <= 0.0) return false;
            Monitor.Wait(sync, (int)Math.Ceiling(Math.Min(60000.0, left)));
            return true;
        }

        void Run()
        {
            try
            {
                bool ok = Open();
                lock (sync)
                {
                    ready = ok;
                    Monitor.PulseAll(sync);
                    long until = After(IdleMs);
                    while (ready && !go && !last && !quit && WaitUntil(until)) { }
                    // After this, Start gives false
                    if (!ready || !go || quit) { ready = false; return; }
                }
                bool more = true;
                while (more)
                {
                    Sample();
                    long next = Math.Min(After(everyMs), endAt);
                    lock (sync)
                    {
                        while (!last && !quit && WaitUntil(next)) { }
                        if (quit) return;
                        more = !last && Stopwatch.GetTimestamp() < endAt;
                    }
                }
                Sample();
                ZhUsageResult sum = Sum();
                lock (sync) result = sum;
            }
            // An exception that leaves a thread would end the process
            catch (Exception ex) { if (Problem.Length == 0) Problem = ex.GetType().Name; }
            finally
            {
                if (query != IntPtr.Zero) PdhCloseQuery(query);
                if (buffer != IntPtr.Zero) Marshal.FreeHGlobal(buffer);
                query = buffer = IntPtr.Zero;
                lock (sync) { ready = false; done = true; Monitor.PulseAll(sync); }
            }
        }

        bool Open()
        {
            uint rc = PdhOpenQueryW(IntPtr.Zero, IntPtr.Zero, out query);
            if (rc != 0u) { query = IntPtr.Zero; Problem = "query 0x" + rc.ToString("X8"); return false; }
            speed = Add("\\Processor Information(*)\\% Processor Performance");
            limit = Add("\\Processor Information(_Total)\\% Performance Limit");
            flags = Add("\\Processor Information(_Total)\\Performance Limit Flags");
            if (withGpu)
            {
                gpuTime = Add("\\GPU Engine(*)\\Running Time");
                if (gpuTime == IntPtr.Zero) gpuError = Problem;
            }
            if (speed == IntPtr.Zero && limit == IntPtr.Zero && gpuTime == IntPtr.Zero) return false;
            bufferSize = withGpu ? 262144u : 32768u;
            buffer = Marshal.AllocHGlobal((int)bufferSize);
            // The first collection sets the counters up; their values are read from Start's first sample on
            PdhCollectQueryData(query);
            return true;
        }

        // The names are English on every Windows
        IntPtr Add(string path)
        {
            IntPtr counter;
            uint rc = PdhAddEnglishCounterW(query, path, IntPtr.Zero, out counter);
            if (rc == 0u) return counter;
            Problem = "counter 0x" + rc.ToString("X8");
            return IntPtr.Zero;
        }

        void Sample()
        {
            long now = Stopwatch.GetTimestamp();
            if (PdhCollectQueryData(query) != 0u) return;
            if (speed != IntPtr.Zero) ReadCores();
            Raw r;
            if (limit != IntPtr.Zero && PdhGetRawCounterValue(limit, IntPtr.Zero, out r) == 0u && r.Status <= 1u && r.First > 0L)
            {
                limits.Add(r.First);
                Raw f;
                if (r.First < 100L && flags != IntPtr.Zero && PdhGetRawCounterValue(flags, IntPtr.Zero, out f) == 0u && f.Status <= 1u) limitFlags |= (int)f.First;
            }
            if (gpuTime != IntPtr.Zero) ReadGpu(now);
            if (samples == 0) firstQpc = now;
            lastQpc = now;
            samples++;
        }

        // One counter's values for all its instances into buffer, which grows when it is too small
        uint ReadArray(IntPtr counter, out uint count)
        {
            uint size = bufferSize;
            uint rc = PdhGetRawCounterArrayW(counter, ref size, out count, buffer);
            if (rc != MoreData) return rc;
            // How much it needs is only reliable when asked for with 0 (PdhGetRawCounterArray's documentation). That can be less
            // than a moment ago, when a program has closed since.
            size = 0u;
            if (PdhGetRawCounterArrayW(counter, ref size, out count, IntPtr.Zero) != MoreData || size == 0u || size > MaxBuffer) { count = 0u; return MoreData; }
            if (size + 65536u > bufferSize)
            {
                IntPtr bigger = Marshal.AllocHGlobal((int)(size + 65536u));
                Marshal.FreeHGlobal(buffer);
                buffer = bigger;
                bufferSize = size + 65536u;
            }
            size = bufferSize;
            return PdhGetRawCounterArrayW(counter, ref size, out count, buffer);
        }

        void ReadCores()
        {
            uint count;
            if (ReadArray(speed, out count) != 0u) return;
            long p = buffer.ToInt64();
            for (uint i = 0; i < count; i++, p += ItemSize)
            {
                if ((uint)Marshal.ReadInt32(new IntPtr(p + 8L)) > 1u) continue;
                string name = Marshal.PtrToStringUni(Marshal.ReadIntPtr(new IntPtr(p)));
                // Windows' own total of all cores is the average of their numbers, also of those that began again (AddCore)
                if (name.IndexOf("_Total", StringComparison.Ordinal) >= 0) continue;
                long a = Marshal.ReadInt64(new IntPtr(p + 24L)), b = Marshal.ReadInt64(new IntPtr(p + 32L));
                long[] c;
                if (cores.TryGetValue(name, out c)) AddCore(c, a, b);
                else cores[name] = new long[] { a, b, 0L, 0L };
            }
        }

        // A core's next sample: a and b are its two running totals now. The second one, the time it worked in 100 ns, has only
        // 32 bits: it begins again after 7 minutes of work, so what came on top is added up from sample to sample.
        public static void AddCore(long[] core, long a, long b)
        {
            long up = a - core[0], work = b - core[1];
            if (work < 0L && b <= 0xFFFFFFFFL && core[1] <= 0xFFFFFFFFL) work += 0x100000000L;
            core[0] = a;
            core[1] = b;
            // Anything else that goes back, or minutes of work between two samples: not the same total any more
            if (up < 0L || work <= 0L || work > 0x7FFFFFFFL) return;
            core[2] += up;
            core[3] += work;
        }

        // The totals go on when a sample can't be read, so the next one also has what came on top until then
        void ReadGpu(long now)
        {
            uint count;
            uint rc = ReadArray(gpuTime, out count);
            if (rc != 0u) { gpuError = "read 0x" + rc.ToString("X8"); return; }
            // 100 ns since the last sample that could be read, 0 for the first one
            long spanned = gpuLast > 0L ? (long)((now - gpuLast) * 10000000.0 / Stopwatch.Frequency) : 0L;
            if (gpuFirst == 0L) gpuFirst = now;
            gpuLast = now;
            long p = buffer.ToInt64();
            for (uint i = 0; i < count; i++, p += ItemSize)
            {
                if ((uint)Marshal.ReadInt32(new IntPtr(p + 8L)) > 1u) continue;
                long value = Marshal.ReadInt64(new IntPtr(p + 24L));
                string name = Marshal.PtrToStringUni(Marshal.ReadIntPtr(new IntPtr(p)));
                Engine e;
                if (!engines.TryGetValue(name, out e))
                {
                    e = Parse(name);
                    engines[name] = e;
                    // New since the last sample: its time so far belongs to the check, when it can be from after that sample
                    if (e != null) e.Last = (spanned > 0L && value <= spanned) ? 0L : value;
                }
                if (e == null) continue;
                long d = value - e.Last;
                // Smaller than before: the number belongs to another program now (Windows gives them out again). What was counted
                // until then stays the old one's.
                if (d < 0L)
                {
                    d = value;
                    names.Remove(e.Pid);
                    if (e.Sum > 0L)
                    {
                        Engine was = new Engine();
                        was.Pid = e.Pid; was.Index = e.Index; was.Type = e.Type; was.Adapter = e.Adapter; was.Path = e.Path ?? "*"; was.Sum = e.Sum;
                        gone.Add(was);
                    }
                    e.Sum = 0L;
                    e.Path = null;
                }
                e.Last = value;
                if (spanned <= 0L || d <= 0L) continue;
                if (d > spanned) d = spanned;
                e.Sum += d;
                // The name is asked for while the program runs, and only for the few that use the card
                if (e.Path == null && d >= spanned / 200L) e.Path = PathOf(e.Pid);
            }
        }

        string PathOf(int pid)
        {
            string path;
            if (!names.TryGetValue(pid, out path)) { path = NameOf(pid); names[pid] = path; }
            return path;
        }

        // pid_1234_luid_0x00000000_0x0000ABCD_phys_0_eng_3_engtype_3D, the same on every Windows
        static Engine Parse(string name)
        {
            int a = name.IndexOf("_luid_", StringComparison.Ordinal), b = name.IndexOf("_eng_", StringComparison.Ordinal), c = name.IndexOf("_engtype_", StringComparison.Ordinal);
            if (!name.StartsWith("pid_", StringComparison.Ordinal) || a < 5 || b < a + 6 || c < b + 5) return null;
            Engine e = new Engine();
            if (!int.TryParse(name.Substring(4, a - 4), out e.Pid) || !int.TryParse(name.Substring(b + 5, c - b - 5), out e.Index)) return null;
            e.Adapter = name.Substring(a + 6, b - a - 6);
            string t = name.Substring(c + 9);
            int hash = t.IndexOf('#');
            e.Type = hash > 0 ? t.Substring(0, hash) : t;
            return e;
        }

        // "" when Windows doesn't give it, "*" for a program that has closed
        static string NameOf(int pid)
        {
            if (pid == 4 || pid == 0) return "System";
            // PROCESS_QUERY_LIMITED_INFORMATION
            IntPtr h = OpenProcess(0x1000u, false, pid);
            if (h == IntPtr.Zero) return Marshal.GetLastWin32Error() == 87 ? "*" : "";
            try
            {
                StringBuilder sb = new StringBuilder(1024);
                uint n = 1024u;
                return QueryFullProcessImageNameW(h, 0u, sb, ref n) ? sb.ToString() : "";
            }
            finally { CloseHandle(h); }
        }

        ZhUsageResult Sum()
        {
            ZhUsageResult res = new ZhUsageResult();
            res.Samples = samples;
            res.Seconds = (samples > 1) ? (lastQpc - firstQpc) / (double)Stopwatch.Frequency : 0.0;
            // All cores together: each one counts as much as it worked
            double up = 0.0, work = 0.0;
            long most = 0L;
            foreach (long[] c in cores.Values) most = Math.Max(most, c[3]);
            foreach (long[] c in cores.Values)
            {
                if (c[2] <= 0L || c[3] <= 0L) continue;
                up += c[2];
                work += c[3];
                // One that only woke up now and then says nothing about how fast the ones ran that did the work
                if (c[3] >= most / 20L) res.CpuFastestPct = Math.Max(res.CpuFastestPct, (double)c[2] / c[3]);
            }
            if (work > 0.0) res.CpuSpeedPct = up / work;
            if (limits.Count > 0)
            {
                List<double> low = new List<double>();
                foreach (double x in limits) if (x < 100.0) low.Add(x);
                res.CpuOk = true;
                res.CpuSamples = limits.Count;
                res.CpuLimitedSamples = low.Count;
                res.CpuLimitedShare = low.Count / (double)limits.Count;
                if (low.Count > 0) { low.Sort(); res.CpuLimitPct = low[low.Count / 2]; }
                res.CpuLimitFlags = limitFlags;
            }
            // Their times need two samples that could be read
            double gpuSec = (gpuLast - gpuFirst) / (double)Stopwatch.Frequency;
            if (gpuTime == IntPtr.Zero || gpuSec <= 0.0) { res.GpuError = gpuError; return res; }
            res.GpuOk = true;
            List<ZhGpuUse> list = new List<ZhGpuUse>();
            List<Engine> all = new List<Engine>(engines.Values);
            all.AddRange(gone);
            foreach (Engine e in all)
            {
                double avg = (e != null) ? 100.0 * (e.Sum / 10000000.0) / gpuSec : 0.0;
                if (avg < 0.05) continue;
                if (e.Path == null) e.Path = PathOf(e.Pid);
                ZhGpuUse u = new ZhGpuUse();
                u.Pid = e.Pid; u.Path = e.Path; u.Adapter = e.Adapter; u.Engine = e.Index; u.EngineType = e.Type; u.AvgPct = Math.Min(100.0, avg);
                list.Add(u);
            }
            list.Sort(delegate(ZhGpuUse x, ZhGpuUse y) { return y.AvgPct.CompareTo(x.AvgPct); });
            res.Gpu = list.ToArray();
            return res;
        }
    }

    // One USB device or hub that arrived or left while a check measured. Link is Windows' interface path: it contains the
    // serial number, so it stays inside ZhDeviceWatch and never gets into a report or a log.
    public sealed class ZhUsbEvent
    {
        public long Qpc;
        public bool Arrived;
        public bool Hub;
        public string Link = "";
    }

    // A device that left and came back, and how often. A hub counts with everything on it, and has no name.
    public sealed class ZhUsbDrop
    {
        public string Name = "";
        public bool Hub;
        public int Count;
    }

    // One moment at which Windows' list of USB devices changed: "drop" for both halves of a drop-out, else "in" or "out"
    public sealed class ZhUsbMove
    {
        public long Qpc;
        public string Kind = "";
    }

    public sealed class ZhUsbFound
    {
        public ZhUsbDrop[] Drops = new ZhUsbDrop[0];
        public ZhUsbMove[] Moves = new ZhUsbMove[0];
        // Moves that belong together (within a quarter second) as one: a hub's drop-out moves all its devices at once
        public int Moments;
        public double Seconds;
        // Events that no longer had room in the list
        public int Lost;
    }

    // Notes USB devices that arrive or leave, without polling: Windows calls OnEvent on a thread of its own pool. Start and Stop
    // can be called from any thread and more than once; after Stop nothing starts again, and Stop takes a second at most.
    public sealed class ZhDeviceWatch : IDisposable
    {
        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        delegate uint NotifyCallback(IntPtr notify, IntPtr context, int action, IntPtr eventData, uint eventDataSize);

        // CM_NOTIFY_FILTER: 16 bytes of header and a union as long as WCHAR InstanceId[200], 416 bytes on x86 and x64
        [StructLayout(LayoutKind.Explicit, Size = 416)]
        struct Filter
        {
            [FieldOffset(0)] public uint Size;
            [FieldOffset(4)] public uint Flags;
            [FieldOffset(8)] public int FilterType;
            [FieldOffset(12)] public uint Reserved;
            [FieldOffset(16)] public Guid ClassGuid;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct PropertyKey { public Guid Set; public uint Id; }

        [DllImport("cfgmgr32.dll")]
        static extern uint CM_Register_Notification(ref Filter filter, IntPtr context, NotifyCallback callback, out IntPtr notify);
        [DllImport("cfgmgr32.dll")]
        static extern uint CM_Unregister_Notification(IntPtr notify);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
        static extern uint CM_Locate_DevNodeW(out uint node, string id, uint flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
        static extern uint CM_Get_DevNode_PropertyW(uint node, ref PropertyKey key, out uint type, byte[] buffer, ref uint size, uint flags);

        // GUID_DEVINTERFACE_USB_DEVICE and GUID_DEVINTERFACE_USB_HUB (usbiodef.h): exactly one per USB device or hub
        static readonly Guid UsbDevice = new Guid("A5DCBF10-6530-11D2-901F-00C04FB951ED");
        static readonly Guid UsbHub = new Guid("F18A0E88-C30C-11D0-8815-00A0C906BED8");
        // Setting and number of a device's properties (devpkey.h)
        const string Naming = "A45C254E-DF1C-4EFD-8020-67D146A850E0", Reported = "540B947E-8B40-45BC-A8A2-6A0B894CBDA2";
        const string Relations = "4340A6C5-93FA-4706-972C-7B648008A5A7", Kept = "83DA6326-97A6-4088-9453-A1923F573B29";
        const int MaxEvents = 512;

        // A watch that Windows can still call must not be collected, whoever has forgotten it
        static readonly List<ZhDeviceWatch> registered = new List<ZhDeviceWatch>();
        // gate: Start and Stop, one after the other. sync: the events alone, because Stop waits for a call that is running.
        readonly object gate = new object();
        readonly object sync = new object();
        readonly List<ZhUsbEvent> events = new List<ZhUsbEvent>();
        NotifyCallback callback;
        IntPtr deviceNotify, hubNotify;
        volatile bool closed;
        int lost;
        // Windows' answer when Start gave false, for the log
        public uint LastError;

        public bool Start()
        {
            lock (gate)
            {
                if (closed) return false;
                if (callback != null) return deviceNotify != IntPtr.Zero;
                callback = OnEvent;
                lock (registered) registered.Add(this);
                LastError = Register(UsbDevice, out deviceNotify);
                if (LastError != 0u) deviceNotify = IntPtr.Zero;
                else if (Register(UsbHub, out hubNotify) != 0u) hubNotify = IntPtr.Zero;
                // Stop came meanwhile and may not have waited for this
                if (closed) End();
                return deviceNotify != IntPtr.Zero;
            }
        }

        uint Register(Guid cls, out IntPtr notify)
        {
            Filter f = new Filter();
            f.Size = 416u;
            f.ClassGuid = cls;
            return CM_Register_Notification(ref f, IntPtr.Zero, callback, out notify);
        }

        uint OnEvent(IntPtr notify, IntPtr context, int action, IntPtr data, uint size)
        {
            // An exception that leaves this method would end the process
            try
            {
                long now = Stopwatch.GetTimestamp();
                if (action != 0 && action != 1) return 0u;
                ZhUsbEvent e = Read(data, size);
                if (e == null) return 0u;
                e.Qpc = now;
                e.Arrived = (action == 0);
                lock (sync) { if (events.Count < MaxEvents) events.Add(e); else lost++; }
            }
            catch { }
            return 0u;
        }

        // CM_NOTIFY_EVENT_DATA: FilterType @0, Reserved @4, ClassGuid @8, SymbolicLink @24
        public static ZhUsbEvent Read(IntPtr data, uint size)
        {
            if (data == IntPtr.Zero || size < 28u || Marshal.ReadInt32(data) != 0) return null;
            byte[] g = new byte[16];
            Marshal.Copy(new IntPtr(data.ToInt64() + 8L), g, 0, 16);
            ZhUsbEvent e = new ZhUsbEvent();
            e.Hub = (new Guid(g) == UsbHub);
            string s = Marshal.PtrToStringUni(new IntPtr(data.ToInt64() + 24L), (int)((size - 24u) / 2u));
            int end = s.IndexOf('\0');
            e.Link = end >= 0 ? s.Substring(0, end) : s;
            return e;
        }

        // The window's thread calls this too, so it doesn't wait for a Start that hangs inside one of Windows' calls: when that
        // call comes back, Start ends what it has registered
        public void Stop()
        {
            closed = true;
            if (!Monitor.TryEnter(gate, 1000)) return;
            try { End(); } finally { Monitor.Exit(gate); }
        }

        // With gate held. Unregistering waits for a call that is running, so never from OnEvent, nor with sync held.
        void End()
        {
            if (deviceNotify != IntPtr.Zero) CM_Unregister_Notification(deviceNotify);
            if (hubNotify != IntPtr.Zero) CM_Unregister_Notification(hubNotify);
            deviceNotify = hubNotify = IntPtr.Zero;
            lock (registered) registered.Remove(this);
        }

        public void Dispose() { Stop(); }

        // What came and went between two moments (QPC). For after the check: the names are read from the registry.
        public ZhUsbFound Find(long from, long to)
        {
            ZhUsbEvent[] all;
            int over;
            lock (sync) { all = events.ToArray(); over = lost; }
            ZhUsbFound found = Find(all, from, to, NameOf, OnUsb);
            found.Lost = over;
            return found;
        }

        public static ZhUsbFound Find(ZhUsbEvent[] all, long from, long to, Func<string, string> nameOf, Func<string, bool> onUsb)
        {
            ZhUsbFound res = new ZhUsbFound();
            long second = Stopwatch.Frequency;
            if (to <= from) return res;
            res.Seconds = (to - from) / (double)second;
            List<ZhUsbEvent> seen = new List<ZhUsbEvent>();
            Dictionary<string, bool> real = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            foreach (ZhUsbEvent e in all)
            {
                if (e == null || e.Qpc < from || e.Qpc > to || string.IsNullOrEmpty(e.Link)) continue;
                bool ok;
                if (!real.TryGetValue(e.Link, out ok)) { ok = onUsb(e.Link); real[e.Link] = ok; }
                if (!ok) continue;
                // By time; two of the same time stay in the order in which they came
                int at = seen.Count;
                while (at > 0 && seen[at - 1].Qpc > e.Qpc) at--;
                seen.Insert(at, e);
            }

            // A drop-out: the same device leaves and comes back
            string[] kinds = new string[seen.Count];
            Dictionary<string, int> gone = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            List<ZhUsbEvent> left = new List<ZhUsbEvent>();
            for (int i = 0; i < seen.Count; i++)
            {
                ZhUsbEvent e = seen[i];
                int j;
                kinds[i] = e.Arrived ? "in" : "out";
                if (!e.Arrived) gone[e.Link] = i;
                else if (gone.TryGetValue(e.Link, out j)) { kinds[i] = kinds[j] = "drop"; left.Add(seen[j]); gone.Remove(e.Link); }
            }

            // A hub takes its devices with it, and a USB 3 hub is two hubs for Windows: what left within 2 seconds of a hub is
            // the same drop-out
            List<long> hubs = new List<long>();
            foreach (ZhUsbEvent e in left) if (e.Hub) hubs.Add(e.Qpc);
            hubs.Sort();
            List<ZhUsbDrop> drops = new List<ZhUsbDrop>();
            ZhUsbDrop hub = null;
            long before = 0L;
            foreach (long q in hubs)
            {
                if (hub != null && q - before <= 2L * second) continue;
                if (hub == null) { hub = new ZhUsbDrop(); hub.Hub = true; drops.Add(hub); }
                hub.Count++;
                before = q;
            }
            Dictionary<string, ZhUsbDrop> byLink = new Dictionary<string, ZhUsbDrop>(StringComparer.OrdinalIgnoreCase);
            foreach (ZhUsbEvent e in left)
            {
                bool withHub = e.Hub;
                foreach (long q in hubs) if (Math.Abs(e.Qpc - q) <= 2L * second) { withHub = true; break; }
                if (withHub) continue;
                ZhUsbDrop d;
                if (!byLink.TryGetValue(e.Link, out d))
                {
                    d = new ZhUsbDrop();
                    d.Name = nameOf(e.Link) ?? "";
                    byLink[e.Link] = d;
                    drops.Add(d);
                }
                d.Count++;
            }
            res.Drops = drops.ToArray();

            res.Moves = new ZhUsbMove[seen.Count];
            before = 0L;
            for (int i = 0; i < seen.Count; i++)
            {
                ZhUsbMove m = new ZhUsbMove();
                m.Qpc = seen[i].Qpc;
                m.Kind = kinds[i];
                res.Moves[i] = m;
                if (res.Moments > 0 && m.Qpc - before <= second / 4L) continue;
                res.Moments++;
                before = m.Qpc;
            }
            return res;
        }

        // \\?\USB#VID_1234&PID_5678#serial#{class} -> USB\VID_1234&PID_5678\serial
        static string InstanceId(string link)
        {
            if (link == null || !link.StartsWith("\\\\?\\", StringComparison.Ordinal)) return "";
            string[] p = link.Substring(4).Split('#');
            return p.Length < 4 ? "" : p[0] + "\\" + p[1] + "\\" + p[2];
        }

        // What the device calls itself, or else its driver's name for it ("" when neither is known). Also for one that is gone.
        public static string NameOf(string link)
        {
            uint node;
            string id = InstanceId(link);
            // CM_LOCATE_DEVNODE_PHANTOM
            if (id.Length == 0 || CM_Locate_DevNodeW(out node, id, 1u) != 0u) return "";
            // DEVPKEY_Device_BusReportedDeviceDesc, _FriendlyName, _DeviceDesc
            string s = Text(node, Reported, 4u);
            if (s.Length == 0) s = Text(node, Naming, 14u);
            if (s.Length == 0) s = Text(node, Naming, 2u);
            return s;
        }

        static string Text(uint node, string set, uint number)
        {
            PropertyKey k = new PropertyKey();
            k.Set = new Guid(set);
            k.Id = number;
            byte[] b = new byte[1024];
            uint type, size = 1024u;
            // DEVPROP_TYPE_STRING
            if (CM_Get_DevNode_PropertyW(node, ref k, out type, b, ref size, 0u) != 0u || type != 18u || size < 2u) return "";
            return Encoding.Unicode.GetString(b, 0, (int)size & ~1).TrimEnd('\0').Trim();
        }

        // False for a controller that a program made up: above it is a driver without hardware (ROOT\...) instead of a
        // USB controller. True when that isn't known.
        public static bool OnUsb(string link)
        {
            string id = InstanceId(link);
            for (int up = 0; up < 10 && id.Length > 0; up++)
            {
                uint node;
                if (CM_Locate_DevNodeW(out node, id, 1u) != 0u) return true;
                // DEVPKEY_Device_Parent, or DEVPKEY_Device_LastKnownParent for one that is gone
                id = Text(node, Relations, 8u);
                if (id.Length == 0) id = Text(node, Kept, 10u);
                if (id.StartsWith("ROOT\\", StringComparison.OrdinalIgnoreCase)) return false;
                if (!id.StartsWith("USB\\", StringComparison.OrdinalIgnoreCase)) return true;
            }
            return true;
        }
    }
}

// --- 19. GpuAdaptersNative (the graphics adapters with the numbers that Windows' GPU Engine counters name) ---
namespace ZeroHook.GpuAdapters
{
    // One graphics adapter as Windows has it now. Luid: the number Windows gave it, which its GPU Engine counters name
    // too. An adapter gets a new one when the PC or its driver restarts.
    public sealed class ZhGpuAdapter
    {
        public long Luid;
        public uint VendorId;
        public uint DeviceId;
        public string Name = "";
    }

    // The graphics adapters of this PC with their numbers, in under a millisecond. Read-only.
    public static class ZhGpuAdapters
    {
        [StructLayout(LayoutKind.Sequential)]
        struct EnumArg
        {
            public uint Count;
            public IntPtr Adapters;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct QueryArg
        {
            public uint Adapter;
            public uint Type;
            public IntPtr Data;
            public uint Size;
        }

        [DllImport("gdi32.dll")]
        static extern int D3DKMTEnumAdapters2(ref EnumArg arg);
        [DllImport("gdi32.dll")]
        static extern int D3DKMTQueryAdapterInfo(ref QueryArg arg);
        [DllImport("gdi32.dll")]
        static extern int D3DKMTCloseAdapter(ref uint adapter);

        // D3DKMT_ADAPTERINFO, five numbers of 4 bytes: a handle, the LUID's lower and upper half, the outputs, a flag
        const int InfoSize = 20;
        // Four texts of 260 characters each, the adapter's name first
        const uint NamesQuery = 8u;
        const int NamesSize = 2080;
        // Seven numbers of 4 bytes: which of a linked pair (0: the first), then the vendor and the device
        const uint IdsQuery = 31u;
        const int IdsSize = 28;

        public static ZhGpuAdapter[] Read()
        {
            var list = new List<ZhGpuAdapter>();
            var arg = new EnumArg();
            // Without a buffer it only says how many there are
            if (D3DKMTEnumAdapters2(ref arg) != 0 || arg.Count == 0u) return list.ToArray();
            uint room = Math.Min(arg.Count + 4u, 128u);
            IntPtr infos = IntPtr.Zero, data = IntPtr.Zero;
            var open = new uint[0];
            try
            {
                infos = Marshal.AllocHGlobal(InfoSize * (int)room);
                data = Marshal.AllocHGlobal(NamesSize);
                arg.Count = room;
                arg.Adapters = infos;
                if (D3DKMTEnumAdapters2(ref arg) != 0) return list.ToArray();
                // Windows opened every one of them: noted first, so that all get closed again whatever happens
                open = new uint[(int)Math.Min(arg.Count, room)];
                for (int i = 0; i < open.Length; i++) open[i] = (uint)Marshal.ReadInt32(infos, InfoSize * i);
                for (int i = 0; i < open.Length; i++)
                {
                    var a = new ZhGpuAdapter();
                    a.Luid = ((long)Marshal.ReadInt32(infos, InfoSize * i + 8) << 32) | (uint)Marshal.ReadInt32(infos, InfoSize * i + 4);
                    if (Ask(open[i], IdsQuery, data, IdsSize))
                    {
                        a.VendorId = (uint)Marshal.ReadInt32(data, 4);
                        a.DeviceId = (uint)Marshal.ReadInt32(data, 8);
                    }
                    if (Ask(open[i], NamesQuery, data, NamesSize))
                    {
                        string name = Marshal.PtrToStringUni(data, 260);
                        int end = name.IndexOf('\0');
                        a.Name = (end < 0 ? name : name.Substring(0, end)).Trim();
                    }
                    list.Add(a);
                }
            }
            finally
            {
                for (int i = 0; i < open.Length; i++) D3DKMTCloseAdapter(ref open[i]);
                if (data != IntPtr.Zero) Marshal.FreeHGlobal(data);
                if (infos != IntPtr.Zero) Marshal.FreeHGlobal(infos);
            }
            return list.ToArray();
        }

        static bool Ask(uint adapter, uint type, IntPtr data, int size)
        {
            for (int i = 0; i < size; i += 4) Marshal.WriteInt32(data, i, 0);
            var q = new QueryArg();
            q.Adapter = adapter;
            q.Type = type;
            q.Data = data;
            q.Size = (uint)size;
            return D3DKMTQueryAdapterInfo(ref q) == 0;
        }
    }
}

// --- 14. HealthFactsNative (what PC Health Check asks Windows about drives, memory, pointer and virus protection) ---
namespace ZeroHook
{
    // A drive letter, and the disk that it is on
    public sealed class HealthVolumeInfo
    {
        public string Letter = "";       // "C"
        public string FileSystem = "";   // "NTFS"
        public long TotalBytes;
        public long FreeBytes;
        public int BusType = -1;         // STORAGE_BUS_TYPE: 3 ATA, 7 USB, 8 RAID, 11 SATA, 16 Storage Spaces, 17 NVMe; -1 not known
        public int SeekPenalty = -1;     // 1 it has to move a head (a hard disk), 0 it doesn't (an SSD), -1 not known
        public int Trim = -1;            // 1 it takes TRIM, 0 it doesn't, -1 not known
        public bool Removable;
        public bool IsSystem;            // Windows is on it
        public bool BypassAsked;         // the file system answered the question about BypassIO (only NTFS on NVMe, Windows 11)
        public uint BypassStatus;        // 0 it works, otherwise an NTSTATUS
        public string BypassDriver = ""; // the driver that says no
    }

    public sealed class HealthMemoryInfo
    {
        public bool Ok;
        public double CommitMb, CommitLimitMb, CommitPeakMb, PhysicalMb, PagedMb, NonpagedMb;
    }

    public sealed class HealthFacts
    {
        public HealthVolumeInfo[] Volumes = new HealthVolumeInfo[0];
        public HealthMemoryInfo Memory = new HealthMemoryInfo();
        public int MouseSpeed;           // 1 to 20, Windows' default is 10; 0 not known
        public int AntivirusHealth = -1; // 0 good, 1 nobody watches it, 2 poor, 3 paused, -1 not known, -2 Security Center doesn't run
    }

    // What PC Health Check asks Windows itself: the drives, the memory, the pointer's speed and the virus protection.
    // Read-only, a few milliseconds, and it never throws: what can't be read stays "not known".
    public static class HealthFactsNative
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern IntPtr CreateFileW(string name, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool DeviceIoControl(IntPtr handle, uint code, byte[] input, int inputSize, byte[] output, int outputSize, out int got, IntPtr overlapped);
        [DllImport("kernel32.dll")]
        static extern bool CloseHandle(IntPtr handle);
        [DllImport("psapi.dll", SetLastError = true)]
        static extern bool GetPerformanceInfo(byte[] info, int size);
        [DllImport("user32.dll", SetLastError = true)]
        static extern bool SystemParametersInfoW(uint action, uint param, out int value, uint winIni);
        [DllImport("wscapi.dll")]
        static extern int WscGetSecurityProviderHealth(uint providers, out int health);

        public static HealthFacts Read()
        {
            HealthFacts facts = new HealthFacts();
            try { facts.Volumes = ReadVolumes(); } catch { }
            try { facts.Memory = ReadMemory(); } catch { }
            try
            {
                int speed; // SPI_GETMOUSESPEED
                if (SystemParametersInfoW(0x70, 0, out speed, 0) && speed >= 1 && speed <= 20) facts.MouseSpeed = speed;
            }
            catch { }
            try
            {
                int health; // of every antivirus together (WSC_SECURITY_PROVIDER_ANTIVIRUS); S_FALSE without the service
                int hr = WscGetSecurityProviderHealth(4, out health);
                if (hr == 0) facts.AntivirusHealth = health;
                else if (hr == 1) facts.AntivirusHealth = -2;
            }
            catch { }
            return facts;
        }

        static HealthVolumeInfo[] ReadVolumes()
        {
            List<HealthVolumeInfo> list = new List<HealthVolumeInfo>();
            string windows = Environment.SystemDirectory.Substring(0, 1).ToUpperInvariant();
            bool windows11 = Environment.OSVersion.Version.Build >= 22000;
            foreach (DriveInfo drive in DriveInfo.GetDrives())
            {
                try
                {
                    if (drive.DriveType != DriveType.Fixed) continue;
                    HealthVolumeInfo v = new HealthVolumeInfo();
                    v.Letter = drive.Name.Substring(0, 1).ToUpperInvariant();
                    v.IsSystem = v.Letter == windows;
                    // First what the disk is, which doesn't wake it up. The cards say nothing about USB drives (bus 7), and one
                    // that sleeps would have to start up for the rest.
                    ReadDisk(v);
                    if (!v.IsSystem && (v.BusType == 7 || v.Removable)) continue;
                    if (!drive.IsReady) continue;
                    v.FileSystem = drive.DriveFormat;
                    v.TotalBytes = drive.TotalSize;
                    v.FreeBytes = drive.TotalFreeSpace;
                    if (windows11 && v.BusType == 17 && string.Equals(v.FileSystem, "NTFS", StringComparison.OrdinalIgnoreCase)) ReadBypass(v);
                    list.Add(v);
                }
                catch { }
            }
            return list.ToArray();
        }

        static void ReadDisk(HealthVolumeInfo v)
        {
            // Without the right to read or write: that is enough to ask for the disk's properties
            IntPtr h = CreateFileW("\\\\.\\" + v.Letter + ":", 0, 7, IntPtr.Zero, 3, 0, IntPtr.Zero);
            if (h == new IntPtr(-1)) return;
            try
            {
                byte[] about = Ask(h, 0, 1024, 32); // StorageDeviceProperty: RemovableMedia at 10, BusType at 28
                if (about != null) { v.Removable = about[10] != 0; v.BusType = BitConverter.ToInt32(about, 28); }
                if (!v.IsSystem && (v.BusType == 7 || v.Removable)) return;   // left out by ReadVolumes: the rest can wake a drive up
                byte[] seek = Ask(h, 7, 64, 9);     // StorageDeviceSeekPenaltyProperty
                if (seek != null) v.SeekPenalty = seek[8] != 0 ? 1 : 0;
                byte[] trim = Ask(h, 8, 64, 9);     // StorageDeviceTrimProperty
                if (trim != null) v.Trim = trim[8] != 0 ? 1 : 0;
            }
            finally { CloseHandle(h); }
        }

        // IOCTL_STORAGE_QUERY_PROPERTY, null without an answer of that size
        static byte[] Ask(IntPtr h, int property, int size, int atLeast)
        {
            byte[] query = new byte[12];
            BitConverter.GetBytes(property).CopyTo(query, 0);
            byte[] answer = new byte[size];
            int got;
            return DeviceIoControl(h, 0x002D1400, query, query.Length, answer, size, out got, IntPtr.Zero) && got >= atLeast ? answer : null;
        }

        static void ReadBypass(HealthVolumeInfo v)
        {
            // The drive's root, only its attributes, unbuffered (otherwise NTFS itself says no)
            IntPtr h = CreateFileW(v.Letter + ":\\", 0x80, 7, IntPtr.Zero, 3, 0x22000000, IntPtr.Zero);
            if (h == new IntPtr(-1)) return;
            try
            {
                byte[] question = new byte[24];
                question[0] = 3; // FS_BPIO_OP_QUERY: only asks
                byte[] answer = new byte[352];
                int got;
                if (!DeviceIoControl(h, 0x00090448, question, question.Length, answer, answer.Length, out got, IntPtr.Zero) || got < 28) return;
                v.BypassAsked = true;
                v.BypassStatus = BitConverter.ToUInt32(answer, 24);
                v.BypassDriver = NameAt(answer, 28, 32);
            }
            finally { CloseHandle(h); }
        }

        // The number of characters, then the characters: not always with a zero at the end
        static string NameAt(byte[] buffer, int at, int most)
        {
            int length = Math.Min((int)BitConverter.ToUInt16(buffer, at), most);
            string name = System.Text.Encoding.Unicode.GetString(buffer, at + 2, length * 2);
            int end = name.IndexOf('\0');
            return (end >= 0 ? name.Substring(0, end) : name).Trim();
        }

        static HealthMemoryInfo ReadMemory()
        {
            HealthMemoryInfo m = new HealthMemoryInfo();
            byte[] info = new byte[104]; // PERFORMANCE_INFORMATION, 64-bit: ten sizes from 8 on, in pages, the last one is a page's
            if (IntPtr.Size != 8 || !GetPerformanceInfo(info, info.Length)) return m;
            double page = BitConverter.ToInt64(info, 80) / 1048576.0;
            m.CommitMb = BitConverter.ToInt64(info, 8) * page;
            m.CommitLimitMb = BitConverter.ToInt64(info, 16) * page;
            m.CommitPeakMb = BitConverter.ToInt64(info, 24) * page;
            m.PhysicalMb = BitConverter.ToInt64(info, 32) * page;
            m.PagedMb = BitConverter.ToInt64(info, 64) * page;
            m.NonpagedMb = BitConverter.ToInt64(info, 72) * page;
            m.Ok = m.CommitLimitMb > 0 && m.PhysicalMb > 0;
            return m;
        }
    }
}

// --- 15. DisplaySignalNative (what each monitor gets: HDR, color format, overlay planes; and programs that look stuck) ---
namespace ZeroHook
{
    // What Windows sends to one monitor that is switched on
    public sealed class DisplaySignalInfo
    {
        public string DeviceName = "";  // \\.\DISPLAYn, as in DisplayModeInfo
        public int Mode = -1;           // 0 SDR, 1 SDR with Windows' automatic color management, 2 HDR, -1 not known
        public bool HdrSupported;       // Windows offers HDR for it (only known from Windows 11 24H2 on)
        public int Encoding = -1;       // 0 RGB, 1 YCbCr 4:4:4, 2 YCbCr 4:2:2, 3 YCbCr 4:2:0, 4 intensity, -1 not known
        public int Bits;                // bits per color, 0 not known
        public int Planes = -1;         // overlay planes that a game could use here (Windows' own one counts), -1 not known
        public bool Indirect;           // not on a graphics card: a virtual screen, or a monitor on a USB adapter
    }

    // A program with a thread at a very high priority that has kept a CPU core busy for most of its life
    public sealed class BusyThreadInfo
    {
        public string Program = "";
        public int Priority;
        public int Percent;             // of one core, on average since the thread started
        public int Minutes;             // how long the thread has been there
    }

    // HDR, color format, bits per color and overlay planes of each monitor, and threads that look stuck. Read-only.
    public static class DisplaySignalNative
    {
        [StructLayout(LayoutKind.Sequential)] struct LUID { public uint Low; public int High; }
        [StructLayout(LayoutKind.Sequential)] struct SOURCE { public LUID Adapter; public uint Id, ModeIdx, Status; }
        [StructLayout(LayoutKind.Sequential)]
        struct TARGET { public LUID Adapter; public uint Id, ModeIdx, Technology, Rotation, Scaling, HzNum, HzDen, ScanLine; public int Available; public uint Status; }
        [StructLayout(LayoutKind.Sequential)] struct PATH { public SOURCE Source; public TARGET Target; public uint Flags; } // 72 bytes
        [StructLayout(LayoutKind.Sequential)] struct MODE { public uint Type, Id; public LUID Adapter; public ulong U0, U1, U2, U3, U4, U5; } // 64 bytes
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct SOURCE_NAME { public uint Type, Size; public LUID Adapter; public uint Id; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Gdi; } // 84 bytes
        // DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO (type 9, 32 bytes: without ActiveMode) and ..._INFO_2 (type 15, 36 bytes)
        [StructLayout(LayoutKind.Sequential)] struct COLOR_INFO { public uint Type, Size; public LUID Adapter; public uint Id, Flags, Encoding, Bits, ActiveMode; }

        [DllImport("user32.dll")] static extern int GetDisplayConfigBufferSizes(uint flags, out uint paths, out uint modes);
        [DllImport("user32.dll")] static extern int QueryDisplayConfig(uint flags, ref uint pathCount, [Out] PATH[] paths, ref uint modeCount, [Out] MODE[] modes, IntPtr topology);
        [DllImport("user32.dll")] static extern int DisplayConfigGetDeviceInfo(ref SOURCE_NAME packet);
        [DllImport("user32.dll")] static extern int DisplayConfigGetDeviceInfo(ref COLOR_INFO packet);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct OPEN_ADAPTER { [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName; public uint Adapter; public LUID Luid; public uint Source; } // 80 bytes
        [StructLayout(LayoutKind.Sequential)] struct ADAPTER_QUESTION { public uint Adapter, Type; public IntPtr Answer; public uint Size; } // 24 bytes
        [StructLayout(LayoutKind.Sequential)] struct OVERLAY_CAPS { public uint Adapter, Source, MaxPlanes, MaxRgb, MaxYuv, Caps; public float Stretch, Shrink; } // 32 bytes
        [StructLayout(LayoutKind.Sequential)] struct CLOSE_ADAPTER { public uint Adapter; }
        [DllImport("gdi32.dll")] static extern int D3DKMTOpenAdapterFromGdiDisplayName(ref OPEN_ADAPTER arg);
        [DllImport("gdi32.dll")] static extern int D3DKMTQueryAdapterInfo(ref ADAPTER_QUESTION arg);
        [DllImport("gdi32.dll")] static extern int D3DKMTGetMultiPlaneOverlayCaps(ref OVERLAY_CAPS arg);
        [DllImport("gdi32.dll")] static extern int D3DKMTCloseAdapter(ref CLOSE_ADAPTER arg);

        // One entry for each monitor that is switched on (two with the same name for a duplicated picture)
        public static DisplaySignalInfo[] GetSignals()
        {
            var list = new List<DisplaySignalInfo>();
            PATH[] paths = null;
            uint pathCount = 0, modeCount = 0;
            for (int attempt = 0; attempt < 3; attempt++)
            {
                if (GetDisplayConfigBufferSizes(2, out pathCount, out modeCount) != 0 || pathCount == 0) return list.ToArray(); // QDC_ONLY_ACTIVE_PATHS
                paths = new PATH[pathCount];
                int rc = QueryDisplayConfig(2, ref pathCount, paths, ref modeCount, new MODE[modeCount], IntPtr.Zero);
                if (rc == 0) break;
                paths = null;
                if (rc != 122) return list.ToArray(); // 122: a monitor came or went between the two calls
            }
            if (paths == null) return list.ToArray();
            for (int i = 0; i < pathCount; i++)
            {
                var name = new SOURCE_NAME();
                name.Type = 1; name.Size = (uint)Marshal.SizeOf(typeof(SOURCE_NAME));
                name.Adapter = paths[i].Source.Adapter; name.Id = paths[i].Source.Id;
                if (DisplayConfigGetDeviceInfo(ref name) != 0 || string.IsNullOrEmpty(name.Gdi)) continue;
                var info = new DisplaySignalInfo();
                info.DeviceName = name.Gdi;
                COLOR_INFO c;
                if (AskColor(15, 36, paths[i].Target, out c) || AskColor(9, 32, paths[i].Target, out c))
                    ReadColor(info, c.Type, c.Flags, c.Encoding, c.Bits, c.ActiveMode);
                try { AskAdapter(info); } catch (EntryPointNotFoundException) { }
                list.Add(info);
            }
            return list.ToArray();
        }

        // What the answer means. Type 15 is the question of Windows 11 24H2 and newer, 9 the one of older versions.
        public static void ReadColor(DisplaySignalInfo info, uint type, uint flags, uint encoding, uint bits, uint activeMode)
        {
            if (type == 15)
            {
                info.HdrSupported = (flags & 0x10) != 0;
                info.Mode = activeMode <= 2 ? (int)activeMode : -1;
            }
            else
            {
                // Bit 2 stands for automatic color management. The bit for "supported" can mean that too, so it doesn't promise HDR.
                info.Mode = (flags & 2) == 0 ? 0 : (flags & 4) != 0 ? 1 : 2;
            }
            info.Encoding = encoding <= 4 ? (int)encoding : -1;
            info.Bits = bits >= 5 && bits <= 16 ? (int)bits : 0;
        }

        static bool AskColor(uint type, uint size, TARGET target, out COLOR_INFO c)
        {
            c = new COLOR_INFO();
            c.Type = type; c.Size = size; c.Adapter = target.Adapter; c.Id = target.Id;
            return DisplayConfigGetDeviceInfo(ref c) == 0;
        }

        // From the graphics kernel: what kind of adapter the monitor is on, and how many overlay planes there are right now
        static void AskAdapter(DisplaySignalInfo info)
        {
            var open = new OPEN_ADAPTER();
            open.DeviceName = info.DeviceName;
            if (D3DKMTOpenAdapterFromGdiDisplayName(ref open) != 0) return;
            IntPtr answer = Marshal.AllocHGlobal(4);
            try
            {
                Marshal.WriteInt32(answer, 0);
                var ask = new ADAPTER_QUESTION();
                ask.Adapter = open.Adapter; ask.Type = 15; ask.Answer = answer; ask.Size = 4; // KMTQAITYPE_ADAPTERTYPE
                if (D3DKMTQueryAdapterInfo(ref ask) == 0) info.Indirect = (Marshal.ReadInt32(answer) & 0x40) != 0; // IndirectDisplayDevice
                var caps = new OVERLAY_CAPS();
                caps.Adapter = open.Adapter; caps.Source = open.Source;
                if (D3DKMTGetMultiPlaneOverlayCaps(ref caps) == 0) info.Planes = CountPlanes(caps.MaxPlanes, caps.MaxRgb);
            }
            finally
            {
                Marshal.FreeHGlobal(answer);
                var close = new CLOSE_ADAPTER();
                close.Adapter = open.Adapter;
                D3DKMTCloseAdapter(ref close);
            }
        }

        // A game's picture is RGB, and a driver can have planes that only take video. 0 RGB planes: the driver doesn't say.
        public static int CountPlanes(uint all, uint rgb) { return all > 16 ? -1 : (int)(rgb > 0 && rgb < all ? rgb : all); }

        static readonly HashSet<string> WindowsOwn = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "Idle", "System", "Registry", "Memory Compression", "Secure System", "smss", "csrss", "wininit", "winlogon", "services",
            "lsass", "dwm", "audiodg", "fontdrvhost", "vmmem", "vmmemWSL", "MsMpEng", "MpDefenderCoreService" };

        // One look, no waiting: a thread's CPU time against its age. The BASE priority counts (Windows lifts the current one of
        // normal threads for a moment). Threads that can't be read are skipped, and so are Windows' own programs.
        public static BusyThreadInfo[] FindBusyThreads() { return FindBusyThreads(15, 10, 50); }
        public static BusyThreadInfo[] FindBusyThreads(int minPriority, int minMinutes, int minPercent)
        {
            var list = new List<BusyThreadInfo>();
            DateTime now = DateTime.UtcNow;
            int self;
            using (var me = Process.GetCurrentProcess()) self = me.Id;
            foreach (Process p in Process.GetProcesses())
            {
                try
                {
                    if (p.Id <= 4 || p.Id == self || WindowsOwn.Contains(p.ProcessName)) continue;
                    BusyThreadInfo worst = null;
                    foreach (ProcessThread t in p.Threads)
                    {
                        try
                        {
                            if (t.BasePriority < minPriority) continue;
                            double age = (now - t.StartTime.ToUniversalTime()).TotalMilliseconds;
                            if (age <= 0 || age < minMinutes * 60000.0) continue;
                            double percent = 100.0 * t.TotalProcessorTime.TotalMilliseconds / age;
                            if (percent < minPercent || (worst != null && percent <= worst.Percent)) continue;
                            worst = new BusyThreadInfo();
                            worst.Program = p.ProcessName; worst.Priority = t.BasePriority;
                            worst.Percent = (int)Math.Min(100, Math.Round(percent)); worst.Minutes = (int)(age / 60000);
                        }
                        catch { }
                    }
                    if (worst != null) list.Add(worst);
                }
                catch { }
                finally { p.Dispose(); }
            }
            list.Sort(delegate(BusyThreadInfo a, BusyThreadInfo b) { return b.Percent.CompareTo(a.Percent); });
            return list.ToArray();
        }
    }
}

// --- 21. ReadinessNative (what anti-cheats look at, the network link, and what old programs left behind) ---
namespace ZeroHook
{
    using System.Net;
    using System.Net.NetworkInformation;
    using System.Text.RegularExpressions;

    // What PC Health Check shows about anti-cheats, the PC's network link and what old programs left behind. It holds no name of
    // a network, an adapter or a person, no address and no path, so all of it can be shown and copied.
    public sealed class ReadinessFacts
    {
        public int Firmware;            // how Windows was started: 0 not known, 1 old BIOS mode, 2 UEFI
        public bool? SecureBoot;        // null: not known
        public int Tpm = -1;            // -1 not known, 0 none seen (also when it is off in the BIOS), 12 = 1.2, 20 = 2.0
        public ReadinessLink Link;      // null: not online through a cable or Wi-Fi adapter
        public ReadinessOldDriver[] OldDrivers = new ReadinessOldDriver[0];
        public ReadinessPriority[] Priorities = new ReadinessPriority[0];
        public string[] DeadDebuggers = new string[0];   // programs that Windows can't start: the one in their place is gone
    }

    // The adapter that the PC is online with
    public sealed class ReadinessLink
    {
        public string Kind = "";        // Cable or Wi-Fi
        public double Mbps;
        public int MaxMbps;             // the most its driver offers, 0 when it doesn't say (Wi-Fi)
        public bool Fixed;              // somebody set it to this speed
        public int Channel;             // Wi-Fi only, 0 when not known
        public int Rssi;                // Wi-Fi only: the signal in dBm, 0 when not known
    }

    public sealed class ReadinessOldDriver
    {
        public string Program = "";     // the program it came with, "" when not known
        public bool FileThere;
    }

    // PerfOptions of one program, -1 for a value that isn't there
    public sealed class ReadinessPriority
    {
        public string Exe = "";
        public int Cpu = -1;
        public int Io = -1;
        public int Page = -1;
    }

    // Read-only
    public static class ReadinessNative
    {
        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool GetFirmwareType(out uint type);
        [DllImport("tbs.dll")]
        static extern uint Tbsi_GetDeviceInfo(uint size, [Out] uint[] info);
        [DllImport("wlanapi.dll")]
        static extern uint WlanOpenHandle(uint version, IntPtr reserved, out uint negotiated, out IntPtr handle);
        [DllImport("wlanapi.dll")]
        static extern uint WlanCloseHandle(IntPtr handle, IntPtr reserved);
        [DllImport("wlanapi.dll")]
        static extern uint WlanQueryInterface(IntPtr handle, ref Guid adapter, int opCode, IntPtr reserved, out uint size, out IntPtr data, IntPtr valueType);
        [DllImport("wlanapi.dll")]
        static extern void WlanFreeMemory(IntPtr memory);

        // Everything at once, for the health check's background step. A part that can't be read stays "not known".
        public static object ReadFacts()
        {
            ReadinessFacts f = new ReadinessFacts();
            Try(delegate { uint t; if (GetFirmwareType(out t) && (t == 1 || t == 2)) f.Firmware = (int)t; });
            Try(delegate { f.Tpm = TpmVersion(); });
            Try(delegate
            {
                using (RegistryKey machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                {
                    Try(delegate
                    {
                        using (RegistryKey k = machine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\SecureBoot\State"))
                        {
                            int on = k == null ? -1 : Number(k, "UEFISecureBootEnabled");
                            if (on >= 0) f.SecureBoot = on != 0;
                        }
                    });
                    Try(delegate { using (RegistryKey k = machine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services")) f.OldDrivers = FindOldDrivers(k); });
                    Try(delegate { using (RegistryKey k = machine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options")) ReadProgramOptions(k, f); });
                    Try(delegate { using (RegistryKey k = machine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e972-e325-11ce-bfc1-08002be10318}")) f.Link = ReadLink(k); });
                }
            });
            return f;
        }

        static void Try(Action part)
        {
            try { part(); } catch (Exception) { }
        }

        // A number from the registry, also one that is stored as text (drivers do that), -1 when there is none
        static int Number(RegistryKey k, string name)
        {
            object v = k.GetValue(name);
            int n;
            if (v is int) return (int)v;
            return v is string && int.TryParse((string)v, NumberStyles.None, CultureInfo.InvariantCulture, out n) ? n : -1;
        }

        static int TpmVersion()
        {
            uint[] info = new uint[4];                              // TPM_DEVICE_INFO: the version is the second number
            uint rc = Tbsi_GetDeviceInfo(16, info);
            if (rc == 0) return info[1] == 2 ? 20 : info[1] == 1 ? 12 : -1;
            return rc == 0x8028400F ? 0 : -1;                       // TBS_E_TPM_NOT_FOUND
        }

        // A full path on one of the PC's own drives, and no file there. False when that can't be told for sure.
        static bool IsGone(string file)
        {
            if (!Regex.IsMatch(file, @"^[A-Za-z]:\\")) return false;
            try
            {
                DriveInfo drive = new DriveInfo(file.Substring(0, 1));
                if (drive.DriveType != DriveType.Fixed || !drive.IsReady) return false;
                File.GetAttributes(file);
                return false;
            }
            catch (FileNotFoundException) { return true; }
            catch (DirectoryNotFoundException) { return true; }
            catch (Exception) { return false; }
        }

        // WinRing0, a driver that sensor and RGB programs bring along, under each name they give it. Some call it "R0" and
        // their own name: that alone says little, so there the file has to say who made it.
        public static ReadinessOldDriver[] FindOldDrivers(RegistryKey services)
        {
            List<ReadinessOldDriver> found = new List<ReadinessOldDriver>();
            foreach (string name in services.GetSubKeyNames())
            {
                try
                {
                    using (RegistryKey k = services.OpenSubKey(name))
                    {
                        if (k == null || Number(k, "Type") != 1) continue;      // 1: a driver of the Windows kernel
                        string path = k.GetValue("ImagePath") as string ?? "";
                        string both = name + "|" + path;
                        bool sure = Regex.IsMatch(both, "winring0|lhwm-wrapper", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
                        if (!sure && !Regex.IsMatch(both, @"(^|\\)R0[A-Z]", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)) continue;
                        string file = DriverFile(name, path);
                        bool gone = IsGone(file);
                        if (!sure && (gone || (FileVersionInfo.GetVersionInfo(file).CompanyName ?? "").IndexOf("OpenLibSys", StringComparison.OrdinalIgnoreCase) < 0)) continue;
                        ReadinessOldDriver d = new ReadinessOldDriver();
                        d.FileThere = !gone;
                        string low = both.Replace(" ", "").ToLowerInvariant();
                        if (low.Contains("openrgb")) d.Program = "OpenRGB";
                        else if (low.Contains("sk_winring0") || low.Contains("specialk")) d.Program = "Special K";
                        else if (low.Contains("fancontrol")) d.Program = "FanControl";
                        else if (low.Contains("librehardwaremonitor")) d.Program = "Libre Hardware Monitor";
                        found.Add(d);
                    }
                }
                catch (Exception) { }
            }
            return found.ToArray();
        }

        // A driver's file, from the ways to write it that Windows knows
        static string DriverFile(string service, string path)
        {
            string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            string p = path.Trim().Trim('"');
            if (p.StartsWith(@"\??\", StringComparison.Ordinal)) p = p.Substring(4);
            if (p.Length == 0) return Path.Combine(windows, @"System32\drivers\" + service + ".sys");
            if (p.StartsWith(@"\SystemRoot\", StringComparison.OrdinalIgnoreCase)) return Path.Combine(windows, p.Substring(12));
            return p.StartsWith(@"System32\", StringComparison.OrdinalIgnoreCase) ? Path.Combine(windows, p) : p;
        }

        // What Windows is told to do with single programs when they start: a priority (PerfOptions), or another program that
        // takes their place (Debugger). That one counts only when its file is gone: many are there on purpose.
        public static void ReadProgramOptions(RegistryKey options, ReadinessFacts f)
        {
            List<ReadinessPriority> priorities = new List<ReadinessPriority>();
            List<string> dead = new List<string>();
            foreach (string name in options.GetSubKeyNames())
            {
                if (!name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) continue;
                try
                {
                    using (RegistryKey k = options.OpenSubKey(name))
                    {
                        if (k == null) continue;
                        string command = k.GetValue("Debugger") as string;
                        if (command != null && k.GetValueKind("Debugger") == RegistryValueKind.String && IsGone(ProgramIn(command))) dead.Add(name);   // Windows uses no other type
                        using (RegistryKey perf = k.OpenSubKey("PerfOptions"))
                        {
                            if (perf == null) continue;
                            ReadinessPriority p = new ReadinessPriority();
                            p.Exe = name;
                            p.Cpu = perf.GetValue("CpuPriorityClass") as int? ?? -1;
                            p.Io = perf.GetValue("IoPriority") as int? ?? -1;
                            p.Page = perf.GetValue("PagePriority") as int? ?? -1;
                            priorities.Add(p);
                        }
                    }
                }
                catch (Exception) { }
            }
            f.Priorities = priorities.ToArray();
            f.DeadDebuggers = dead.ToArray();
        }

        // The program that a command starts, as a full path. "" when it can't be told for sure: a name without a folder, a
        // variable that Windows doesn't know, a path on the network.
        public static string ProgramIn(string command)
        {
            string c = Environment.ExpandEnvironmentVariables(command ?? "").Trim();
            Match m = Regex.Match(c, @"^(?:""([A-Za-z]:\\[^""]+\.(?:exe|com|bat|cmd))""|([A-Za-z]:\\[^""]+?\.(?:exe|com|bat|cmd))(?=\s|\z))", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            return m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value;
        }

        // The adapters that are up and lead out of the PC's own network
        static ReadinessLink ReadLink(RegistryKey adapters)
        {
            List<string> ids = new List<string>();
            List<long> speeds = new List<long>();
            foreach (NetworkInterface n in NetworkInterface.GetAllNetworkInterfaces())
            {
                try
                {
                    if (n.OperationalStatus != OperationalStatus.Up) continue;
                    bool leadsOut = false;
                    foreach (GatewayIPAddressInformation g in n.GetIPProperties().GatewayAddresses)
                        if (g.Address != null && !g.Address.Equals(IPAddress.Any) && !g.Address.Equals(IPAddress.IPv6Any)) leadsOut = true;
                    if (leadsOut) { ids.Add(n.Id); speeds.Add(n.Speed); }
                }
                catch (Exception) { }
            }
            string id;
            ReadinessLink link = FindLink(adapters, ids.ToArray(), speeds.ToArray(), out id);
            if (link != null && link.Kind == "Wi-Fi") Try(delegate { ReadWifi(new Guid(id), link); });
            return link;
        }

        // The cable or Wi-Fi adapter among these, the cable first. By the driver's own key, because VPNs, virtual switches and
        // Bluetooth call themselves network adapters too. A phone or a mobile modem on USB even says that it is a cable: those
        // are known by their driver. ids and speeds (bits per second): the adapters to choose from.
        public static ReadinessLink FindLink(RegistryKey adapters, string[] ids, long[] speeds, out string id)
        {
            ReadinessLink best = null;
            id = "";
            foreach (string name in adapters.GetSubKeyNames())
            {
                if (!Regex.IsMatch(name, @"^\d{4}\z")) continue;
                try
                {
                    using (RegistryKey k = adapters.OpenSubKey(name))
                    {
                        if (k == null) continue;
                        int about = Number(k, "Characteristics"), type = Number(k, "*IfType"), medium = Number(k, "*PhysicalMediaType");
                        bool cable = type == 6 && medium == 14;             // Ethernet, 802.3
                        bool wifi = type == 71 && medium == 9;              // 802.11
                        if (about < 0 || (about & 4) == 0 || !(cable || wifi)) continue;    // 4: a real adapter
                        if (best != null && !(cable && best.Kind != "Cable")) continue;
                        string its = k.GetValue("NetCfgInstanceId") as string ?? "";
                        int at = Array.FindIndex(ids, delegate(string s) { return string.Equals(s, its, StringComparison.OrdinalIgnoreCase); });
                        if (at < 0 || speeds[at] <= 0) continue;
                        using (RegistryKey ndi = k.OpenSubKey("Ndi"))
                            if (ndi != null && Regex.IsMatch(ndi.GetValue("Service") as string ?? "", "rndis|netaapl", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)) continue;
                        ReadinessLink link = new ReadinessLink();
                        link.Kind = cable ? "Cable" : "Wi-Fi";
                        link.Mbps = speeds[at] / 1e6;
                        int set = SpeedOf(Number(k, "*SpeedDuplex"));
                        link.Fixed = set > 0 && set <= link.Mbps;
                        using (RegistryKey can = k.OpenSubKey(@"Ndi\Params\*SpeedDuplex\enum"))
                        {
                            int code;
                            if (can != null)
                                foreach (string v in can.GetValueNames())
                                    if (int.TryParse(v, NumberStyles.None, CultureInfo.InvariantCulture, out code)) link.MaxMbps = Math.Max(link.MaxMbps, SpeedOf(code));
                        }
                        best = link;
                        id = its;
                    }
                }
                catch (Exception) { }
            }
            return best;
        }

        // The numbers of the setting "Speed & Duplex" in Mbps: 0 is automatic, 1 to 10 have a meaning each, larger ones are Mbps
        public static int SpeedOf(int code)
        {
            int[] known = { 0, 10, 10, 100, 100, 1000, 1000, 10000, 20000, 40000, 100000 };
            return code >= 1000 ? code : code >= 0 && code < known.Length ? known[code] : 0;
        }

        // Only the channel (8) and the signal (0x10000102). Never the current connection: since Windows 11 24H2 that needs
        // access to the PC's location, Windows may ask the user for it, and it holds the network's name and address.
        static void ReadWifi(Guid adapter, ReadinessLink link)
        {
            uint version;
            IntPtr handle;
            if (WlanOpenHandle(2, IntPtr.Zero, out version, out handle) != 0) return;
            try
            {
                int n = WifiNumber(handle, adapter, 8);
                if (n > 0 && n < 256) link.Channel = n;
                n = WifiNumber(handle, adapter, 0x10000102);
                if (n < 0 && n >= -110) link.Rssi = n;
            }
            finally { WlanCloseHandle(handle, IntPtr.Zero); }
        }

        static int WifiNumber(IntPtr handle, Guid adapter, int opCode)
        {
            uint size;
            IntPtr data;
            if (WlanQueryInterface(handle, ref adapter, opCode, IntPtr.Zero, out size, out data, IntPtr.Zero) != 0 || data == IntPtr.Zero) return 0;
            try { return size >= 4 ? Marshal.ReadInt32(data) : 0; }
            finally { WlanFreeMemory(data); }
        }
    }
}

// --- 17. AccessKeysNative (the keyboard shortcuts of Sticky, Toggle and Filter Keys) ---
namespace ZeroHook
{
    // The keyboard shortcuts of Sticky, Toggle and Filter Keys: read, and only the shortcut's bit set
    public static class AccessKeysNative
    {
        [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool AccessParametersInfo(uint action, uint param, [In, Out] uint[] values, uint winIni);

        // Which: 0 = Sticky, 1 = Toggle, 2 = Filter Keys
        static readonly uint[] _get = { 0x003Au, 0x0034u, 0x0032u };
        static readonly uint[] _set = { 0x003Bu, 0x0035u, 0x0033u };
        static readonly int[] _count = { 2, 2, 6 };   // UINTs: cbSize, dwFlags (and four times for Filter Keys)

        static uint[] Read(int which)
        {
            uint[] v = new uint[_count[which]];
            v[0] = (uint)(v.Length * 4);
            return AccessParametersInfo(_get[which], v[0], v, 0) ? v : null;
        }

        // The flags Windows uses right now, -1 when they can't be read
        public static long GetFlags(int which)
        {
            if (which < 0 || which > 2) return -1;
            uint[] v = Read(which);
            return v == null ? -1 : (long)v[1];
        }

        // Has Windows read the shortcuts that switch the keyboard layout again (SPI_SETLANGTOGGLE): from Keyboard Layout\Toggle
        // of the account this program runs as. Returns 0, or the Windows error (1 when none is given).
        public static int ReadLayoutKeysAgain()
        {
            if (AccessParametersInfo(0x005Bu, 0, null, 0)) return 0;
            int e = Marshal.GetLastWin32Error();
            return e == 0 ? 1 : e;
        }

        // Turns only the shortcut (bit 4) on or off for this session; every other flag and time stays as Windows has it.
        // Writes nothing to the registry (winIni 0): the caller does. Returns 0, or the Windows error (1 when none is given).
        public static int SetHotkey(int which, bool on)
        {
            if (which < 0 || which > 2) return 87;
            uint[] v = Read(which);
            if (v == null) { int e = Marshal.GetLastWin32Error(); return e == 0 ? 1 : e; }
            uint want = on ? (v[1] | 4u) : (v[1] & ~4u);
            if (want == v[1]) return 0;
            // The upper half only reports which keys Sticky Keys holds down right now: no setting, so it isn't handed back
            v[1] = want & 0xFFFFu;
            if (AccessParametersInfo(_set[which], v[0], v, 0)) return 0;
            int err = Marshal.GetLastWin32Error();
            return err == 0 ? 1 : err;
        }
    }
}

// --- 16. IrqResourceNative (which interrupts Windows gave each running device) ---
namespace ZeroHook
{
    // The interrupts Windows gave a running device (the same list as Device Manager's Resources tab)
    public sealed class IrqDeviceInfo
    {
        public string PnpDeviceId = "";
        public string Name = "";                // only for a device with a line interrupt
        public string Service = "";
        public int[] Lines = new int[0];        // line numbers, each once
        public int Messages;                    // how many message-signaled interrupts (MSI and MSI-X)
    }

    // Reads them from Windows' configuration manager. Read-only. Works from a 64-bit process only.
    public static class IrqResourceNative
    {
        const uint DIGCF_PRESENT_ALLCLASSES = 6, ALLOC_LOG_CONF = 2, ResType_IRQ = 4;
        const uint DN_STARTED = 0x8, DN_HAS_PROBLEM = 0x400;

        [StructLayout(LayoutKind.Sequential)]
        struct SP_DEVINFO_DATA { public uint cbSize; public Guid ClassGuid; public uint DevInst; public IntPtr Reserved; }

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern IntPtr SetupDiGetClassDevsW(IntPtr classGuid, string enumerator, IntPtr hwnd, uint flags);
        [DllImport("setupapi.dll", SetLastError = true)]
        static extern bool SetupDiEnumDeviceInfo(IntPtr set, uint index, ref SP_DEVINFO_DATA data);
        [DllImport("setupapi.dll")]
        static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
        [DllImport("cfgmgr32.dll")]
        static extern int CM_Get_DevNode_Status(out uint status, out uint problem, uint devInst, uint flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
        static extern int CM_Get_Device_IDW(uint devInst, StringBuilder buffer, int length, uint flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
        static extern int CM_Get_DevNode_Registry_PropertyW(uint devInst, uint property, out uint type, byte[] buffer, ref uint length, uint flags);
        [DllImport("cfgmgr32.dll")]
        static extern int CM_Get_First_Log_Conf(out IntPtr logConf, uint devInst, uint flags);
        [DllImport("cfgmgr32.dll")]
        static extern int CM_Free_Log_Conf_Handle(IntPtr logConf);
        [DllImport("cfgmgr32.dll")]
        static extern int CM_Get_Next_Res_Des(out IntPtr next, IntPtr current, uint resource, out uint resourceId, uint flags);
        [DllImport("cfgmgr32.dll")]
        static extern int CM_Free_Res_Des_Handle(IntPtr resDes);
        [DllImport("cfgmgr32.dll")]
        static extern int CM_Get_Res_Des_Data_Size(out uint size, IntPtr resDes, uint flags);
        [DllImport("cfgmgr32.dll")]
        static extern int CM_Get_Res_Des_Data(IntPtr resDes, byte[] buffer, uint length, uint flags);

        // One IRQ_DES_64: IRQD_Count +0, IRQD_Type +4, IRQD_Flags (16 bits) +8, IRQD_Group +10, IRQD_Alloc_Num +12,
        // IRQD_Affinity +16. A negative number is a message-signaled interrupt; +10 then holds how many of them the
        // device has in this one entry (MSI with several messages), not a processor group. False: can't be read.
        public static bool Decode(byte[] d, out int line, out int messages)
        {
            line = -1; messages = 0;
            if (d == null || d.Length < 24) return false;
            int num = BitConverter.ToInt32(d, 12);
            if (num >= 0) { line = num; return true; }
            int n = BitConverter.ToUInt16(d, 10);
            messages = (n >= 1 && n <= 32) ? n : 1;
            return true;
        }

        public static IrqDeviceInfo[] Read()
        {
            List<IrqDeviceInfo> list = new List<IrqDeviceInfo>();
            if (IntPtr.Size != 8) return list.ToArray();
            ReadBus("PCI", list);
            ReadBus("ACPI", list);
            return list.ToArray();
        }

        static void ReadBus(string bus, List<IrqDeviceInfo> list)
        {
            IntPtr set = SetupDiGetClassDevsW(IntPtr.Zero, bus, IntPtr.Zero, DIGCF_PRESENT_ALLCLASSES);
            if (set == IntPtr.Zero || set == new IntPtr(-1)) return;
            try
            {
                SP_DEVINFO_DATA d = new SP_DEVINFO_DATA();
                d.cbSize = (uint)Marshal.SizeOf(typeof(SP_DEVINFO_DATA));
                for (uint i = 0; SetupDiEnumDeviceInfo(set, i, ref d); i++)
                {
                    uint st, prob;
                    if (CM_Get_DevNode_Status(out st, out prob, d.DevInst, 0) != 0) continue;
                    if ((st & DN_STARTED) == 0 || (st & DN_HAS_PROBLEM) != 0) continue;
                    IrqDeviceInfo info = ReadDevice(d.DevInst);
                    if (info != null) list.Add(info);
                }
            }
            finally { SetupDiDestroyDeviceInfoList(set); }
        }

        static IrqDeviceInfo ReadDevice(uint devInst)
        {
            IntPtr conf;
            if (CM_Get_First_Log_Conf(out conf, devInst, ALLOC_LOG_CONF) != 0) return null;
            IntPtr cur = IntPtr.Zero;
            List<int> lines = new List<int>();
            int messages = 0;
            try
            {
                for (int n = 0; n < 4096; n++)
                {
                    IntPtr next; uint id;
                    if (CM_Get_Next_Res_Des(out next, cur == IntPtr.Zero ? conf : cur, ResType_IRQ, out id, 0) != 0) break;
                    if (cur != IntPtr.Zero) CM_Free_Res_Des_Handle(cur);
                    cur = next;
                    uint size;
                    if (CM_Get_Res_Des_Data_Size(out size, cur, 0) != 0 || size < 24 || size > 4096) continue;
                    byte[] data = new byte[size];
                    if (CM_Get_Res_Des_Data(cur, data, size, 0) != 0) continue;
                    int line, msg;
                    if (!Decode(data, out line, out msg)) continue;
                    if (msg > 0) messages += msg;
                    else if (!lines.Contains(line)) lines.Add(line);
                }
            }
            finally
            {
                if (cur != IntPtr.Zero) CM_Free_Res_Des_Handle(cur);
                CM_Free_Log_Conf_Handle(conf);
            }
            if (messages == 0 && lines.Count == 0) return null;
            IrqDeviceInfo info = new IrqDeviceInfo();
            StringBuilder sb = new StringBuilder(512);
            if (CM_Get_Device_IDW(devInst, sb, sb.Capacity, 0) != 0) return null;
            info.PnpDeviceId = sb.ToString();
            info.Lines = lines.ToArray();
            info.Messages = messages;
            info.Service = Text(devInst, 0x05);                             // CM_DRP_SERVICE
            if (lines.Count > 0)
            {
                info.Name = Text(devInst, 0x0D);                            // CM_DRP_FRIENDLYNAME
                if (info.Name.Length == 0) info.Name = Text(devInst, 0x01); // CM_DRP_DEVICEDESC
            }
            return info;
        }

        static string Text(uint devInst, uint prop)
        {
            uint type, len = 1024;
            byte[] b = new byte[1024];
            if (CM_Get_DevNode_Registry_PropertyW(devInst, prop, out type, b, ref len, 0) != 0 || len < 2 || len > 1024) return "";
            return Encoding.Unicode.GetString(b, 0, (int)len).TrimEnd('\0').Trim();
        }
    }
}

// --- 12. MouseRateNative (how often the mouse reports, for the Mouse Polling Check) ---
namespace ZeroHook
{
    // What the movements of one mouse say about its report rate
    public sealed class MouseRateResult
    {
        public int Reports;            // reports in the whole run
        public double MovingSec;       // time the mouse was moving (tenths of a second with reports)
        public bool Enough;            // two seconds of movement: the figures below count
        public double RateHz;          // reached or passed in the best tenth of the moving time
        public int StepHz;             // the usual setting it is close to (125 ... 8000), 0 for none
        public double AverageHz;       // over the whole moving time
        public double CountsPerReport; // distance in one report while it was at its fastest
        public bool FastEnough;        // false: the hand was too slow to fill every report, so RateHz is a lower limit
        public int FastSlices;         // tenths of a second with fast movement ...
        public int FastSlicesLow;      // ... of them under 80% of RateHz
        public int Pauses;             // 10-60 ms without a report in the middle of a fast movement
        public double LongestPauseMs;
        public int LatePauses;         // of them: the reports then came all at once (Windows or the PC was late)
        public bool Absolute;          // positions instead of movements (remote desktop, virtual machine, tablet)
    }

    // Reads the mouse for some seconds with Raw Input: mouse only, only while ZeroHook is in front, nothing saved.
    // It keeps when reports came in, how many and how far they moved, never where to.
    public sealed class MouseRateCapture
    {
        public const int Waiting = 0, Measuring = 1, Done = 2, Stopped = 3, NoMovement = 4, Failed = 5;

        [StructLayout(LayoutKind.Sequential)]
        private struct RAWINPUTDEVICE { public ushort UsagePage; public ushort Usage; public uint Flags; public IntPtr Target; }   // 16 bytes
        [StructLayout(LayoutKind.Sequential)]
        private struct MSG { public IntPtr Hwnd; public uint Message; public IntPtr W; public IntPtr L; public uint Time; public int X; public int Y; public uint Private; }

        [DllImport("user32.dll", SetLastError = true)] private static extern bool RegisterRawInputDevices([In] RAWINPUTDEVICE[] d, uint n, uint size);
        [DllImport("user32.dll", SetLastError = true)] private static extern uint GetRegisteredRawInputDevices([Out] RAWINPUTDEVICE[] d, ref uint n, uint size);
        [DllImport("user32.dll", SetLastError = true)] private static extern uint GetRawInputBuffer(IntPtr data, ref uint size, uint headerSize);
        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)] private static extern uint GetRawInputDeviceInfoW(IntPtr dev, uint cmd, StringBuilder data, ref uint size);
        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)] private static extern IntPtr CreateWindowExW(uint ex, string cls, string name, uint style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr inst, IntPtr p);
        [DllImport("user32.dll")] private static extern bool DestroyWindow(IntPtr h);
        [DllImport("user32.dll")] private static extern bool PeekMessageW(out MSG m, IntPtr h, uint min, uint max, uint remove);
        [DllImport("user32.dll")] private static extern IntPtr DispatchMessageW(ref MSG m);
        [DllImport("user32.dll", SetLastError = true)] private static extern uint MsgWaitForMultipleObjectsEx(uint n, IntPtr[] h, uint ms, uint mask, uint flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] private static extern int CM_Locate_DevNodeW(out uint inst, string id, uint flags);
        [DllImport("cfgmgr32.dll")] private static extern int CM_Get_Parent(out uint parent, uint inst, uint flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] private static extern int CM_Get_Device_IDW(uint inst, StringBuilder buf, int len, uint flags);

        private const uint SinkFlag = 0;         // no RIDEV_INPUTSINK: Windows sends nothing while another program is in front
        private const int MaxBatches = 200000;   // 8000 a second for 25 seconds
        private const int MaxDevices = 16;

        private readonly object gate = new object();
        private readonly ManualResetEvent stop = new ManualResetEvent(false);
        private Thread worker;
        private readonly int seconds, waitSeconds;
        private readonly bool clicks;
        private readonly List<long[]> presses = new List<long[]>();   // time, button 0-4, 1 pressed or 0 let go, batch
        private long[] t; private int[] packets; private int[] dist; private byte[] dev;
        private int count;
        private readonly IntPtr[] handles = new IntPtr[MaxDevices];
        private readonly int[] perDevice = new int[MaxDevices];
        private readonly bool[] absolute = new bool[MaxDevices];
        private int devices;
        private readonly int[] nowReports = new int[MaxDevices], nowMoved = new int[MaxDevices];   // of the batch in hand
        private long batch;
        private volatile int state;
        private long tFirst;
        private volatile string error = "";

        // clicks: the button test, which starts with the first press; otherwise the rate test, which starts with the first movement
        public MouseRateCapture(int seconds, int waitSeconds, bool clicks) { this.seconds = seconds; this.waitSeconds = waitSeconds; this.clicks = clicks; }
        public int State { get { return state; } }
        public string Error { get { return error; } }
        public double Elapsed { get { long a = Interlocked.Read(ref tFirst); return a == 0 ? 0 : (Stopwatch.GetTimestamp() - a) / (double)Stopwatch.Frequency; } }

        public void Start()
        {
            if (worker != null) throw new InvalidOperationException("Started already.");
            t = new long[MaxBatches]; packets = new int[MaxBatches]; dist = new int[MaxBatches]; dev = new byte[MaxBatches];
            worker = new Thread(Run);
            worker.IsBackground = true;
            worker.Name = "ZeroHook mouse check";
            worker.Priority = ThreadPriority.Highest;
            worker.Start();
        }

        // Ends the run and waits for the thread, two seconds at most
        public void Stop()
        {
            stop.Set();
            Thread w = worker;
            if (w != null && w != Thread.CurrentThread) w.Join(2000);
        }

        // Reports in the last half second, for the live figure
        public double LiveHz()
        {
            lock (gate)
            {
                if (count == 0) return 0;
                long now = Stopwatch.GetTimestamp(), from = now - Stopwatch.Frequency / 2;
                long n = 0; int i = count - 1;
                while (i >= 0 && t[i] >= from) { n += packets[i]; i--; }
                return n * 2.0;
            }
        }

        private int DeviceIndex(IntPtr h)
        {
            for (int i = 0; i < devices; i++) if (handles[i] == h) return i;
            if (devices >= MaxDevices) return -1;
            handles[devices] = h;
            return devices++;
        }

        private void Run()
        {
            IntPtr hwnd = IntPtr.Zero, buf = IntPtr.Zero;
            bool registered = false;
            const int BufBytes = 48 * 512;
            uint header = (uint)(8 + 2 * IntPtr.Size);              // RAWINPUTHEADER: 24 bytes in a 64-bit process
            uint devSize = (uint)Marshal.SizeOf(typeof(RAWINPUTDEVICE));
            int end = Failed;
            try
            {
                if (IntPtr.Size != 8) throw new NotSupportedException("Needs a 64-bit process.");
                uint have = 0;
                GetRegisteredRawInputDevices(null, ref have, devSize);
                if (have > 0)
                {
                    RAWINPUTDEVICE[] old = new RAWINPUTDEVICE[have];
                    uint got = GetRegisteredRawInputDevices(old, ref have, devSize);
                    if (got != uint.MaxValue)
                        for (int i = 0; i < got && i < old.Length; i++)
                            if (old[i].UsagePage == 1 && old[i].Usage == 2) throw new InvalidOperationException("Something in ZeroHook reads the mouse already.");
                }
                hwnd = CreateWindowExW(0, "Message", null, 0, 0, 0, 0, 0, new IntPtr(-3), IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
                if (hwnd == IntPtr.Zero) hwnd = CreateWindowExW(0, "Static", null, 0, 0, 0, 0, 0, new IntPtr(-3), IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
                if (hwnd == IntPtr.Zero) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
                buf = Marshal.AllocHGlobal(BufBytes);
                RAWINPUTDEVICE[] r = new RAWINPUTDEVICE[1];
                r[0].UsagePage = 1; r[0].Usage = 2; r[0].Flags = SinkFlag; r[0].Target = hwnd;   // the mouse, nothing else
                if (!RegisterRawInputDevices(r, 1, devSize)) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
                registered = true;

                IntPtr[] waitOn = new IntPtr[] { stop.SafeWaitHandle.DangerousGetHandle() };
                long freq = Stopwatch.Frequency, begin = Stopwatch.GetTimestamp();
                int idle = 0;
                end = Stopped;
                while (true)
                {
                    uint w = MsgWaitForMultipleObjectsEx(1, waitOn, 100, 0x04FF, 4);   // QS_ALLINPUT, MWMO_INPUTAVAILABLE
                    if (w == 0) break;
                    if (w == uint.MaxValue) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
                    long now = Stopwatch.GetTimestamp(), before = batch;
                    while (true)
                    {
                        uint size = BufBytes;
                        uint got = GetRawInputBuffer(buf, ref size, header);
                        if (got == 0) break;
                        if (got == uint.MaxValue) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
                        batch++;
                        bool go = Take(buf, BufBytes, got, now);
                        if (go && Interlocked.Read(ref tFirst) == 0) { Interlocked.Exchange(ref tFirst, now); state = Measuring; }
                        now = Stopwatch.GetTimestamp();
                    }
                    MSG msg;
                    bool other = false;
                    while (PeekMessageW(out msg, IntPtr.Zero, 0, 0x00FE, 1)) { DispatchMessageW(ref msg); other = true; }       // everything but WM_INPUT (0x00FF)
                    while (PeekMessageW(out msg, IntPtr.Zero, 0x0100, 0xFFFF, 1)) { DispatchMessageW(ref msg); other = true; }
                    // Woken again and again for nothing: something is stuck in the queue, and this thread must not take a CPU core
                    if (w == 1 && batch == before && !other) { if (++idle >= 200) stop.WaitOne(1); } else idle = 0;
                    long first = Interlocked.Read(ref tFirst);
                    if (first != 0 && now - first >= seconds * freq) { end = Done; break; }
                    if (first == 0 && now - begin >= waitSeconds * freq) { end = NoMovement; break; }
                }
            }
            catch (Exception ex) { error = ex.Message; end = Failed; }
            finally
            {
                if (registered)
                {
                    RAWINPUTDEVICE[] r = new RAWINPUTDEVICE[1];
                    r[0].UsagePage = 1; r[0].Usage = 2; r[0].Flags = 1; r[0].Target = IntPtr.Zero;   // RIDEV_REMOVE
                    RegisterRawInputDevices(r, 1, devSize);
                }
                if (hwnd != IntPtr.Zero) DestroyWindow(hwnd);
                if (buf != IntPtr.Zero) Marshal.FreeHGlobal(buf);
                state = end;
            }
        }

        // Counts what one GetRawInputBuffer gave: a RAWINPUTHEADER of 24 bytes and a RAWMOUSE of 24 bytes for each report, with
        // usFlags at 24, usButtonFlags at 28, lLastX at 36 and lLastY at 40. True when the run starts with it.
        private bool Take(IntPtr buf, int bytes, uint reports, long now)
        {
            Array.Clear(nowReports, 0, MaxDevices); Array.Clear(nowMoved, 0, MaxDevices);
            int off = 0; bool go = false;
            for (uint i = 0; i < reports && off + 24 <= bytes; i++)
            {
                int type = Marshal.ReadInt32(buf, off), len = Marshal.ReadInt32(buf, off + 4);
                if (len < 24 || len > bytes - off) break;
                int k = type == 0 && len >= 48 ? DeviceIndex(Marshal.ReadIntPtr(buf, off + 8)) : -1;
                if (k >= 0)
                {
                    if ((Marshal.ReadInt16(buf, off + 24) & 1) != 0) absolute[k] = true;
                    long m = Math.Abs((long)Marshal.ReadInt32(buf, off + 36)) + Math.Abs((long)Marshal.ReadInt32(buf, off + 40));
                    int buttons = Marshal.ReadInt16(buf, off + 28) & 0xFFFF;
                    // The rate test: a click or the wheel with the mouse at rest says nothing about how often movements come,
                    // nor does an empty report before the first movement
                    if (clicks || m > 0 || (buttons == 0 && (go || Interlocked.Read(ref tFirst) != 0))) { nowReports[k]++; nowMoved[k] = (int)Math.Min(int.MaxValue, nowMoved[k] + m); }
                    int flags = buttons & 0x3FF;   // two bits for each button: pressed, let go
                    if (clicks ? (flags & 0x155) != 0 : m > 0) go = true;
                    if (clicks && flags != 0)
                        lock (gate)
                            for (int b = 0; b < 5; b++)
                            {
                                if ((flags & (1 << (2 * b))) != 0 && presses.Count < 5000) presses.Add(new long[] { now, b, 1, batch });
                                if ((flags & (2 << (2 * b))) != 0 && presses.Count < 5000) presses.Add(new long[] { now, b, 0, batch });
                            }
                }
                off += (len + 7) & ~7;
            }
            lock (gate)
            {
                for (int k = 0; k < devices; k++)
                {
                    if (nowReports[k] == 0 || count >= MaxBatches) continue;
                    t[count] = now; packets[count] = nowReports[k]; dist[count] = nowMoved[k]; dev[count] = (byte)k; count++;
                    perDevice[k] += nowReports[k];
                }
            }
            return go;
        }

        private int BusiestDevice()
        {
            int best = -1;
            for (int i = 0; i < devices; i++) if (best < 0 || perDevice[i] > perDevice[best]) best = i;
            return best;
        }

        // Ten numbers: presses of the five buttons (left, right, middle, back, forward), then their double presses
        public int[] Buttons()
        {
            lock (gate) { return CountPresses(presses.ToArray(), Stopwatch.Frequency); }
        }

        // Pure. A press less than 15 ms after the same button was let go is faster than a finger. Both in one batch: the
        // time between them isn't known, so it doesn't count.
        public static int[] CountPresses(long[][] p, long freq)
        {
            int[] r = new int[10];
            long[] up = new long[5]; long[] upBatch = new long[5];
            foreach (long[] e in p)
            {
                int b = (int)e[1];
                if (e[2] == 0) { up[b] = e[0]; upBatch[b] = e[3]; continue; }
                r[b]++;
                if (up[b] != 0 && upBatch[b] != e[3] && e[0] - up[b] < freq * 15 / 1000) r[5 + b]++;
            }
            return r;
        }

        // The mouse that sent the most reports. Null while the run is still going or without a report.
        public MouseRateResult Result()
        {
            if (state == Waiting || state == Measuring) return null;
            lock (gate)
            {
                int k = BusiestDevice();
                if (k < 0) return null;
                int n = 0;
                for (int i = 0; i < count; i++) if (dev[i] == k) n++;
                long[] a = new long[n]; int[] p = new int[n]; int[] d = new int[n];
                n = 0;
                for (int i = 0; i < count; i++) if (dev[i] == k) { a[n] = t[i]; p[n] = packets[i]; d[n] = dist[i]; n++; }
                MouseRateResult r = Analyze(a, p, d, Stopwatch.Frequency);
                r.Absolute = absolute[k];
                return r;
            }
        }

        // The USB or Bluetooth device behind that mouse as Windows' instance ID, "" for a touchpad or software (handle 0),
        // "OTHER" for a mouse that is neither, or that is gone meanwhile. Only for finding it in the USB Port Map: it can hold a serial number, so never show, log or save it.
        public string DeviceInstance()
        {
            IntPtr h;
            lock (gate) { int k = BusiestDevice(); if (k < 0) return ""; h = handles[k]; }
            if (h == IntPtr.Zero) return "";
            uint size = 0;
            GetRawInputDeviceInfoW(h, 0x20000007, null, ref size);   // RIDI_DEVICENAME, size in characters
            if (size == 0 || size > 4096) return "OTHER";
            StringBuilder sb = new StringBuilder((int)size + 1);
            uint got = GetRawInputDeviceInfoW(h, 0x20000007, sb, ref size);
            if (got == uint.MaxValue || got == 0) return "OTHER";
            string parent = ParentOf(sb.ToString());
            return parent.Length > 0 ? parent : "OTHER";
        }

        // \\?\HID#VID_1234&PID_5678#7&1&0&0000#{guid} -> HID\VID_1234&PID_5678\7&1&0&0000
        public static string InstanceFromPath(string path)
        {
            if (string.IsNullOrEmpty(path) || path.Length < 5) return "";
            string s = path.StartsWith(@"\\?\", StringComparison.Ordinal) || path.StartsWith(@"\??\", StringComparison.Ordinal) ? path.Substring(4) : path;
            int g = s.LastIndexOf("#{", StringComparison.Ordinal);
            if (g > 0) s = s.Substring(0, g);
            return s.Replace('#', '\\');
        }

        private static string ParentOf(string path)
        {
            uint inst;
            if (CM_Locate_DevNodeW(out inst, InstanceFromPath(path), 0) != 0) return "";
            for (int i = 0; i < 6; i++)
            {
                StringBuilder id = new StringBuilder(256);
                if (CM_Get_Device_IDW(inst, id, 256, 0) != 0) return "";
                string s = id.ToString();
                if (s.StartsWith(@"BTH", StringComparison.OrdinalIgnoreCase)) return s;                         // BTHENUM, BTHLE, BTHLEDEVICE
                if (s.StartsWith(@"USB\", StringComparison.OrdinalIgnoreCase) && s.IndexOf("&MI_", StringComparison.OrdinalIgnoreCase) < 0) return s;
                uint up;
                if (CM_Get_Parent(out up, inst, 0) != 0) return "";
                inst = up;
            }
            return "";
        }

        private static readonly int[] Steps = new int[] { 125, 250, 500, 1000, 2000, 4000, 8000 };

        // Pure: t = when a batch of reports was read, packets = how many, dist = how far they moved together (|x| + |y|)
        public static MouseRateResult Analyze(long[] t, int[] packets, int[] dist, long freq)
        {
            MouseRateResult r = new MouseRateResult();
            int n = t.Length;
            for (int i = 0; i < n; i++) r.Reports += packets[i];
            if (n < 2 || freq <= 0) return r;
            long slice = freq / 10;
            List<double> rates = new List<double>(); List<double> cpr = new List<double>();
            long movingTicks = 0, movingReports = 0;
            int a = 0;
            while (a < n)
            {
                long end = t[a] + slice;
                int b = a; long reports = 0, moved = 0;
                while (b + 1 < n && t[b + 1] < end) { b++; reports += packets[b]; moved += dist[b]; }
                long span = t[b] - t[a];
                // the first batch only starts the clock: its reports belong to the time before it
                if (span >= slice * 7 / 10 && reports >= 5)
                {
                    rates.Add(reports * (double)freq / span);
                    cpr.Add(moved / (double)reports);
                    movingTicks += span; movingReports += reports;
                }
                a = b + 1;
            }
            r.MovingSec = rates.Count / 10.0;
            if (rates.Count == 0) return r;
            r.AverageHz = movingReports * (double)freq / movingTicks;
            double[] sorted = rates.ToArray();
            Array.Sort(sorted);
            r.RateHz = sorted[Math.Max(0, sorted.Length - (int)Math.Ceiling(sorted.Length / 10.0))];
            r.Enough = rates.Count >= 20;
            foreach (int s in Steps) if (Math.Abs(r.RateHz - s) <= s * 0.08) r.StepHz = s;
            List<double> top = new List<double>();
            for (int i = 0; i < rates.Count; i++) if (rates[i] >= r.RateHz) top.Add(cpr[i]);
            top.Sort();
            r.CountsPerReport = top[top.Count / 2];
            r.FastEnough = r.CountsPerReport >= 2.0;
            for (int i = 0; i < rates.Count; i++)
            {
                if (cpr[i] < 4.0) continue;
                r.FastSlices++;
                if (rates[i] < r.RateHz * 0.8) r.FastSlicesLow++;
            }
            if (!r.Enough || r.RateHz < 100) return r;

            // Pauses: a hand can't stop and start again at full speed that quickly, and a lifted mouse takes longer
            double slot = freq / r.RateHz;
            double min = Math.Max(freq * 0.010, slot * 5), max = freq * 0.060;
            double near = Math.Max(freq * 0.010, slot * 4);
            for (int i = 1; i < n; i++)
            {
                double gap = t[i] - t[i - 1];
                if (gap < min || gap > max) continue;
                long bd = 0; int bn = 0, j = i - 1;
                while (j > 0 && t[i - 1] - t[j - 1] <= near) { bd += dist[j]; bn += packets[j]; j--; }
                double bt = t[i - 1] - t[j];
                long fd = 0; int fn = 0; j = i;
                while (j + 1 < n && t[j + 1] - t[i] <= near) { j++; fd += dist[j]; fn += packets[j]; }
                double ft = t[j] - t[i];
                if (bn < 3 || fn < 3 || bt <= 0 || ft <= 0) continue;
                // at least three counts for each report that was due, right before and right after
                if (bd / (bt / slot) < 3.0 || fd / (ft / slot) < 3.0) continue;
                r.Pauses++;
                r.LongestPauseMs = Math.Max(r.LongestPauseMs, gap * 1000.0 / freq);
                // The reports that were held up can be read one by one: all within 2 ms, less what is due in that time
                long held = 0;
                for (j = i; j < n && t[j] - t[i] <= freq * 0.002; j++) held += packets[j];
                if (held - freq * 0.002 / slot >= gap / slot * 0.5) r.LatePauses++;
            }
            return r;
        }
    }
}

// --- 11. NetLagNative (router and internet answer times) ---
namespace ZeroHook
{
    using System.Net;
    using System.Net.NetworkInformation;
    using System.Net.Sockets;
    using System.Text.RegularExpressions;

    // What one row of answers says. Values: one per half second, NaN = not asked, -1 = no answer, otherwise milliseconds
    public sealed class NetLagStats
    {
        public int Sent, Lost, Late;
        public double Median, Max, Jitter;
        public double Usual;             // what "late" is measured from
        public int Bad { get { return Lost + Late; } }
        public int Answered { get { return Sent - Lost; } }
    }

    // Asks the router and two public addresses for an answer (ping) twice a second, side by side. Nothing is changed.
    // Runs on threads of its own; the window only reads. No address leaves this class.
    public sealed class NetLagCheck
    {
        public const double LateMs = 30;        // slower than the middle answer by this much = too late for a game (see Stats)
        const int Every = 500, Timeout = 900;   // two threads per target take turns, so a lost ping doesn't delay the next
        [DllImport("iphlpapi.dll")]
        static extern uint GetBestRoute2(IntPtr luid, uint index, IntPtr source, byte[] destination, uint options, byte[] row, byte[] bestSource);
        static readonly Regex VpnName = new Regex(@"vpn|\btap\b|tap-|wintun|wireguard|tunnel|zerotier|tailscale|hamachi|nordlynx|mullvad|proton|anyconnect|pangp", RegexOptions.IgnoreCase);

        // Windows calls these Ethernet too: a virtual switch, a phone on USB or Bluetooth
        static readonly Regex NoCable = new Regex(@"virtual|ndis\b|apple mobile|bluetooth", RegexOptions.IgnoreCase);

        readonly int ticks;
        readonly IPAddress[] address = new IPAddress[3];     // 0 router, 1 and 2 public
        readonly float[][] values = new float[3][];
        readonly double[] traffic;                           // Mbit/s in both directions, per second, -1 = not read
        readonly double[] windows;                           // the part of it that Windows' own download service moved, -1 = not known
        readonly ManualResetEvent stop = new ManualResetEvent(false);
        readonly bool given;
        NetworkInterface adapter;
        long start;
        int left;
        volatile string state = "Ready";                     // Ready, Starting, Running, Done, NoNetwork, Failed
        volatile string error = "";

        public string State { get { return state; } }
        public string Error { get { return error; } }
        public string Medium = "";                           // Cable, Wi-Fi, Mobile, Other
        public bool Vpn, V6;
        public int Slow;                                     // answers this PC picked up late (its own delay, taken off)
        public int Ticks { get { return ticks; } }
        public bool HasRouter { get { return address[0] != null; } }

        public NetLagCheck(int seconds) : this(seconds, null) { }
        // Tests only: router, public 1, public 2 (null = none)
        public NetLagCheck(int seconds, IPAddress[] targets)
        {
            ticks = Math.Max(1, seconds * 1000 / Every);
            traffic = new double[seconds + 1];
            for (int i = 0; i < traffic.Length; i++) traffic[i] = -1;
            windows = (double[])traffic.Clone();
            for (int t = 0; t < 3; t++) { values[t] = new float[ticks]; for (int i = 0; i < ticks; i++) values[t][i] = float.NaN; }
            if (targets != null) { given = true; for (int t = 0; t < 3 && t < targets.Length; t++) address[t] = targets[t]; }
        }

        public void Start()
        {
            if (state != "Ready") return;
            state = "Starting";
            Go(Setup);
        }
        public void Stop() { stop.Set(); }
        public float[] Values(int target) { return (float[])values[target].Clone(); }
        public double[] Traffic() { return (double[])traffic.Clone(); }
        public double[] WindowsTraffic() { return (double[])windows.Clone(); }
        public double Elapsed { get { long s = Interlocked.Read(ref start); return s == 0 ? 0 : (Stopwatch.GetTimestamp() - s) / (double)Stopwatch.Frequency; } }

        static void Go(ThreadStart work) { Thread t = new Thread(work, 262144); t.IsBackground = true; t.Start(); }

        void Setup()
        {
            try
            {
                if (!given && !FindWay()) { state = "NoNetwork"; return; }
                // The first answer is slower (address lookup, first use of the code), so it isn't counted
                List<Thread> first = new List<Thread>();
                for (int t = 0; t < 3; t++)
                {
                    if (address[t] == null) continue;
                    IPAddress to = address[t];
                    Thread w = new Thread(delegate() { try { using (Ping p = new Ping()) Once(p, to); } catch { } }, 262144);
                    w.IsBackground = true; w.Start(); first.Add(w);
                }
                foreach (Thread w in first) w.Join(3000);
                if (stop.WaitOne(0)) { state = "Done"; return; }
                List<ThreadStart> jobs = new List<ThreadStart>();
                for (int t = 0; t < 3; t++)
                {
                    if (address[t] == null) continue;
                    int target = t;
                    for (int half = 0; half < 2; half++) { int h = half; jobs.Add(delegate() { Ask(target, h); }); }
                }
                Slow = 0;
                left = jobs.Count;
                Interlocked.Exchange(ref start, Stopwatch.GetTimestamp());
                state = "Running";
                foreach (ThreadStart j in jobs) Go(j);
                if (adapter != null) Go(Count);
            }
            catch (Exception e) { error = e.GetType().Name; state = "Failed"; }
        }

        float Once(Ping p, IPAddress to)
        {
            long a = Stopwatch.GetTimestamp();
            PingReply r = p.Send(to, Timeout, Payload);
            double ms = (Stopwatch.GetTimestamp() - a) * 1000.0 / Stopwatch.Frequency;
            if (r.Status != IPStatus.Success) return -1;
            // Windows' own value has whole milliseconds only, but it doesn't grow when a busy PC picks the answer up late
            if (ms > r.RoundtripTime + 2) { ms = r.RoundtripTime + 0.5; Interlocked.Increment(ref Slow); }
            return (float)ms;
        }
        static readonly byte[] Payload = new byte[32];

        void Ask(int target, int half)
        {
            try
            {
                using (Ping p = new Ping())
                    for (int i = half; i < ticks; i += 2)
                    {
                        double wait = i * (double)Every - Elapsed * 1000;
                        if (wait < -Every) continue;     // the PC slept or stood still: not asked, so not lost either
                        if (stop.WaitOne(wait > 0 ? (int)wait : 0)) break;
                        float v;
                        try { v = Once(p, address[target]); } catch { v = -1; }
                        if (stop.WaitOne(0)) break;      // ended while waiting: this one doesn't count
                        values[target][i] = v;
                    }
            }
            catch (Exception e) { error = e.GetType().Name; }
            if (Interlocked.Decrement(ref left) == 0) state = "Done";
        }

        // How much this PC itself sends and receives, once a second, and how much of it Windows' own download service
        void Count()
        {
            DownloadService service = null;
            try
            {
                try { service = new DownloadService(); } catch { }
                long last = -1; double at = 0;
                while (state == "Running" && !stop.WaitOne(1000))
                {
                    IPInterfaceStatistics s = adapter.GetIPStatistics();
                    long now = s.BytesReceived + s.BytesSent; double t = Elapsed;
                    long mine = -1;
                    if (service != null) try { mine = service.Moved(); } catch { }
                    if (last >= 0 && now >= last && t > at)
                    {
                        int i = (int)at;
                        if (i < traffic.Length)
                        {
                            traffic[i] = (now - last) * 8 / 1e6 / (t - at);
                            if (mine >= 0) windows[i] = mine * 8 / 1e6 / (t - at);
                        }
                    }
                    last = now; at = t;
                }
            }
            catch { }
            finally { if (service != null) service.Dispose(); }
        }

        // Windows' own download service (Delivery Optimization: updates, the Store, the Xbox app). It is only looked at: which
        // process it runs in, and how many bytes that one has moved. A question to the service itself could start it.
        sealed class DownloadService : IDisposable
        {
            [DllImport("advapi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)] static extern IntPtr OpenSCManagerW(string machine, string database, uint access);
            [DllImport("advapi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)] static extern IntPtr OpenServiceW(IntPtr manager, string name, uint access);
            [DllImport("advapi32.dll")] static extern bool CloseServiceHandle(IntPtr handle);
            [DllImport("advapi32.dll")] static extern bool QueryServiceStatusEx(IntPtr service, int level, [Out] byte[] status, int size, out int needed);
            [DllImport("advapi32.dll", ExactSpelling = true)] static extern bool EnumServicesStatusExW(IntPtr manager, int level, uint type, uint state, [Out] byte[] list, int size, out int needed, out int count, ref int resume, IntPtr group);
            [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, int id);
            [DllImport("kernel32.dll")] static extern bool GetProcessIoCounters(IntPtr process, [Out] ulong[] counters);
            [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
            const long Much = 125000;                                // bytes a second, 1 Mbit/s: less never decides anything
            IntPtr manager, service, process;
            int id;                                                  // of its process, 0 = it isn't running
            int looks;                                               // with a lot of bytes, since it was last seen alone
            ulong[] last;                                            // its counters at the last look, null = none yet
            byte[] list;

            public DownloadService()
            {
                manager = OpenSCManagerW(null, null, 5);                                            // connect, enumerate
                if (manager != IntPtr.Zero) service = OpenServiceW(manager, "DoSvc", 4);            // query status
            }
            public void Dispose()
            {
                Leave();
                if (service != IntPtr.Zero) CloseServiceHandle(service);
                if (manager != IntPtr.Zero) CloseServiceHandle(manager);
                service = manager = IntPtr.Zero;
            }
            void Leave() { if (process != IntPtr.Zero) CloseHandle(process); process = IntPtr.Zero; }

            // Bytes since the last call. 0: it isn't running, or this is the first look at its process. -1: can't be told (no
            // such service, no access, or other services share its process)
            public long Moved()
            {
                byte[] status = new byte[36]; int needed;                                           // SERVICE_STATUS_PROCESS
                if (service == IntPtr.Zero || !QueryServiceStatusEx(service, 0, status, status.Length, out needed)) { last = null; return -1; }
                int now = BitConverter.ToInt32(status, 28);
                if (now != id)
                {
                    // Held open for as long as it is looked at, so Windows can't give its number to another process meanwhile
                    Leave();
                    id = now; looks = 0; last = null;
                    if (id != 0 && IsAlone()) process = OpenProcess(0x1000, false, id);             // query limited information
                }
                if (id == 0) return 0;
                ulong[] c = new ulong[6];                                                           // IO_COUNTERS
                if (process == IntPtr.Zero || !GetProcessIoCounters(process, c)) { last = null; return -1; }
                // 4: written to files, 5: everything but files, so its sockets. A fast download misses a fifth of its bytes in 5,
                // an upload or one that a program reads as it comes is not in 4: the larger one counts.
                long moved = last == null ? 0 : (long)Math.Max(c[4] - last[4], c[5] - last[5]);
                last = c;
                // Another service can move in while it runs: from then on the bytes may be that one's. Windows needs 8 ms for this
                // answer, so it is only asked at every tenth look that matters.
                if (moved >= Much && ++looks >= 10) { looks = 0; if (!IsAlone()) { Leave(); return -1; } }
                return moved;
            }
            // With little memory Windows puts several services into one process
            bool IsAlone()
            {
                if (list == null) list = new byte[262144];                                          // the most that Windows fills
                int needed, count, resume = 0, found = 0;
                if (!EnumServicesStatusExW(manager, 0, 0x30, 1, list, list.Length, out needed, out count, ref resume, IntPtr.Zero)) return false;
                int step = IntPtr.Size == 8 ? 56 : 44;                                              // ENUM_SERVICE_STATUS_PROCESSW
                for (int i = 0; i < count; i++) if (BitConverter.ToInt32(list, i * step + 2 * IntPtr.Size + 28) == id) found++;
                return found == 1;
            }
        }

        // The adapter and the router that Windows uses for a public address. With a VPN: the router of the adapter under it.
        bool FindWay()
        {
            uint index; IPAddress hop;
            NetworkInterface[] all = NetworkInterface.GetAllNetworkInterfaces();
            foreach (bool v6 in new bool[] { false, true })
            {
                IPAddress one = IPAddress.Parse(v6 ? "2606:4700:4700::1111" : "1.1.1.1");
                if (!Way(one, out index, out hop)) continue;
                V6 = v6;
                address[1] = one;
                address[2] = IPAddress.Parse(v6 ? "2001:4860:4860::8888" : "8.8.8.8");
                foreach (NetworkInterface n in all) if (IndexOf(n, v6) == index) adapter = n;
                Vpn = adapter == null ? hop == null : IsVpn(adapter) || (hop == null && !IsMobile(adapter));
                NetworkInterface under = Vpn ? null : adapter;
                if (Vpn)
                {
                    hop = null;
                    List<NetworkInterface> real = new List<NetworkInterface>();
                    List<IPAddress> routers = new List<IPAddress>();
                    List<string> mediums = new List<string>();
                    foreach (NetworkInterface n in all)
                    {
                        if (n.OperationalStatus != OperationalStatus.Up || IsVpn(n)) continue;
                        string m = MediumOf(n);
                        if (m == "Other" && n.NetworkInterfaceType != NetworkInterfaceType.Ethernet) continue;
                        IPAddress g = GatewayOf(n);
                        if (g != null) { real.Add(n); routers.Add(g); mediums.Add(m); }
                    }
                    int best = LikeliestOf(mediums);
                    if (best >= 0) { hop = routers[best]; under = real[best]; }
                    // A PC that dials in to its provider itself (PPPoE) looks like a VPN, but there is no router below it
                    if (hop == null && adapter != null && (int)adapter.NetworkInterfaceType == 23 && !VpnName.IsMatch(adapter.Description) && !MobileIsUp(all)) Vpn = false;
                }
                address[0] = hop;
                Medium = MediumOf(under);
                return true;
            }
            return false;
        }
        static bool Way(IPAddress to, out uint index, out IPAddress hop)
        {
            byte[] sock = new byte[28], row = new byte[104], source = new byte[28], b = to.GetAddressBytes();
            sock[0] = (byte)(b.Length == 4 ? 2 : 23);                       // SOCKADDR_INET: AF_INET, AF_INET6
            Array.Copy(b, 0, sock, b.Length == 4 ? 4 : 8, b.Length);
            hop = null; index = 0;
            if (GetBestRoute2(IntPtr.Zero, 0, IntPtr.Zero, sock, 0, row, source) != 0) return false;
            index = BitConverter.ToUInt32(row, 8);                          // MIB_IPFORWARD_ROW2.InterfaceIndex
            byte[] h = new byte[b.Length];
            Array.Copy(row, 44 + (b.Length == 4 ? 4 : 8), h, 0, h.Length);  // NextHop, all zero = on this link (a VPN)
            foreach (byte x in h) if (x != 0) { hop = b.Length == 4 ? new IPAddress(h) : new IPAddress(h, h[0] == 0xFE && (h[1] & 0xC0) == 0x80 ? (long)index : 0L); break; }
            return true;
        }
        static uint IndexOf(NetworkInterface n, bool v6)
        {
            try { IPInterfaceProperties p = n.GetIPProperties(); return v6 ? (uint)p.GetIPv6Properties().Index : (uint)p.GetIPv4Properties().Index; } catch { return 0; }
        }
        static IPAddress GatewayOf(NetworkInterface n)
        {
            try { foreach (GatewayIPAddressInformation g in n.GetIPProperties().GatewayAddresses) if (g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any)) return g.Address; } catch { }
            return null;
        }
        static bool IsVpn(NetworkInterface n)
        {
            int t = (int)n.NetworkInterfaceType;                            // 23 PPP, 53 virtual (Wintun), 131 tunnel
            return t == 23 || t == 53 || t == 131 || VpnName.IsMatch(n.Description);
        }
        static bool IsMobile(NetworkInterface n) { int t = (int)n.NetworkInterfaceType; return t == 243 || t == 244; }
        static bool MobileIsUp(NetworkInterface[] all)
        {
            foreach (NetworkInterface n in all) if (n.OperationalStatus == OperationalStatus.Up && IsMobile(n)) return true;
            return false;
        }
        // Which of several adapters with a router carries a VPN: a cable goes before Wi-Fi, mobile data and anything else (the
        // switch of a virtual PC, for one); of two that are alike the first. -1 for none.
        static int LikeliestOf(List<string> mediums)
        {
            foreach (string m in new string[] { "Cable", "Wi-Fi", "Mobile", "Other" }) { int i = mediums.IndexOf(m); if (i >= 0) return i; }
            return -1;
        }
        static string MediumOf(NetworkInterface n)
        {
            if (n == null) return "Other";
            int t = (int)n.NetworkInterfaceType;
            if (t == 71) return "Wi-Fi";
            if (IsMobile(n)) return "Mobile";
            return t == 6 && !NoCable.IsMatch(n.Description) ? "Cable" : "Other";
        }

        public static NetLagStats Stats(float[] v)
        {
            NetLagStats s = new NetLagStats();
            List<float> ok = new List<float>();
            double moves = 0; int moved = 0; float before = -1;
            foreach (float x in v)
            {
                if (float.IsNaN(x)) continue;
                s.Sent++;
                if (x < 0) { s.Lost++; before = -1; continue; }
                if (before >= 0) { moves += Math.Abs(x - before); moved++; }
                before = x; ok.Add(x);
            }
            if (ok.Count == 0) return s;
            ok.Sort();
            s.Median = ok[ok.Count / 2]; s.Max = ok[ok.Count - 1];
            s.Jitter = moved > 0 ? moves / moved : 0;
            // Slow for half of the time or longer: the middle answer is a slow one itself, so the faster quarter is the measure
            double usual = ok[ok.Count / 4];
            if (s.Median - usual < LateMs) usual = s.Median;
            s.Usual = usual;
            foreach (float x in ok) if (x >= usual + LateMs) s.Late++;
            return s;
        }
        // How many of the internet's lost and late answers came while the router had one too: at the same time, or half a second
        // before or after
        public static int Together(float[] router, float[] net)
        {
            NetLagStats a = Stats(router), b = Stats(net); int both = 0;
            for (int i = 0; i < net.Length; i++)
            {
                if (!IsBad(net[i], b)) continue;
                for (int k = Math.Max(0, i - 1); k <= i + 1 && k < router.Length; k++) if (IsBad(router[k], a)) { both++; break; }
            }
            return both;
        }
        static bool IsBad(float x, NetLagStats s) { return !float.IsNaN(x) && (x < 0 || (s.Answered > 0 && x >= s.Usual + LateMs)); }
        // The middle answer in the seconds when this PC moved a lot of data (busy) or nearly none, -1 with under 20 answers.
        // Third: how many answers were lost while it moved nearly none, also in the second before and after.
        public static double[] ByTraffic(float[] v, double[] perSecond)
        {
            List<float> busy = new List<float>(), calm = new List<float>(); int lost = 0;
            for (int i = 0; i < v.Length; i++)
            {
                int sec = i * Every / 1000;
                if (float.IsNaN(v[i]) || sec >= perSecond.Length || perSecond[sec] < 0) continue;
                if (v[i] < 0) { if (IsQuiet(perSecond, sec - 1) && IsQuiet(perSecond, sec) && IsQuiet(perSecond, sec + 1)) lost++; continue; }
                if (perSecond[sec] >= 5) busy.Add(v[i]); else if (perSecond[sec] < 1) calm.Add(v[i]);
            }
            busy.Sort(); calm.Sort();
            return new double[] { calm.Count < 20 ? -1 : calm[calm.Count / 2], busy.Count < 20 ? -1 : busy[busy.Count / 2], lost };
        }
        // How much of a lot of traffic was Windows' own download service: its part of the data or of the seconds, whichever is
        // smaller, 0 to 1. A second that isn't known counts as not its own. -1: under 10 such seconds, or none of them known.
        public static double WindowsPart(double[] all, double[] windows)
        {
            double sum = 0, mine = 0; int seconds = 0, known = 0, most = 0;
            for (int i = 0; i < all.Length && i < windows.Length; i++)
            {
                if (all[i] < 5) continue;
                double w = Math.Max(0, Math.Min(all[i], windows[i]));
                seconds++; sum += all[i]; mine += w;
                if (windows[i] >= 0) known++;
                if (w * 2 >= all[i]) most++;
            }
            return seconds < 10 || known == 0 ? -1 : Math.Min(mine / sum, (double)most / seconds);
        }
        static bool IsQuiet(double[] perSecond, int sec) { return sec < 0 || sec >= perSecond.Length || (perSecond[sec] >= 0 && perSecond[sec] < 1); }
    }
}

// --- 13. DriverListNative (the drivers of some of Windows' device classes, for the Drivers & Firmware window) ---
namespace ZeroHook
{
    // One device that is there now, with what Windows knows about its driver
    public sealed class DriverListItem
    {
        public string ClassId = "";     // setup class, lower case with braces
        public string Id = "";          // device instance path: for matching only, never shown or saved
        public string HardwareId = "";  // first hardware ID ("PCI\VEN_xxxx&DEV_xxxx&..."), holds no serial number
        public string Name = "";        // friendly name, else the device description
        public string Provider = "";    // who made the driver ("Microsoft" for Windows' own)
        public string Version = "";
        public DateTime Date = DateTime.MinValue; // the driver's date (UTC, a day without a time), MinValue when there is none
        public DateTime Installed = DateTime.MinValue; // when Windows last put a driver on it (UTC), MinValue when it doesn't say
        public string Inf = "";
        public string Service = "";
        public int Problem = -1;        // Device Manager's problem code, 0 none, -1 unknown
    }

    // The devices of some setup classes that are there now, with the version, date and maker of their drivers. Read-only:
    // Windows' own list (SetupAPI), no device is opened or woken.
    public static class DriverListNative
    {
        [StructLayout(LayoutKind.Sequential)]
        struct DevInfo { public int Size; public Guid Class; public uint Inst; public IntPtr Reserved; }

        [StructLayout(LayoutKind.Sequential)]
        struct PropKey { public Guid Fmt; public uint Pid; public PropKey(string f, uint p) { Fmt = new Guid(f); Pid = p; } }

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern IntPtr SetupDiGetClassDevsW(ref Guid cls, string enumerator, IntPtr parent, int flags);
        [DllImport("setupapi.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool SetupDiEnumDeviceInfo(IntPtr set, int index, ref DevInfo info);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool SetupDiGetDeviceInstanceIdW(IntPtr set, ref DevInfo info, StringBuilder id, int size, out int need);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool SetupDiGetDevicePropertyW(IntPtr set, ref DevInfo info, ref PropKey key, out uint type, byte[] buf, int size, out int need, int flags);
        [DllImport("setupapi.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);

        const string Dev = "a45c254e-df1c-4efd-8020-67d146a850e0", Drv = "a8b865dd-2e3d-4094-ad97-e593a70c75d6";
        static PropKey KDesc = new PropKey(Dev, 2), KHw = new PropKey(Dev, 3), KService = new PropKey(Dev, 6), KFriendly = new PropKey(Dev, 14),
            KDate = new PropKey(Drv, 2), KVersion = new PropKey(Drv, 3), KInf = new PropKey(Drv, 5), KProvider = new PropKey(Drv, 9),
            KInstalled = new PropKey("83da6326-97a6-4088-9453-a1923f573b29", 100),
            KProblem = new PropKey("4340a6c5-93fa-4706-972c-7b648008a5a7", 3);

        static byte[] Read(IntPtr set, ref DevInfo d, PropKey key, uint wanted, byte[] buf, out int len)
        {
            uint type;
            len = 0;
            int need;
            if (!SetupDiGetDevicePropertyW(set, ref d, ref key, out type, buf, buf.Length, out need, 0))
            {
                if (Marshal.GetLastWin32Error() != 122 || need <= 0 || need > 1048576) return null; // 122: buffer too small
                buf = new byte[need];
                if (!SetupDiGetDevicePropertyW(set, ref d, ref key, out type, buf, buf.Length, out need, 0)) return null;
            }
            if (type != wanted || need > buf.Length) return null;
            len = need;
            return buf;
        }

        // A text, or the first one of a list (DEVPROP_TYPE_STRING 0x12, DEVPROP_TYPE_STRING_LIST 0x2012)
        static string Text(IntPtr set, ref DevInfo d, PropKey key, uint type, byte[] buf)
        {
            int len;
            byte[] b = Read(set, ref d, key, type, buf, out len);
            if (b == null || len < 2) return "";
            string s = Encoding.Unicode.GetString(b, 0, len & ~1);
            int end = s.IndexOf('\0');
            return (end < 0 ? s : s.Substring(0, end)).Trim();
        }

        // classes: setup class GUIDs. Throws nothing for a class that can't be read, it is left out then.
        public static DriverListItem[] Get(string[] classes)
        {
            var list = new List<DriverListItem>();
            var buf = new byte[2048];
            foreach (string c in classes ?? new string[0])
            {
                Guid g;
                if (!Guid.TryParse(c, out g)) continue;
                IntPtr set = SetupDiGetClassDevsW(ref g, null, IntPtr.Zero, 2); // DIGCF_PRESENT
                if (set == new IntPtr(-1)) continue;
                try
                {
                    var d = new DevInfo();
                    d.Size = Marshal.SizeOf(typeof(DevInfo)); // 32 bytes in a 64-bit process
                    for (int i = 0; i < 4096 && SetupDiEnumDeviceInfo(set, i, ref d); i++)
                    {
                        var it = new DriverListItem();
                        it.ClassId = g.ToString("B");
                        int need, len;
                        var id = new StringBuilder(512);
                        if (SetupDiGetDeviceInstanceIdW(set, ref d, id, id.Capacity, out need)) it.Id = id.ToString();
                        it.HardwareId = Text(set, ref d, KHw, 0x2012, buf);
                        it.Name = Text(set, ref d, KFriendly, 0x12, buf);
                        if (it.Name.Length == 0) it.Name = Text(set, ref d, KDesc, 0x12, buf);
                        it.Provider = Text(set, ref d, KProvider, 0x12, buf);
                        it.Version = Text(set, ref d, KVersion, 0x12, buf);
                        it.Inf = Text(set, ref d, KInf, 0x12, buf);
                        it.Service = Text(set, ref d, KService, 0x12, buf);
                        byte[] b = Read(set, ref d, KDate, 0x10, buf, out len); // DEVPROP_TYPE_FILETIME
                        if (b != null && len == 8)
                        {
                            long t = BitConverter.ToInt64(b, 0);
                            if (t > 0 && t < 2650467743999999999L) it.Date = DateTime.FromFileTimeUtc(t);
                        }
                        b = Read(set, ref d, KInstalled, 0x10, buf, out len);
                        if (b != null && len == 8)
                        {
                            long t = BitConverter.ToInt64(b, 0);
                            if (t > 0 && t < 2650467743999999999L) it.Installed = DateTime.FromFileTimeUtc(t);
                        }
                        b = Read(set, ref d, KProblem, 0x07, buf, out len); // DEVPROP_TYPE_UINT32
                        if (b != null && len == 4) it.Problem = BitConverter.ToInt32(b, 0);
                        list.Add(it);
                    }
                }
                finally { SetupDiDestroyDeviceInfoList(set); }
            }
            return list.ToArray();
        }
    }
}

// --- 22. VideoMemoryNative (how much video memory there is, may be used and is in use) ---
namespace ZeroHook
{
    // One graphics adapter's own memory, as Windows shares it out right now. All in bytes, -1 where Windows doesn't say.
    public sealed class ZhVideoMemory
    {
        public long Luid;
        public bool Software;
        public long Dedicated;             // the memory on the graphics card (0: it uses the PC's RAM)
        public long Budget = -1;           // how much of it a program may use now
        public long Reservable = -1;       // half of what Windows leaves to all programs together
        public long SharedBudget = -1;     // the PC's RAM that a program may use beside it; 0 for graphics built into the CPU
        public long Used = -1;             // what all programs together use of it (only when asked for)
    }

    // How much video memory there is, how much a program may use and how much is in use. Read-only.
    public static class VideoMemoryNative
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct AdapterDesc
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string Description;
            public uint VendorId;
            public uint DeviceId;
            public uint SubSysId;
            public uint Revision;
            public UIntPtr DedicatedVideo;
            public UIntPtr DedicatedSystem;
            public UIntPtr SharedSystem;
            public uint LuidLow;
            public int LuidHigh;
            public uint Flags;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct MemoryInfo
        {
            public ulong Budget;
            public ulong Usage;
            public ulong Reservable;
            public ulong Reserved;
        }

        [DllImport("dxgi.dll")]
        static extern int CreateDXGIFactory1(ref Guid id, out IntPtr factory);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
        static extern uint PdhOpenQueryW(IntPtr source, IntPtr user, out IntPtr query);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
        static extern uint PdhAddEnglishCounterW(IntPtr query, string path, IntPtr user, out IntPtr counter);
        [DllImport("pdh.dll")]
        static extern uint PdhCollectQueryData(IntPtr query);
        [DllImport("pdh.dll")]
        static extern uint PdhCloseQuery(IntPtr query);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
        static extern uint PdhGetRawCounterArrayW(IntPtr counter, ref uint size, out uint count, IntPtr buffer);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int QueryInterfaceCall(IntPtr self, ref Guid id, out IntPtr other);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate uint ReleaseCall(IntPtr self);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int EnumAdapters1Call(IntPtr self, uint index, out IntPtr adapter);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int GetDesc1Call(IntPtr self, out AdapterDesc desc);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int QueryMemoryCall(IntPtr self, uint node, int group, out MemoryInfo info);

        // A function of a COM object by its place in the interface
        static T Call<T>(IntPtr self, int slot)
        {
            return (T)(object)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(self), slot * IntPtr.Size), typeof(T));
        }

        static void Release(IntPtr self)
        {
            if (self != IntPtr.Zero) Call<ReleaseCall>(self, 2)(self);
        }

        // Without the memory in use: no counters, a few milliseconds
        public static ZhVideoMemory[] Read()
        {
            var list = new List<ZhVideoMemory>();
            var factoryId = new Guid("770aae78-f26f-4dba-a829-253c83d1b387");   // IDXGIFactory1
            var adapter3Id = new Guid("645967a4-1392-4310-a798-8053ce3e93fd");  // IDXGIAdapter3
            IntPtr factory;
            if (CreateDXGIFactory1(ref factoryId, out factory) != 0) return list.ToArray();
            try
            {
                var next = Call<EnumAdapters1Call>(factory, 12);
                for (uint i = 0u; i < 32u; i++)
                {
                    IntPtr adapter;
                    if (next(factory, i, out adapter) != 0) break;
                    IntPtr adapter3 = IntPtr.Zero;
                    try
                    {
                        AdapterDesc d;
                        if (Call<GetDesc1Call>(adapter, 10)(adapter, out d) != 0) continue;
                        var m = new ZhVideoMemory();
                        m.Luid = ((long)d.LuidHigh << 32) | d.LuidLow;
                        m.Software = (d.Flags & 2u) != 0u;
                        m.Dedicated = (long)d.DedicatedVideo.ToUInt64();
                        if (Call<QueryInterfaceCall>(adapter, 0)(adapter, ref adapter3Id, out adapter3) == 0)
                        {
                            var ask = Call<QueryMemoryCall>(adapter3, 14);
                            MemoryInfo info;
                            if (ask(adapter3, 0u, 0, out info) == 0) { m.Budget = (long)info.Budget; m.Reservable = (long)info.Reservable; }
                            if (ask(adapter3, 0u, 1, out info) == 0) m.SharedBudget = (long)info.Budget;
                        }
                        else adapter3 = IntPtr.Zero;
                        list.Add(m);
                    }
                    finally { Release(adapter3); Release(adapter); }
                }
            }
            finally { Release(factory); }
            return list.ToArray();
        }

        // The same with the memory in use, from Windows' own counter
        public static ZhVideoMemory[] ReadWithUse()
        {
            ZhVideoMemory[] list = Read();
            if (list.Length == 0) return list;
            IntPtr query = IntPtr.Zero, buffer = IntPtr.Zero;
            try
            {
                IntPtr counter;
                uint count, size = 0u;
                if (PdhOpenQueryW(IntPtr.Zero, IntPtr.Zero, out query) != 0u) { query = IntPtr.Zero; return list; }
                if (PdhAddEnglishCounterW(query, "\\GPU Adapter Memory(*)\\Dedicated Usage", IntPtr.Zero, out counter) != 0u) return list;
                if (PdhCollectQueryData(query) != 0u) return list;
                // Asked for with 0 it says how much room it needs
                PdhGetRawCounterArrayW(counter, ref size, out count, IntPtr.Zero);
                if (size == 0u || size > 4194304u) return list;
                buffer = Marshal.AllocHGlobal((int)size);
                if (PdhGetRawCounterArrayW(counter, ref size, out count, buffer) != 0u) return list;
                for (int i = 0; i < (int)count; i++)
                {
                    // PDH_RAW_COUNTER_ITEM: the name, then status (8), time (12) and the value (24); 48 bytes in all
                    IntPtr row = IntPtr.Add(buffer, i * 48);
                    if ((uint)Marshal.ReadInt32(row, 8) > 1u) continue;
                    AddUse(list, Marshal.PtrToStringUni(Marshal.ReadIntPtr(row)), Marshal.ReadInt64(row, 24));
                }
            }
            finally
            {
                if (buffer != IntPtr.Zero) Marshal.FreeHGlobal(buffer);
                if (query != IntPtr.Zero) PdhCloseQuery(query);
            }
            return list;
        }

        // One row of the counter to its adapter. The name is like luid_0x00000000_0x0000D1C2_phys_0
        public static void AddUse(ZhVideoMemory[] list, string name, long bytes)
        {
            if (name == null || bytes < 0L) return;
            foreach (ZhVideoMemory m in list)
            {
                string mine = "luid_0x" + ((uint)(m.Luid >> 32)).ToString("X8") + "_0x" + ((uint)m.Luid).ToString("X8") + "_";
                if (name.StartsWith(mine, StringComparison.OrdinalIgnoreCase)) m.Used = Math.Max(0L, m.Used) + bytes;
            }
        }
    }
}

// --- 23. SessionAccountNative (who is signed in to a Windows session) ---
namespace ZeroHook
{
    // Who is signed in to a Windows session, from Windows' own list of sessions (needs no WMI)
    public static class SessionAccountNative
    {
        [DllImport("wtsapi32.dll", EntryPoint = "WTSQuerySessionInformationW", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool QuerySession(IntPtr server, int session, int what, out IntPtr text, out uint bytes);

        [DllImport("wtsapi32.dll", EntryPoint = "WTSFreeMemory")]
        static extern void FreeText(IntPtr text);

        static string Read(int session, int what)
        {
            IntPtr text;
            uint bytes;
            if (!QuerySession(IntPtr.Zero, session, what, out text, out bytes) || text == IntPtr.Zero) return "";
            try { return Marshal.PtrToStringUni(text) ?? ""; }
            finally { FreeText(text); }
        }

        // DOMAIN\name (the PC's name for a local account), "" when nobody is signed in there or Windows doesn't say
        public static string GetAccount(int session)
        {
            string name = Read(session, 5);     // WTSUserName
            if (name.Length == 0) return "";
            string domain = Read(session, 7);   // WTSDomainName
            return domain.Length == 0 ? name : domain + "\\" + name;
        }
    }
}

// --- 24. GameIconNative (a game's icon for its tile) ---
namespace ZeroHook
{
    // A program's icon in the size that a tile needs: Windows' usual way (ExtractAssociatedIcon) only knows 32 x 32
    public static class GameIconNative
    {
        [DllImport("user32.dll", EntryPoint = "PrivateExtractIconsW", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern uint ExtractIcons(string file, int index, int width, int height, [Out] IntPtr[] icons, [Out] uint[] ids, uint count, uint flags);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool DestroyIcon(IntPtr icon);

        // IntPtr.Zero when the file has no icon there. What it returns has to go to Free.
        public static IntPtr Get(string file, int index, int size)
        {
            IntPtr[] icons = new IntPtr[1];
            uint found = ExtractIcons(file, index, size, size, icons, new uint[1], 1, 0);
            return (found == 0 || found == 0xFFFFFFFF) ? IntPtr.Zero : icons[0];
        }

        static uint At(System.IO.BinaryReader r, long place, int bytes)
        {
            r.BaseStream.Position = place;
            return bytes == 1 ? r.ReadByte() : bytes == 2 ? r.ReadUInt16() : r.ReadUInt32();
        }

        // Where an entry of a resource folder leads to: the one of that kind, or the first one (-1). -1 when there is none.
        static long Entry(System.IO.BinaryReader r, long root, long folder, long kind)
        {
            uint count = Math.Min(256, At(r, folder + 12, 2) + At(r, folder + 14, 2));
            for (uint i = 0; i < count; i++)
                if (kind < 0 || At(r, folder + 16 + 8 * i, 4) == kind) return root + (At(r, folder + 20 + 8 * i, 4) & 0x7FFFFFFF);
            return -1;
        }

        // How wide the biggest picture in a program's first icon is, 0 without one. Windows makes a small one bigger without
        // saying so. Only read from the file, never loaded: a broken file then ends in an error here, not in a crash.
        public static int Biggest(string file)
        {
            using (System.IO.FileStream s = new System.IO.FileStream(file, System.IO.FileMode.Open, System.IO.FileAccess.Read, System.IO.FileShare.ReadWrite | System.IO.FileShare.Delete))
            using (System.IO.BinaryReader r = new System.IO.BinaryReader(s))
            {
                long head = At(r, 0x3C, 4);
                if (At(r, 0, 2) != 0x5A4D || At(r, head, 4) != 0x4550) return 0;
                long address = At(r, head + 24 + (At(r, head + 24, 2) == 0x20B ? 112 : 96) + 16, 4);
                long parts = head + 24 + At(r, head + 20, 2), root = -1;
                uint count = Math.Min(96, At(r, head + 6, 2));
                for (uint i = 0; i < count && address != 0 && root < 0; i++)
                {
                    long start = At(r, parts + 40 * i + 12, 4);
                    if (address >= start && address < start + At(r, parts + 40 * i + 16, 4)) root = address - start + At(r, parts + 40 * i + 20, 4);
                }
                // The kind (14: a group of icons), then its first one, then its first language
                long place = root < 0 ? -1 : Entry(r, root, root, 14);
                for (int i = 0; i < 2 && place >= 0; i++) place = Entry(r, root, place, -1);
                if (place < 0) return 0;
                long group = At(r, place, 4) - address + root;
                uint pictures = Math.Min(64, At(r, group + 4, 2)), most = 0;
                for (uint i = 0; i < pictures; i++)
                {
                    uint wide = At(r, group + 6 + 14 * i, 1);
                    most = Math.Max(most, wide == 0 ? 256 : wide);
                }
                return (int)most;
            }
        }

        public static void Free(IntPtr icon)
        {
            if (icon != IntPtr.Zero) DestroyIcon(icon);
        }
    }
}

// --- 25. WindowsRepairNative (Windows' own repair programs: progress, stop, and what its log says) ---
namespace ZeroHook
{
    // What Windows' servicing log (CBS.log) got while a repair ran. Its lines are in English on every PC.
    public sealed class RepairLog
    {
        public bool Readable;           // everything written since the start could be read
        public int Found = -1, Fixed = -1;   // DISM's own count of damaged and of repaired parts, -1: it gave none
        public bool Verified;           // sfc finished at least one group of files
        public bool InUse;              // a damaged file is in use or needed for the start: Windows replaces it when it restarts
        public bool Committed;          // Windows says that everything it began to repair is repaired
        public int Unrepaired;          // files sfc couldn't repair, each counted once
        public int Repaired;            // files sfc did repair
        public bool OnlyBluetooth;      // ... and they are all among the three that Windows finds damaged on healthy PCs too
        static readonly string[] Bluetooth = new string[] { "bthmodem.sys", "BthA2dp.sys", "BthHfEnum.sys" };
        public string Problem = "";

        // Files that couldn't be repaired and are named by their path. Mostly a line with their component says the same.
        readonly Dictionary<string, string> paths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        // Where the log stood before the start: its first bytes, to know it again after Windows gave it another name
        public sealed class Place { public long Length; public byte[] Head = new byte[0]; public DateTime At; }

        const FileShare All = FileShare.ReadWrite | FileShare.Delete;

        static byte[] Head(FileStream s, long length)
        {
            byte[] b = new byte[(int)Math.Min(512L, length)];
            int at = 0, n;
            s.Position = 0;
            while (at < b.Length && (n = s.Read(b, at, b.Length - at)) > 0) at += n;
            return b;
        }

        public static Place Mark(string folder)
        {
            Place p = new Place();
            p.At = DateTime.Now;
            try
            {
                using (FileStream s = new FileStream(Path.Combine(folder, "CBS.log"), FileMode.Open, FileAccess.Read, All))
                {
                    p.Length = s.Length;
                    p.Head = Head(s, p.Length);
                }
            }
            catch (FileNotFoundException) { }
            catch (DirectoryNotFoundException) { }
            catch { return null; }
            return p;
        }

        static bool Same(byte[] a, byte[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        // Whether this file is the log from the start, whatever its name is now
        static bool Began(string file, Place from)
        {
            try
            {
                using (FileStream s = new FileStream(file, FileMode.Open, FileAccess.Read, All))
                    return from.Length > 0 && s.Length >= from.Length && Same(Head(s, from.Length), from.Head);
            }
            catch { return false; }
        }

        // Only what is new: the log can be hundreds of MB. When it gets too long, Windows calls it CbsPersist_<time>.log and
        // starts a new one; a while later it packs the old one into a .cab, and then this part can't be read any more.
        public static RepairLog Read(string folder, Place from)
        {
            RepairLog r = new RepairLog();
            if (from == null) { r.Problem = "the log couldn't be read before the start"; return r; }
            Dictionary<string, string> bad = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase), good = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                List<string> files = new List<string>();
                string log = Path.Combine(folder, "CBS.log");
                // Still the log from the start: then what was put away is from before the repair
                if (!Began(log, from))
                {
                    string[] away = Directory.GetFiles(folder, "CbsPersist_*.log");
                    Array.Sort(away, StringComparer.OrdinalIgnoreCase);
                    // Windows puts it away when its service starts, which a repair does. Its own time can be hours old then.
                    int first = Array.FindLastIndex(away, delegate(string f) { return Began(f, from); });
                    for (int i = Math.Max(first, 0); i < away.Length; i++)
                        if (first >= 0 || File.GetLastWriteTime(away[i]) >= from.At.AddMinutes(-1)) files.Add(away[i]);
                }
                files.Add(log);
                bool begun = from.Length == 0, later = false;
                foreach (string f in files)
                {
                    // One that is packed at this very moment doesn't keep the others from being read
                    try
                    {
                        using (FileStream s = new FileStream(f, FileMode.Open, FileAccess.Read, All))
                        {
                            bool old = from.Length > 0 && s.Length >= from.Length && Same(Head(s, from.Length), from.Head);
                            if (old) begun = later = true;
                            s.Position = old ? from.Length : 0;
                            // From the log of the start on everything is new. Without it the time of a line decides, with some
                            // seconds of play for a clock that Windows puts right meanwhile.
                            r.Take(s, later ? DateTime.MinValue : from.At.AddSeconds(-10), bad, good);
                        }
                    }
                    catch (Exception e) { begun = false; r.Problem = e.Message; }
                }
                r.Readable = begun;
                if (!begun && r.Problem.Length == 0) r.Problem = "the part of the log from the start of the repair is gone";
            }
            catch (Exception e) { r.Problem = e.Message; }
            r.Unrepaired = bad.Count;
            // A file can be in both lists (sfc goes over them twice). Then the careful answer counts.
            HashSet<string> left = new HashSet<string>(bad.Values, StringComparer.OrdinalIgnoreCase);
            foreach (string f in r.paths.Values) if (!left.Contains(f)) r.Unrepaired++;
            left.UnionWith(r.paths.Values);
            r.OnlyBluetooth = true;
            foreach (string f in good.Values)
            {
                if (left.Contains(f)) continue;
                r.Repaired++;
                if (!Array.Exists(Bluetooth, delegate(string b) { return b.Equals(f, StringComparison.OrdinalIgnoreCase); })) r.OnlyBluetooth = false;
            }
            if (r.Repaired == 0 || r.Unrepaired > 0) r.OnlyBluetooth = false;
            return r;
        }

        void Take(FileStream s, DateTime since, Dictionary<string, string> bad, Dictionary<string, string> good)
        {
            StreamReader t = new StreamReader(s, Encoding.UTF8, true, 65536);
            string line;
            bool counts = since == DateTime.MinValue;
            while ((line = t.ReadLine()) != null)
            {
                if (!counts)
                {
                    // Lines from before the start in a file that wasn't seen then
                    DateTime at;
                    if (line.Length < 19 || !DateTime.TryParseExact(line.Substring(0, 19), "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out at) || at < since) continue;
                    counts = true;
                }
                int sr = line.IndexOf("[SR] ", StringComparison.Ordinal);
                if (sr >= 0) { Sfc(line.Substring(sr + 5), bad, good); continue; }
                // sfc checks the files of Windows' own drivers too, and its lines for them have another tag
                sr = line.IndexOf("[Pnp] ", StringComparison.Ordinal);
                if (sr >= 0) { Sfc(line.Substring(sr + 6), bad, good); continue; }
                int n = Number(line, "Total Detected Corruption:");
                if (n >= 0) { Found = n; continue; }
                n = Number(line, "Total Repaired Corruption:");
                if (n >= 0) Fixed = n;
            }
        }

        static string Leaf(string path) { return path.Substring(path.LastIndexOf('\\') + 1); }

        static int Number(string line, string name)
        {
            int at = line.IndexOf(name, StringComparison.Ordinal), n;
            if (at < 0) return -1;
            return int.TryParse(line.Substring(at + name.Length).Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out n) ? n : -1;
        }

        // What a sentence with this start names, up to these words; null for any other sentence. Windows writes a path in one
        // piece, or its folder and name each with the length in front, in double quotes (older) or single ones:
        // [l:21]'\??\C:\Windows\inf'\[l:9]'netnb.inf'. A file has the same name here in every sentence.
        static string Named(string say, string start, string until)
        {
            if (!say.StartsWith(start, StringComparison.Ordinal)) return null;
            int end = until == null ? -1 : say.LastIndexOf(until, StringComparison.Ordinal), at;
            string s = end > start.Length ? say.Substring(start.Length, end - start.Length) : say.Substring(start.Length);
            while ((at = s.IndexOf("[l:", StringComparison.Ordinal)) >= 0 || (at = s.IndexOf("[ml:", StringComparison.Ordinal)) >= 0)
            {
                int close = s.IndexOf(']', at);
                if (close < 0) break;
                s = s.Remove(at, close - at + 1);
            }
            return s.Replace("\"", "").Replace("'", "").Replace("\\\\", "\\").Replace("\\??\\", "").Trim();
        }

        void Sfc(string say, Dictionary<string, string> bad, Dictionary<string, string> good)
        {
            if (say.StartsWith("Verify complete", StringComparison.Ordinal)) { Verified = true; return; }
            if (say.StartsWith("Verify and Repair Transaction completed", StringComparison.Ordinal)) { Committed = true; return; }
            if (say.StartsWith("Unable to complete Verify and Repair transaction", StringComparison.Ordinal) || say.StartsWith("Cannot commit interactively", StringComparison.Ordinal)) { InUse = true; return; }
            string name = Named(say, "Cannot repair member file ", " in the store");
            if (name != null)
            {
                // The file, " of " and its component
                int of = name.LastIndexOf(" of ", StringComparison.Ordinal);
                bad[name] = Leaf(of > 0 ? name.Substring(0, of) : name);
                return;
            }
            // The list of a component's files is damaged itself or gone, so nobody knows whether they are in order
            name = Named(say, "Cannot verify component files for ", ", manifest is damaged") ?? Named(say, "Component not found: ", null);
            if (name != null) { bad[name] = name; return; }
            name = Named(say, "Could not reproject corrupted file ", "; source file") ?? Named(say, "Unable to repair ", null);
            if (name != null) { paths[name] = Leaf(name); return; }
            // A driver's file: the first sentence for each damaged one, the second only when it is repaired
            name = Named(say, "Corrupt file: ", null);
            if (name != null) { paths[name] = Leaf(name); return; }
            name = Named(say, "Repaired file: ", null);
            if (name != null) { paths.Remove(name); good[name] = Leaf(name); return; }
            name = Named(say, "Repairing corrupted file ", " from ") ?? Named(say, "Repairing file ", " from ") ?? Named(say, "Repaired file ", " by copying ") ?? Named(say, "Recovered manifest from backup for ", null);
            if (name != null) good[name] = Leaf(name);
        }
    }

    // One of Windows' own repair programs, without a window: how far it is, its exit code and what its log got. The PC stays
    // awake while it runs. It is in a job object, so Windows ends it as well when ZeroHook ends in any way.
    public sealed class RepairRun
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Limits
        {
            public long ProcessTime, JobTime;
            public uint Flags;
            public UIntPtr MinSet, MaxSet;
            public uint Active;
            public UIntPtr Affinity;
            public uint Priority, Scheduling;
            public ulong ReadOps, WriteOps, OtherOps, ReadBytes, WriteBytes, OtherBytes;
            public UIntPtr ProcessMemory, JobMemory, PeakProcess, PeakJob;
        }
        delegate bool KeyHandler(uint what);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr CreateJobObjectW(IntPtr security, string name);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool SetInformationJobObject(IntPtr job, int what, ref Limits limits, int size);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);
        [DllImport("kernel32.dll")] static extern bool TerminateJobObject(IntPtr job, uint code);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
        [DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint flags);
        [DllImport("kernel32.dll")] static extern uint GetOEMCP();
        [DllImport("kernel32.dll")] static extern IntPtr GetConsoleWindow();
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool AttachConsole(int process);
        [DllImport("kernel32.dll")] static extern bool FreeConsole();
        [DllImport("kernel32.dll")] static extern bool SetConsoleCtrlHandler(KeyHandler handler, bool add);
        [DllImport("kernel32.dll")] static extern bool GenerateConsoleCtrlEvent(uint what, uint group);
        [DllImport("kernel32.dll")] static extern IntPtr GetStdHandle(int which);
        [DllImport("kernel32.dll")] static extern bool SetStdHandle(int which, IntPtr handle);

        // Kept for good: Windows can still call it after the console is gone
        static readonly KeyHandler Swallow = delegate(uint what) { return true; };

        readonly string program, arguments, folder;
        readonly bool wide;
        readonly object gate = new object();
        readonly ManualResetEvent gone = new ManualResetEvent(false);
        Process process;
        IntPtr job = IntPtr.Zero;
        string tail = "", said = "";
        volatile int tenths = -1;
        volatile bool ended, stopAsked, killed;

        public int Percent { get { int t = tenths; return t < 0 ? -1 : t / 10; } }    // -1: it gave none
        public bool Ended { get { return ended; } }
        public bool StopAsked { get { return stopAsked; } }
        public bool Killed { get { return killed; } }       // it didn't end by itself after the stop
        public bool Started;
        public int ExitCode;
        public string Error = "";
        public string Said { get { return said; } }         // its last lines, in Windows' language
        public RepairLog Log = new RepairLog();

        // unicode: sfc writes its output as UTF-16, DISM in the console's code page
        public RepairRun(string file, string args, bool unicode, string logFolder)
        {
            program = file; arguments = args; wide = unicode; folder = logFolder;
        }

        public void Start()
        {
            Thread t = new Thread(Work);
            t.IsBackground = true;
            t.Name = "ZeroHook Windows repair";
            t.Start();
        }

        void Work()
        {
            // ES_CONTINUOUS | ES_SYSTEM_REQUIRED: the PC stays awake, the screen may go off. Windows ends it with this thread.
            SetThreadExecutionState(0x80000001u);
            try
            {
                RepairLog.Place from = RepairLog.Mark(folder);
                Run();
                if (Started)
                {
                    // The last lines can reach the log a moment later, and another program can hold it for a moment: read twice
                    // at least, because a line that is missing here would turn "couldn't repair" into "nothing damaged"
                    for (int i = 0; i < 4; i++)
                    {
                        Log = RepairLog.Read(folder, from);
                        if (stopAsked || (i > 0 && Log.Readable && (Log.Verified || Log.Found >= 0))) break;
                        Thread.Sleep(700);
                    }
                }
            }
            catch (Exception e) { Error = e.Message; }
            finally
            {
                lock (gate)
                {
                    if (job != IntPtr.Zero) { CloseHandle(job); job = IntPtr.Zero; }
                    if (process != null) { process.Dispose(); process = null; }
                }
                SetThreadExecutionState(0x80000000u);
                ended = true;
                gone.Set();
            }
        }

        void Run()
        {
            ProcessStartInfo i = new ProcessStartInfo(program, arguments);
            i.UseShellExecute = false;
            i.CreateNoWindow = true;
            i.RedirectStandardOutput = true;
            i.WorkingDirectory = Environment.SystemDirectory;
            i.StandardOutputEncoding = wide ? Encoding.Unicode : ConsoleText();
            Process p;
            lock (gate)
            {
                if (stopAsked) return;
                job = CreateJobObjectW(IntPtr.Zero, null);
                Limits l = new Limits();
                l.Flags = 0x2000;   // JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
                if (job == IntPtr.Zero || !SetInformationJobObject(job, 9, ref l, Marshal.SizeOf(typeof(Limits)))) throw new Win32Exception();
                p = process = Process.Start(i);
                if (!AssignProcessToJobObject(job, p.Handle))
                {
                    int why = Marshal.GetLastWin32Error();
                    // It can have ended already, and then there is nothing to hold
                    if (!p.HasExited) { try { p.Kill(); } catch { } throw new Win32Exception(why); }
                }
                Started = true;
            }
            Thread reader = new Thread(delegate() { try { ReadOutput(p.StandardOutput); } catch { } });
            reader.IsBackground = true;
            reader.Start();
            p.WaitForExit();
            // A helper of DISM can hold the other end of the output a little longer
            reader.Join(3000);
            ExitCode = p.ExitCode;
        }

        // The code page of the console, which is the PC's own and not the signed-in account's language
        static Encoding ConsoleText()
        {
            try { return Encoding.GetEncoding((int)GetOEMCP()); } catch { return Encoding.Default; }
        }

        void ReadOutput(StreamReader from)
        {
            char[] b = new char[256];
            int n;
            while ((n = from.Read(b, 0, b.Length)) > 0) Hear(new string(b, 0, n));
        }

        // The number at a percent sign: before it, or behind it in Turkish and some other languages
        void Hear(string text)
        {
            string t = tail + text;
            for (int at = t.IndexOf('%'); at >= 0; at = t.IndexOf('%', at + 1))
            {
                int e = at - 1;
                while (e >= 0 && (t[e] == ' ' || t[e] == '\u00A0' || t[e] == '\u202F')) e--;
                int s = e;
                while (s >= 0 && e - s < 5 && (Digit(t[s]) || t[s] == '.' || t[s] == ',')) s--;
                string number = t.Substring(s + 1, e - s);
                if (number.Length == 0)
                {
                    s = e = at + 1;
                    while (s < t.Length && (t[s] == ' ' || t[s] == '\u00A0' || t[s] == '\u202F')) e = ++s;
                    while (e < t.Length && e - s < 5 && (Digit(t[e]) || t[e] == '.' || t[e] == ',')) e++;
                    // Its end may still be on the way
                    if (e == t.Length) continue;
                    number = t.Substring(s, e - s);
                }
                double v;
                if (double.TryParse(number.Trim('.', ',').Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out v) && v <= 100.0)
                    tenths = Math.Max(tenths, (int)Math.Round(v * 10.0));
            }
            tail = t.Length > 40 ? t.Substring(t.Length - 40) : t;
            string all = said + text;
            said = all.Length > 1500 ? all.Substring(all.Length - 1500) : all;
        }

        static bool Digit(char c) { return c >= '0' && c <= '9'; }

        // Ctrl+C first, as in a console window: DISM and sfc then end by themselves. After patience they are ended.
        public void Stop(int patience)
        {
            if (stopAsked) return;
            stopAsked = true;
            Thread t = new Thread(delegate() { try { StopNow(patience); } catch { } });
            t.IsBackground = true;
            t.Start();
        }

        // ZeroHook or Windows closes: comes back once it has ended
        public void End(int patience)
        {
            // After Stop it has its Ctrl+C already: a second one would only get in the way of the first
            if (stopAsked) { gone.WaitOne(patience); patience = 0; }
            stopAsked = true;
            StopNow(patience);
            gone.WaitOne(2000);
        }

        void StopNow(int patience)
        {
            int id = 0;
            lock (gate) { try { if (process != null && !process.HasExited) id = process.Id; } catch { } }
            if (id != 0 && patience > 0 && PressCtrlC(id, patience)) return;
            lock (gate)
            {
                if (job == IntPtr.Zero || ended) return;
                killed = true;
                TerminateJobObject(job, 1223);   // ERROR_CANCELLED
            }
        }

        // True when the program has ended after it
        bool PressCtrlC(int id, int patience)
        {
            // Started from a console: a process has only one, and ZeroHook's own must stay
            if (GetConsoleWindow() != IntPtr.Zero) return false;
            IntPtr a = GetStdHandle(-10), b = GetStdHandle(-11), c = GetStdHandle(-12);
            bool over = false;
            try
            {
                if (!AttachConsole(id)) return false;
                try
                {
                    // ZeroHook is at the same console now and gets this Ctrl+C as well, which would end it without an answer of
                    // its own. Only from here on: joining a console forgets the answers from before.
                    if (SetConsoleCtrlHandler(Swallow, true) && GenerateConsoleCtrlEvent(0, 0)) over = gone.WaitOne(patience);
                }
                finally { FreeConsole(); }
            }
            finally
            {
                SetStdHandle(-10, a); SetStdHandle(-11, b); SetStdHandle(-12, c);
            }
            return over;
        }
    }
}

// --- End ---
