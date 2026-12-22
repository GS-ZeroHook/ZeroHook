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
        public static int GetForegroundPid() {
            int pid = 0;
            IntPtr hwnd = GetForegroundWindow();
            if (hwnd == IntPtr.Zero) return 0;
            uint tid = GetWindowThreadProcessId(hwnd, out pid);
            return tid != 0 ? pid : 0;
        }
    }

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
        public bool IsKeyboard;                 // a keyboard's extra mouse interface (mouse keys, macros), not a real mouse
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
            var map = new Dictionary<string, List<int[]>>(StringComparer.OrdinalIgnoreCase);
            try
            {
                const uint QDC_ONLY_ACTIVE_PATHS = 2;
                const int ERROR_INSUFFICIENT_BUFFER = 122;
                DISPLAYCONFIG_PATH_INFO[] paths = null;
                uint np = 0, nm = 0;
                for (int attempt = 0; attempt < 2; attempt++)
                {
                    if (GetDisplayConfigBufferSizes(QDC_ONLY_ACTIVE_PATHS, out np, out nm) != 0 || np == 0) return map;
                    paths = new DISPLAYCONFIG_PATH_INFO[np];
                    var modes = new DISPLAYCONFIG_MODE_INFO[nm];
                    int rc = QueryDisplayConfig(QDC_ONLY_ACTIVE_PATHS, ref np, paths, ref nm, modes, IntPtr.Zero);
                    if (rc == 0) break;
                    paths = null;
                    if (rc != ERROR_INSUFFICIENT_BUFFER) return map;
                }
                if (paths == null) return map;
                uint srcSize = (uint)Marshal.SizeOf(typeof(DISPLAYCONFIG_SOURCE_DEVICE_NAME));
                uint prefSize = (uint)Marshal.SizeOf(typeof(DISPLAYCONFIG_TARGET_PREFERRED_MODE));
                for (uint i = 0; i < np; i++)
                {
                    var src = new DISPLAYCONFIG_SOURCE_DEVICE_NAME();
                    src.header.type = 1; // DISPLAYCONFIG_DEVICE_INFO_GET_SOURCE_NAME
                    src.header.size = srcSize;
                    src.header.adapterId = paths[i].sourceInfo.adapterId;
                    src.header.id = paths[i].sourceInfo.id;
                    if (DisplayConfigGetDeviceInfo(ref src) != 0 || string.IsNullOrEmpty(src.viewGdiDeviceName)) continue;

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

        static readonly Guid GUID_PCI_DEVPROP = new Guid("3ab22e31-8264-4b4e-9af5-a8d2d8e33e62");
        static readonly Guid GUID_DEVCLASS_SCSIADAPTER = new Guid("4d36e97b-e325-11ce-bfc1-08002be10318");
        static readonly Guid GUID_DEVCLASS_USB = new Guid("36fc9e60-c465-11cf-8056-444553540000");
        static readonly Guid GUID_DEVCLASS_HIDCLASS = new Guid("745a17a0-74d3-11d0-b6fe-00a0c90f57da");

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
                            if (string.IsNullOrEmpty(bestName) &&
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
                                p.IsKeyboard = (tag == "Mouse" && !isBt && ownUsbInst != 0 && IsBootKeyboardWithoutBootMouse(ownUsbInst));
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

        // --- Active Power Plan AC Core Parking values via powrprof.dll (no child process) ---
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
                uint v0 = 0, v1 = 0;
                if (PowerReadACValueIndex(IntPtr.Zero, ref sch, ref sub, ref c0, out v0) == 0) info.MinCoresAc = (int)v0;
                if (PowerReadACValueIndex(IntPtr.Zero, ref sch, ref sub, ref c1, out v1) == 0) info.MinCores1Ac = (int)v1;
                info.Ok = (info.MinCoresAc >= 0 || info.MinCores1Ac >= 0);
            }
            catch { }
            finally
            {
                if (pGuid != IntPtr.Zero) LocalFree(pGuid);
            }
            return info;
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

        static T GetNvFn<T>(uint id) where T : class
        {
            IntPtr p = NvQueryInterface(id);
            return p == IntPtr.Zero ? null : (T)(object)Marshal.GetDelegateForFunctionPointer(p, typeof(T));
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void QueryNvidiaVrr(GpuVrrInfo info)
        {
            try
            {
                NvInitDel nvInit = GetNvFn<NvInitDel>(0x0150E828u);
                NvUnloadDel nvUnload = GetNvFn<NvUnloadDel>(0xD22BDD7Eu);
                NvGetPriDispDel getPri = GetNvFn<NvGetPriDispDel>(0x1E9D8A31u);
                NvGetMonCapsDel getCaps = GetNvFn<NvGetMonCapsDel>(0x3B05C7E1u);
                if (nvInit == null || getPri == null || getCaps == null) return;
                if (nvInit() != 0) return;
                try
                {
                    uint priId = 0;
                    if (getPri(out priId) != 0 || priId == 0) return;

                    byte[] cbuf = new byte[68];
                    BitConverter.GetBytes((uint)(68u | (1u << 16))).CopyTo(cbuf, 0);
                    BitConverter.GetBytes((ushort)68).CopyTo(cbuf, 4);
                    BitConverter.GetBytes((uint)0x1002u).CopyTo(cbuf, 8); // NV_MONITOR_CAPS_TYPE_GENERIC
                    if (getCaps(priId, cbuf) != 0 || (cbuf[16] & 0x01) == 0) return;

                    byte flags = cbuf[17];
                    bool suppVrr = (flags & 0x01) != 0;
                    bool isTrue = (flags & 0x04) != 0;
                    bool curVrr = (flags & 0x10) != 0;

                    int vrrMode = -1;
                    if (curVrr)
                    {
                        NvCreateSessDel createSess = GetNvFn<NvCreateSessDel>(0x0694D52Eu);
                        NvDestroySessDel destroySess = GetNvFn<NvDestroySessDel>(0xDAD9CFF8u);
                        NvLoadSettDel loadSett = GetNvFn<NvLoadSettDel>(0x375DBD6Bu);
                        NvGetBaseProfDel getBase = GetNvFn<NvGetBaseProfDel>(0xDA8466A0u);
                        NvGetSettDel getSett = GetNvFn<NvGetSettDel>(0x73BF8338u);
                        if (createSess != null && destroySess != null && loadSett != null && getBase != null && getSett != null)
                        {
                            IntPtr hSess = IntPtr.Zero;
                            if (createSess(out hSess) == 0 && hSess != IntPtr.Zero)
                            {
                                try
                                {
                                    IntPtr hProf = IntPtr.Zero;
                                    if (loadSett(hSess) == 0 && getBase(hSess, out hProf) == 0 && hProf != IntPtr.Zero)
                                    {
                                        byte[] sbuf = new byte[12320];
                                        BitConverter.GetBytes((uint)0x00013020u).CopyTo(sbuf, 0); // NVDRS_SETTING_VER1
                                        int rG = getSett(hSess, hProf, 0x1194F158u, sbuf); // VRR_MODE_ID
                                        if (rG != 0)
                                        {
                                            Array.Clear(sbuf, 0, sbuf.Length);
                                            BitConverter.GetBytes((uint)0x00013020u).CopyTo(sbuf, 0);
                                            rG = getSett(hSess, hProf, 0x1094F1F7u, sbuf); // VRRREQUESTSTATE_ID
                                        }
                                        if (rG == 0)
                                        {
                                            vrrMode = (int)BitConverter.ToUInt32(sbuf, 8220);
                                        }
                                    }
                                }
                                finally
                                {
                                    destroySess(hSess);
                                }
                            }
                        }
                    }

                    info.Detected = true;
                    info.Vendor = "NVIDIA";
                    info.IsTrueGsync = isTrue;
                    info.TechName = isTrue ? "G-SYNC" : "G-SYNC Compatible";
                    info.MonitorSupportsVrr = suppVrr;
                    info.NvVrrMode = vrrMode;
                    info.ActiveOnPrimary = curVrr && (vrrMode != 0);
                }
                finally
                {
                    if (nvUnload != null) nvUnload();
                }
            }
            catch { }
        }

        // One of the driver's settings: the number it has now, and whether that is the driver's own default. The driver is
        // asked for its default, because it changes between versions. Null: the driver doesn't know the setting.
        static uint? ReadNvSetting(NvGetSettDel getSett, NvEnumValuesDel getValues, IntPtr hSess, IntPtr hProf, uint id, out bool isDefault)
        {
            isDefault = false;
            byte[] sbuf = new byte[12320];
            BitConverter.GetBytes((uint)0x00013020u).CopyTo(sbuf, 0); // NVDRS_SETTING_VER1
            int rc = getSett(hSess, hProf, id, sbuf);
            if (rc == 0) return BitConverter.ToUInt32(sbuf, 8220);
            if (rc != -160 || getValues == null) return null; // NVAPI_SETTING_NOT_FOUND: nobody changed it
            byte[] vbuf = new byte[12 + 101 * 4100]; // NVDRS_SETTING_VALUES: three numbers, the default, 100 values
            BitConverter.GetBytes((uint)vbuf.Length | 0x10000u).CopyTo(vbuf, 0);
            uint count = 100;
            if (getValues(id, ref count, vbuf) != 0) return null;
            isDefault = true;
            return BitConverter.ToUInt32(vbuf, 12);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void QueryNvidiaShaderCache(NvShaderCacheInfo info)
        {
            try
            {
                NvInitDel nvInit = GetNvFn<NvInitDel>(0x0150E828u);
                NvUnloadDel nvUnload = GetNvFn<NvUnloadDel>(0xD22BDD7Eu);
                NvCreateSessDel createSess = GetNvFn<NvCreateSessDel>(0x0694D52Eu);
                NvDestroySessDel destroySess = GetNvFn<NvDestroySessDel>(0xDAD9CFF8u);
                NvLoadSettDel loadSett = GetNvFn<NvLoadSettDel>(0x375DBD6Bu);
                NvGetBaseProfDel getGlobal = GetNvFn<NvGetBaseProfDel>(0x617BFF9Fu); // NvAPI_DRS_GetCurrentGlobalProfile
                NvGetBaseProfDel getBase = GetNvFn<NvGetBaseProfDel>(0xDA8466A0u);
                NvGetSettDel getSett = GetNvFn<NvGetSettDel>(0x73BF8338u);
                NvEnumValuesDel getValues = GetNvFn<NvEnumValuesDel>(0x2EC39F90u); // NvAPI_DRS_EnumAvailableSettingValues
                if (nvInit == null || createSess == null || destroySess == null || loadSett == null || getBase == null || getSett == null) return;
                if (nvInit() != 0) return;
                try
                {
                    IntPtr hSess = IntPtr.Zero;
                    if (createSess(out hSess) != 0 || hSess == IntPtr.Zero) return;
                    try
                    {
                        if (loadSett(hSess) != 0) return;
                        IntPtr hProf = IntPtr.Zero;
                        if (getGlobal == null || getGlobal(hSess, out hProf) != 0) hProf = IntPtr.Zero;
                        if (hProf == IntPtr.Zero && (getBase(hSess, out hProf) != 0 || hProf == IntPtr.Zero)) return;
                        bool defOn, defSize;
                        uint? on = ReadNvSetting(getSett, getValues, hSess, hProf, 0x00198FFFu, out defOn); // PS_SHADERDISKCACHE
                        if (on == null) return;
                        uint? size = ReadNvSetting(getSett, getValues, hSess, hProf, 0x00AC8497u, out defSize); // PS_SHADERDISKCACHE_MAX_SIZE, in MB
                        info.On = (on.Value != 0 && (size == null || size.Value != 0 || defSize)); // a size of 0 that somebody set: "Disabled"
                        info.IsDefaultSize = defSize;
                        info.LimitMb = (size == null) ? 0L : (size.Value == 0xFFFFFFFFu ? -1L : (long)size.Value);
                        info.Read = true;
                    }
                    finally
                    {
                        destroySess(hSess);
                    }
                }
                finally
                {
                    if (nvUnload != null) nvUnload();
                }
            }
            catch { }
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
            if (pObj == IntPtr.Zero) return null;
            IntPtr vtbl = Marshal.ReadIntPtr(pObj);
            if (vtbl == IntPtr.Zero) return null;
            IntPtr fn = Marshal.ReadIntPtr(vtbl, slot * IntPtr.Size);
            return fn == IntPtr.Zero ? null : (T)(object)Marshal.GetDelegateForFunctionPointer(fn, typeof(T));
        }

        static void AdlxReleaseObj(IntPtr pObj)
        {
            if (pObj == IntPtr.Zero) return;
            try
            {
                AdlxReleaseDel rel = GetVtblFn<AdlxReleaseDel>(pObj, 1);
                if (rel != null) rel(pObj);
            }
            catch { }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void QueryAmdVrr(GpuVrrInfo info, int priW, int priH, int priHz)
        {
            bool initialized = false;
            try
            {
                ulong ver = 0;
                if (AdlxQueryFullVersion(out ver) != 0) return;
                // Hardcoded vtable slots below match the ADLX 1.x ABI only (major version in bits 48..63)
                ulong majorVer = (ver >> 48) & 0xFFFFUL;
                if (majorVer != 1UL) return;
                IntPtr pSys = IntPtr.Zero;
                if (AdlxInitialize(ver, out pSys) != 0 || pSys == IntPtr.Zero) return;
                initialized = true;

                IntPtr pDispSvc = IntPtr.Zero;
                IntPtr pDispList = IntPtr.Zero;
                try
                {
                    AdlxGetDispSvcDel getSvc = GetVtblFn<AdlxGetDispSvcDel>(pSys, 3); // IADLXSystemVtbl::GetDisplaysServices
                    if (getSvc == null || getSvc(pSys, out pDispSvc) != 0 || pDispSvc == IntPtr.Zero) return;

                    AdlxGetDisplaysDel getDisps = GetVtblFn<AdlxGetDisplaysDel>(pDispSvc, 4); // IADLXDisplayServicesVtbl::GetDisplays
                    AdlxGetFreeSyncDel getFs = GetVtblFn<AdlxGetFreeSyncDel>(pDispSvc, 9); // IADLXDisplayServicesVtbl::GetFreeSync
                    if (getDisps == null || getFs == null) return;
                    if (getDisps(pDispSvc, out pDispList) != 0 || pDispList == IntPtr.Zero) return;

                    AdlxListUIntDel getBegin = GetVtblFn<AdlxListUIntDel>(pDispList, 5); // Begin
                    AdlxListUIntDel getEnd = GetVtblFn<AdlxListUIntDel>(pDispList, 6); // End
                    AdlxListAtDel getAt = GetVtblFn<AdlxListAtDel>(pDispList, 11); // At_DisplayList
                    if (getBegin == null || getEnd == null || getAt == null) return;

                    uint beg = getBegin(pDispList);
                    uint end = getEnd(pDispList);
                    if (end < beg) return;
                    uint dispCount = end - beg;
                    if (dispCount > 32u) dispCount = 32u;

                    bool priMatched = false, priSupp = false, priEn = false;
                    bool resMatched = false, resSupp = false, resEn = false;
                    bool anySupp = false, anyEn = false;
                    int validCount = 0;

                    for (uint dIdx = 0; dIdx < dispCount; dIdx++)
                    {
                        uint i = beg + dIdx;
                        IntPtr pDisp = IntPtr.Zero;
                        if (getAt(pDispList, i, out pDisp) != 0 || pDisp == IntPtr.Zero) continue;
                        try
                        {
                            int dw = 0, dh = 0;
                            double dhz = 0;
                            AdlxDispResDel getRes = GetVtblFn<AdlxDispResDel>(pDisp, 8);
                            AdlxDispHzDel getHz = GetVtblFn<AdlxDispHzDel>(pDisp, 9);
                            if (getRes != null) getRes(pDisp, out dw, out dh);
                            if (getHz != null) getHz(pDisp, out dhz);

                            IntPtr pFs = IntPtr.Zero;
                            if (getFs(pDispSvc, pDisp, out pFs) == 0 && pFs != IntPtr.Zero)
                            {
                                try
                                {
                                    AdlxFsBoolDel isSuppFn = GetVtblFn<AdlxFsBoolDel>(pFs, 3);
                                    AdlxFsBoolDel isEnFn = GetVtblFn<AdlxFsBoolDel>(pFs, 4);
                                    byte bSupp = 0, bEn = 0;
                                    if (isSuppFn != null && isSuppFn(pFs, out bSupp) == 0)
                                    {
                                        bool supp = (bSupp != 0);
                                        bool en = false;
                                        if (supp && isEnFn != null && isEnFn(pFs, out bEn) == 0) en = (bEn != 0);
                                        validCount++;
                                        if (supp) anySupp = true;
                                        if (supp && en) anyEn = true;
                                        if (priW > 0 && dw == priW && dh == priH)
                                        {
                                            if (priHz > 0 && Math.Abs(dhz - priHz) < 2.0 && !priMatched)
                                            {
                                                priMatched = true; priSupp = supp; priEn = en;
                                            }
                                            else if (!resMatched)
                                            {
                                                resMatched = true; resSupp = supp; resEn = en;
                                            }
                                        }
                                    }
                                }
                                finally
                                {
                                    AdlxReleaseObj(pFs);
                                }
                            }
                        }
                        finally
                        {
                            AdlxReleaseObj(pDisp);
                        }
                    }

                    if (validCount > 0)
                    {
                        bool finalSupp = priMatched ? priSupp : (resMatched ? resSupp : anySupp);
                        bool finalEn = priMatched ? priEn : (resMatched ? resEn : anyEn);
                        info.Detected = true;
                        info.Vendor = "AMD";
                        info.TechName = "FreeSync";
                        info.MonitorSupportsVrr = finalSupp;
                        info.ActiveOnPrimary = finalSupp && finalEn;
                    }
                }
                finally
                {
                    AdlxReleaseObj(pDispList);
                    AdlxReleaseObj(pDispSvc);
                }
            }
            catch { }
            finally
            {
                if (initialized)
                {
                    try { AdlxTerminate(); } catch { }
                }
            }
        }

        private static readonly object _vrrSync = new object();

        public static GpuVrrInfo GetGpuVrrStatus()
        {
            GpuVrrInfo info = new GpuVrrInfo();
            info.Detected = false;
            info.Vendor = "";
            info.TechName = "";
            info.NvVrrMode = -1;
            if (IntPtr.Size != 8) return info;

            string priDevId = "";
            int priW = 0, priH = 0, priHz = 0;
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
                    priW = 0; priH = 0; priHz = 0;
                    DEVMODE cur = new DEVMODE();
                    cur.dmSize = (short)Marshal.SizeOf(cur);
                    if (EnumDisplaySettings(dd.DeviceName, -1, ref cur))
                    {
                        bool rot90 = ((cur.dmFields & 0x80) != 0) && (cur.dmDisplayOrientation == 1 || cur.dmDisplayOrientation == 3);
                        priW = rot90 ? cur.dmPelsHeight : cur.dmPelsWidth;
                        priH = rot90 ? cur.dmPelsWidth : cur.dmPelsHeight;
                        priHz = cur.dmDisplayFrequency;
                    }
                    if (isPri) break;
                }
            }

            lock (_vrrSync)
            {
                if (priDevId.IndexOf("VEN_10DE", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    if (File.Exists(Path.Combine(Environment.SystemDirectory, "nvapi64.dll")))
                        QueryNvidiaVrr(info);
                }
                else if (priDevId.IndexOf("VEN_1002", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    if (File.Exists(Path.Combine(Environment.SystemDirectory, "amdadlx64.dll")))
                        QueryAmdVrr(info, priW, priH, priHz);
                }
            }
            return info;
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
        public int GcSkipped;
        public int GcOver500;
        public bool EcoQosDisabled;
        public ZhDpcTimerSpike[] WorstStalls;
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

        public static void Start(int seconds)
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
                Thread w = new Thread(delegate() { Run(seconds); });
                w.IsBackground = true;
                worker = w;
                try { w.Start(); }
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
            return res;
        }

        static void Run(int seconds)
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
                double timerResMs = 0.0;
                try
                {
                    uint tMax, tMin, tCur;
                    if (NtQueryTimerResolution(out tMax, out tMin, out tCur) == 0 && tCur > 0)
                        timerResMs = tCur / 10000.0;
                }
                catch { }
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
                long first = Stopwatch.GetTimestamp();
                long stop = first + (long)seconds * freq;
                long lastEnd = first;
                int n = 0;
                while (n < max && !cancelFlag)
                {
                    int c0 = GC.CollectionCount(0);
                    int c1 = GC.CollectionCount(1);
                    int c2 = GC.CollectionCount(2);
                    long s = Stopwatch.GetTimestamp();
                    if (s >= stop) break;
                    if (!SetWaitableTimer(timer, ref due, 0, IntPtr.Zero, IntPtr.Zero, false)) break;
                    if (WaitForSingleObject(timer, 5000u) != 0u) break;
                    long e = Stopwatch.GetTimestamp();
                    late[n] = (e - s) * 1000000.0 / freq - 1250.0;
                    gc[n] = GC.CollectionCount(0) != c0 || GC.CollectionCount(1) != c1 || GC.CollectionCount(2) != c2;
                    atSec[n] = (s - first) / (double)freq;
                    lastEnd = e;
                    n++;
                }
                if (n > 0)
                {
                    Interlocked.Exchange(ref windowStartQpc, first);
                    Interlocked.Exchange(ref windowEndQpc, lastEnd);
                }

                ZhDpcTimerResult summary = Summarize(late, gc, atSec, n, hiRes, timerResMs);
                summary.EcoQosDisabled = ecoQosDisabled;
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
        public string TopCpus;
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
            ZhEtlParseResult res = new ZhEtlParseResult();
            res.TopDpc = new ZhDriverDpcRow[0];
            res.TopIsr = new ZhDriverDpcRow[0];
            res.WorstSpikes = new ZhDpcSpikeRow[0];
            res.GraphSpikes = new ZhDpcSpikeRow[0];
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
                ZhDpcSpikeRow[] graphSpikes = windowed ? new ZhDpcSpikeRow[ZhFrameGraph.MaxColumns] : null;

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

                    bool isIsr = (ev.Kind == 1);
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

                Dictionary<string, Acc> dpcStats = MergeAccByName(dpcArr, imgs);
                Dictionary<string, Acc> isrStats = MergeAccByName(isrArr, imgs);
                res.TopDpc = BuildRows("DPC", dpcStats, span, 100);
                res.TopIsr = BuildRows("ISR", isrStats, span, 100);
                res.WorstSpikes = spikes.ToArray();
                res.HighestEvent = highestEv;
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
                    for (int c = 0; c < 256; c++) dst.CpuCounts[c] += src.CpuCounts[c];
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
                if ((Data[p + 3] & 0xC0) != 0xC0) return false;
                int head = ZhEtlDpcParser.HeaderLen(kind);
                int len = ZhEtlDpcParser.U16(Data, head > 0 ? p + 4 : p);
                if (len < 8 || len < head || p + len > End) return false;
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
                        // TRACE_LOGFILE_HEADER x64: NumberOfProcessors (+12), PerfFreq (+256), ReservedFlags/ClockType (+272)
                        Cpus = (int)ZhEtlDpcParser.U32(Data, At + 12);
                        Frequency = ZhEtlDpcParser.U64(Data, At + 256);
                        if (Length >= 276) Clock = ZhEtlDpcParser.U32(Data, At + 272);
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

    // Looks up in the kernel trace what happened while a game's stutters lasted: which programs' threads ran on which CPU
    // (the thread switches), the game's disk reads and the pages it had to wait for, and the programs that were started.
    public static class ZhStutterTrace
    {
        const int MaxRuns = 3000000;
        const int MaxReads = 1000000;
        const double MaxSeconds = 10.0;  // of stutters together: 24 bytes are kept per thread switch inside them

        struct Run { public ulong From; public ulong To; public uint Thread; public byte Cpu; public bool Pushed; }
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

        // Whether a read is kept for later: one at a time that counts. With very many of them, only those of the game and of
        // threads that aren't known yet.
        static bool Keep(List<Io> ios, ulong from, ulong to, ulong first, ulong last, uint thread, Dictionary<uint, List<Owner>> owners, uint game)
        {
            if (ios.Count >= MaxReads || to <= first || from >= last) return false;
            if (ios.Count < MaxReads / 4) return true;
            uint p = ProcessOf(owners, thread, to);
            return p == game || p == uint.MaxValue;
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

        // The program's name in a process event: it comes after the user's SID, whose length differs
        static string ProgramName(byte[] d, int at, int length)
        {
            int o = at + 36, end = at + length;
            if (length < 41) return "";
            if (ZhEtlDpcParser.U32(d, o) == 0) o += 4;
            else
            {
                // TOKEN_USER (16 bytes), then the SID: revision, count, authority (6 bytes), count x 4 bytes
                if (o + 18 > end || d[o + 16] != 1 || d[o + 17] > 15) return "";
                o += 16 + 8 + 4 * d[o + 17];
            }
            int n = 0;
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
                // Each thread's time in each of the graph's columns: the key is the column and the thread
                Dictionary<long, long> byColumn = new Dictionary<long, long>(65536);
                int columns = ZhFrameGraph.MaxColumns;
                double perColumn = (double)(we - ws) / columns;

                uint[] thread = new uint[256];
                ulong[] since = new ulong[256];
                int[] nextWin = new int[256];
                bool[] cpuSeen = new bool[256];
                ulong firstSwitch = ulong.MaxValue, lastSwitch = 0;
                int switches = 0, runs = 0, cpus = 0;
                bool tooMany = false;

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
                                    if (cpuSeen[cpu] && thread[cpu] == before && before != 0 && ts > since[cpu])
                                    {
                                        ulong from = since[cpu];
                                        // 1, 3 and 7: it was ready to go on, so another thread took the CPU (5 is waiting)
                                        bool pushed = state == 1 || state == 3 || state == 7;
                                        int k = nextWin[cpu];
                                        while (k < wins.Count && wins[k].To <= from) k++;
                                        nextWin[cpu] = k;
                                        for (; k < wins.Count && wins[k].From < ts; k++)
                                        {
                                            if (runs >= MaxRuns) { tooMany = true; break; }
                                            Run r;
                                            r.From = Math.Max(from, wins[k].From);
                                            r.To = Math.Min(ts, wins[k].To);
                                            r.Thread = before;
                                            r.Cpu = (byte)cpu;
                                            r.Pushed = pushed && ts <= wins[k].To;
                                            wins[k].Runs.Add(r);
                                            runs++;
                                        }
                                        ulong a = Math.Max(from, ws), b = Math.Min(ts, we);
                                        while (a < b)
                                        {
                                            int c = Math.Min(columns - 1, (int)((double)(a - ws) / perColumn));
                                            ulong edge = c == columns - 1 ? b : Math.Min(b, Math.Max(a + 1UL, ws + (ulong)((c + 1) * perColumn)));
                                            long key = ((long)c << 32) | before, t;
                                            byColumn.TryGetValue(key, out t);
                                            byColumn[key] = t + (long)(edge - a);
                                            a = edge;
                                        }
                                    }
                                    if (!cpuSeen[cpu]) { cpuSeen[cpu] = true; cpus++; }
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
                }
                res.Api = ApiOf(dlls);
                if (switches == 0) { res.Error = "The trace has no thread switches."; return res; }
                if (lastSwitch < we) res.GapSec = (we - lastSwitch) / (1000.0 * perMs);
                // What the trace has of the check: all shares are of this time
                ulong until = Math.Min(we, lastSwitch);

                ByColumn(res, byColumn, owners, programs, game, ws, until, perColumn, columns, cpus);

                // The game's disk reads and the pages it waited for
                ZhSpans reads = new ZhSpans(), faults = new ZhSpans();
                List<Io> own = new List<Io>();
                foreach (Io o in ios)
                {
                    if (ProcessOf(owners, o.Thread, o.To) != game) continue;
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

                if (tooMany) res.Error = "Too much happened in the stutters to look it all up.";
                double usualMs = 0.0, usualKept = 0.0;
                foreach (Stretch w in wins)
                {
                    if (tooMany || w.From < firstSwitch || w.To > lastSwitch) continue;
                    Explain(w, owners, programs, game, own, starts, cpus, perMs);
                    if (w.Usual) { usualMs += (w.To - w.From) / perMs; usualKept += w.Stutter.KeptMs; }
                }
                foreach (Stretch w in wins)
                {
                    if (!w.Stutter.Explained) continue;
                    w.Stutter.ReadUsualPct = res.ReadUsualPct;
                    w.Stutter.FaultUsualPct = faultUsual;
                    w.Stutter.KeptUsualPct = usualMs > 0.0 ? 100.0 * usualKept / usualMs : 0.0;
                    w.Stutter.OthersUsualPct = res.OthersPct;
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

        static void Explain(Stretch w, Dictionary<uint, List<Owner>> owners, Dictionary<uint, List<Program>> programs, uint game, List<Io> own, List<KeyValuePair<ulong, uint>> starts, int cpus, double perMs)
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
                ulong ws = (ulong)windowStartQpc, we = (ulong)windowEndQpc;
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
                            if (etl.Group != -1 || (etl.Type != StartEvent && etl.Type != EndEvent)) continue;
                            if (ZhEtlDpcParser.U32(d, etl.Header + 12) != (uint)gameProcess || !IsProvider(d, etl.Header + 24) || marks.Count >= MaxEvents) continue;
                            marks.Add(new KeyValuePair<ulong, ulong>(etl.Time, (ulong)ZhEtlDpcParser.U32(d, etl.Header + 8) * 2UL + (etl.Type == EndEvent ? 1UL : 0UL)));
                        }
                    }
                    if (!etl.SameClock) { res.Error = "The trace has another clock."; return res; }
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

        // The same for the compiled shaders: those inside a stutter, else the others
        public double[][] ShaderMarks(bool inStutter)
        {
            List<double> at = new List<double>(), ms = new List<double>();
            for (int i = 0; i < ShaderAt.Length && i < ShaderMs.Length; i++)
            {
                bool hit = false;
                for (int k = 0; !hit && k < StutterAt.Length; k++) hit = ShaderAt[i] <= StutterAt[k] + StutterMs[k] / 1000.0 && ShaderAt[i] + ShaderMs[i] / 1000.0 >= StutterAt[k];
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

        // Smooth centered moving average (radius 14 frames) with outlier capping so spikes don't pull the baseline.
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
                    if (fpsFloor > 0.0 && v < fpsFloor) ok = false;
                }
                else if (ok && msCap > 0.0 && v > msCap) v = msCap;
                pref[i + 1] = pref[i] + (ok ? v : 0.0);
                pCnt[i + 1] = pCnt[i] + (ok ? 1 : 0);
            }
            int buckets = Math.Max(2, Math.Min((int)width, 240));
            double[] bSum = new double[buckets];
            int[] bCnt = new int[buckets];
            double scale = buckets / (to - from);
            const int Rad = 14;
            for (int i = 0; i < count; i++)
            {
                int l = Math.Max(0, i - Rad), r = Math.Min(count, i + Rad + 1);
                int cNum = pCnt[r] - pCnt[l];
                if (cNum == 0) continue;
                double avg = (pref[r] - pref[l]) / cNum;
                int b = Math.Max(0, Math.Min(buckets - 1, (int)((at[first + i] - from) * scale)));
                bSum[b] += avg;
                bCnt[b]++;
            }
            StringBuilder sb = new StringBuilder(buckets * 12);
            bool open = false;
            for (int b = 0; b < buckets; b++)
            {
                if (bCnt[b] == 0) { open = false; continue; }
                double mv = Math.Max(minVal, Math.Min(maxVal, bSum[b] / bCnt[b]));
                string x = N((b + 0.5) * width / buckets);
                string y = N(height * (1.0 - (mv - minVal) / ySpan));
                sb.Append(open ? " L" : " M").Append(x).Append(',').Append(y);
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

        // Next to PresentMon: Windows' own events about the shaders that Direct3D 12 compiles (ZhShaderTrace), in a small
        // trace session of their own. One that a killed ZeroHook left behind is ended first. False when it didn't start.
        public static bool StartShaders(string logmanPath, string etlPath)
        {
            lock (sync)
            {
                if (tool == null) return false;
                string start = string.Format(CultureInfo.InvariantCulture, "start {0} -p \"{1}\" {2} {3} -ct perf -bs 64 -nb 16 64 -max 64 -o \"{4}\" -ets",
                    ZhShaderTrace.SessionName, ZhShaderTrace.Provider, ZhShaderTrace.Keywords, ZhShaderTrace.Level, etlPath);
                if (Logman(logmanPath, start) != 0)
                {
                    Logman(logmanPath, "stop " + ZhShaderTrace.SessionName + " -ets");
                    if (Logman(logmanPath, start) != 0) return false;
                }
                shadersOn = 2;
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
            public int Sync;
            public int Mode;
            public int Line;     // the row's number in the file
            public bool Tear;
        }

        sealed class Chain
        {
            public int Pid;
            public string App = "";
            public string Runtime = "";
            public readonly List<Fr> Rows = new List<Fr>(4096);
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

        static List<Chain> Read(string csvPath, HashSet<string> apps, List<string> modes, double ticksPerMs, out string error)
        {
            error = "";
            Dictionary<string, Chain> chains = new Dictionary<string, Chain>(StringComparer.Ordinal);
            List<Chain> list = new List<Chain>();
            using (FileStream fs = ZhEtlDpcParser.OpenRegularEtlRead(csvPath))
            {
                if (fs == null) { error = "PresentMon wrote no file."; return list; }
                using (StreamReader rd = new StreamReader(fs, Encoding.UTF8, true, 65536))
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
            "PresentMode", "Dropped", "TimeInSeconds", "MsBetweenPresents", "MsBetweenDisplayChange", "MsUntilDisplayed", "TimeInQPC", "CPUStartQPC", "FrameTime", "DisplayedTime", "DisplayLatency" };

        // The counted frames as a CSV file that CapFrameX opens, without its first lines about the PC (ZeroHook.ps1 adds
        // them when it saves the file). CapFrameX needs TimeInSeconds, Dropped, MsBetweenPresents and
        // MsBetweenDisplayChange: these are the times the figures use. PresentMon's other columns follow as they are.
        static byte[] Export(string csvPath, List<Fr> rows, List<int> used, long ws, double perMs)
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
            for (int i = 1; i < shown.Count; i++) change[shown[i]] = (rows[used[shown[i]]].D - rows[used[shown[i - 1]]].D) / perMs;
            string[] lines = new string[used.Count];
            StringBuilder o = new StringBuilder("Application,ProcessID,SwapChainAddress,Runtime,SyncInterval,PresentFlags,AllowsTearing,PresentMode,Dropped,TimeInSeconds,MsBetweenPresents,MsBetweenDisplayChange,MsUntilDisplayed");
            using (FileStream fs = ZhEtlDpcParser.OpenRegularEtlRead(csvPath))
            using (StreamReader rd = new StreamReader(fs, Encoding.UTF8, true, 65536))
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
                    lines[k] = o.ToString();
                }
                using (MemoryStream ms = new MemoryStream(used.Count * 180 + 1024))
                using (StreamWriter w = new StreamWriter(ms, new UTF8Encoding(false), 65536))
                {
                    w.Write(head + "\r\n");
                    foreach (string l in lines) { if (l != null) w.Write(l + "\r\n"); }
                    w.Flush();
                    return ms.ToArray();
                }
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

        // apps: the names of the game's program files. windowStartQpc / windowEndQpc: the measured seconds (ZhDpcTimer),
        // 0 / 0 for the whole file. focusQpc / focusPids: ZhFrameCapture's samples of the program in front. hags:
        // Hardware-accelerated GPU scheduling is on (see Limits).
        public static ZhFrameResult Analyze(string csvPath, string[] apps, long windowStartQpc, long windowEndQpc, long[] focusQpc, int[] focusPids, bool hags)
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
                List<Chain> chains = Read(csvPath, appSet, modes, perMs, out err);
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
                // front when that leaves at least two seconds and a quarter of them
                Chain best = null;
                bool useFront = false;
                for (int pass = 0; pass < 2 && best == null; pass++)
                {
                    int most = 0;
                    foreach (Chain c in chains)
                    {
                        int cnt = 0;
                        double ms = 0.0;
                        for (int i = 1; i < c.Rows.Count; i++)
                        {
                            long a = c.Rows[i - 1].P, b = c.Rows[i].P;
                            if (a < ws || b > we || b <= a) continue;
                            if (pass == 0 && !Inside(front, a, b)) continue;
                            cnt++;
                            ms += (b - a) / perMs;
                        }
                        if (pass == 0 && (ms < 2000.0 || ms < 0.25 * (we - ws) / perMs)) continue;
                        if (cnt > most) { most = cnt; best = c; useFront = pass == 0; }
                    }
                }
                if (best == null) { res.Error = "PresentMon saw no frames from the game in the measured seconds."; return res; }
                res.App = best.App;
                res.Pid = best.Pid;
                res.Runtime = best.Runtime;
                res.InFront = useFront;

                List<Fr> rows = best.Rows;
                List<int> used = new List<int>(rows.Count);
                double total = 0.0;
                for (int i = 1; i < rows.Count; i++)
                {
                    long a = rows[i - 1].P, b = rows[i].P;
                    if (a < ws || b > we || b <= a) continue;
                    if (useFront && !Inside(front, a, b)) continue;
                    used.Add(i);
                    total += (b - a) / perMs;
                }
                if (used.Count < 30 || total < 1000.0) { res.Error = "PresentMon saw too few frames from the game to judge (" + used.Count.ToString(CultureInfo.InvariantCulture) + ")."; return res; }

                double tinyMs;
                res.FrameGen = Generated(rows, used, perMs, total, out tinyMs);
                List<Frame> frames = Rendered(rows, used, perMs, res.FrameGen, tinyMs);
                if (frames.Count < 15) { res.Error = "PresentMon saw too few frames from the game to judge (" + frames.Count.ToString(CultureInfo.InvariantCulture) + ")."; return res; }

                double[] ft = new double[frames.Count];
                double ftSum = 0.0;
                for (int i = 0; i < ft.Length; i++) { ft[i] = frames[i].Ms; ftSum += ft[i]; }

                // The FPS figures: the presents, or with frame generation the times the frames reached the screen
                List<Span> line = res.FrameGen ? ShownSpans(rows, used, ws, front, useFront) : null;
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
                double[] avg = MovingAverage(ft);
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
                try { res.Csv = Export(csvPath, rows, used, ws, perMs); res.Detail = Detail(res.Csv, (we - ws) / (perMs * 1000.0)); }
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
                    if (f.Pc > 0.0 && shown > 0.0 && f.Pc >= shown)
                    {
                        double done = Math.Min(TimeMs(line, cut, n, cDone), shown);
                        wayGame += f.Pc - shown;
                        wayGpu += done;
                        wayScreen += shown - done;
                        ways++;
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
        //   waited for the GPU in its Present calls; otherwise it counts as "maybe" (GpuMaybePct).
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
                else if (s.Kind == '?' && w >= 0.25 && (!hasGpu || g < 0.85))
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
            foreach (KeyValuePair<int, Slice> kv in all) { if (kv.Value.Gpu < gpuBelow * kv.Value.Ms) rest.Add(kv); }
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
            bool found = false;
            for (int round = 0; round < 3; round++)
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
                List<double> rates = new List<double>();
                foreach (KeyValuePair<int, Slice> o in rest)
                {
                    Slice s = o.Value;
                    if (s.Kind != '?' || Math.Abs(s.Rate - at) > 0.01 * unit * at) continue;
                    s.Kind = s.SyncMs >= 0.8 * s.Ms ? 'V' : 'C';
                    rates.Add(s.Rate);
                }
                found = true;
                if (round == 0) res.CapFps = Median(rates);
                else if (round == 1) res.CapFps2 = Median(rates);
            }
            return found;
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

            public bool ApplyOrRestoreDeny(SafeFileHandle handle, bool applyDeny, bool interactiveOnly)
            {
                SecurityIdentifier worldSid = new SecurityIdentifier(WellKnownSidType.WorldSid, null);
                SecurityIdentifier interSid = new SecurityIdentifier(WellKnownSidType.InteractiveSid, null);
                if (applyDeny)
                {
                    if (interactiveOnly)
                    {
                        foreach (AccessRule r in GetAccessRules(true, false, typeof(SecurityIdentifier)))
                        {
                            if (r.AccessControlType == AccessControlType.Deny && r.IdentityReference.Value == "S-1-1-0")
                            {
                                RemoveAccessRuleSpecific(r);
                            }
                        }
                        SetAccessRule(new HandleAccessRule(interSid, DENY_READ_EXEC_MASK, false, InheritanceFlags.None, PropagationFlags.None, AccessControlType.Deny));
                    }
                    else
                    {
                        foreach (AccessRule r in GetAccessRules(true, false, typeof(SecurityIdentifier)))
                        {
                            if (r.AccessControlType == AccessControlType.Deny && r.IdentityReference.Value == "S-1-5-4")
                            {
                                RemoveAccessRuleSpecific(r);
                            }
                        }
                        SetAccessRule(new HandleAccessRule(worldSid, DENY_READ_EXEC_MASK, false, InheritanceFlags.None, PropagationFlags.None, AccessControlType.Deny));
                    }
                    Persist(handle, AccessControlSections.Access);
                    return true;
                }
                else
                {
                    bool removed = false;
                    foreach (AccessRule r in GetAccessRules(true, false, typeof(SecurityIdentifier)))
                    {
                        if (r.AccessControlType == AccessControlType.Deny)
                        {
                            string sidVal = r.IdentityReference.Value;
                            if (sidVal == "S-1-1-0" || sidVal == "S-1-5-4")
                            {
                                RemoveAccessRuleSpecific(r);
                                removed = true;
                            }
                        }
                    }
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

        static string GetFinalPathClean(SafeFileHandle handle)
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
            if (string.IsNullOrWhiteSpace(path)) return false;
            string full;
            try { full = Path.GetFullPath(path); } catch { return false; }
            if (!IsLocalDrivePath(full)) return false;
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
                    if (h.IsInvalid) return false;
                    BY_HANDLE_FILE_INFORMATION fi;
                    if (!GetFileInformationByHandle(h, out fi)) return false;
                    if ((fi.dwFileAttributes & FILE_ATTRIBUTE_REPARSE_POINT) != 0) return false;
                    string finalPath = GetFinalPathClean(h).TrimEnd('\\');
                    string expectedFull = ExpandShortPath(full).TrimEnd('\\');
                    if (string.IsNullOrEmpty(finalPath) || !string.Equals(finalPath, expectedFull, StringComparison.OrdinalIgnoreCase))
                        return false;
                    IntPtr pOwner, pDacl, pSd;
                    uint rc = GetSecurityInfo(h, 1, 1u | 4u, out pOwner, IntPtr.Zero, out pDacl, IntPtr.Zero, out pSd);
                    if (rc != 0 || pSd == IntPtr.Zero) return false;
                    byte[] sdBytes;
                    try
                    {
                        uint len = GetSecurityDescriptorLength(pSd);
                        if (len == 0 || len > 1048576u) return false;
                        sdBytes = new byte[len];
                        Marshal.Copy(pSd, sdBytes, 0, (int)len);
                    }
                    finally
                    {
                        LocalFree(pSd);
                    }
                    RawSecurityDescriptor rsd = new RawSecurityDescriptor(sdBytes, 0);
                    if (rsd.Owner == null || !IsAdminOrSystemSid(rsd.Owner.Value)) return false;
                    if (rsd.DiscretionaryAcl == null) return false;
                    const int WriteBits = 0x00000002 | 0x00000004 | 0x00000010 | 0x00000040 | 0x00000100 |
                                          0x00010000 | 0x00040000 | 0x00080000 | 0x10000000 | 0x40000000;
                    for (int i = 0; i < rsd.DiscretionaryAcl.Count; i++)
                    {
                        GenericAce ace = rsd.DiscretionaryAcl[i];
                        if (ace.AceType == AceType.AccessAllowed || ace.AceType == AceType.AccessAllowedObject ||
                            ace.AceType == AceType.AccessAllowedCallback || ace.AceType == AceType.AccessAllowedCallbackObject)
                        {
                            KnownAce ka = ace as KnownAce;
                            if (ka == null || ka.SecurityIdentifier == null) return false;
                            // Standard Windows admin directories (Program Files, System32) carry an InheritOnly
                            // CREATOR OWNER (S-1-3-0) GenericAll ACE that grants no direct access to this object.
                            if ((ace.AceFlags & AceFlags.InheritOnly) != 0 && ka.SecurityIdentifier.Value == "S-1-3-0")
                                continue;
                            if (!IsAdminOrSystemSid(ka.SecurityIdentifier.Value) && (ka.AccessMask & WriteBits) != 0)
                                return false;
                        }
                    }
                    return true;
                }
            }
            catch
            {
                return false;
            }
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
        // than the plan's, also when the plan was changed by hand.
        public static long ValueInMode(Guid plan, Guid mode, Guid group, Guid setting)
        {
            long own = Value(plan, group, setting);
            if (own < 0 || mode == Guid.Empty || !ModeHas(mode, group, setting) || !UsesMode(plan)) return own;
            long over = DefaultValue(mode, group, setting);
            return over >= 0 ? over : own;
        }
        static bool ModeHas(Guid mode, Guid group, Guid setting)
        {
            try
            {
                string at = "SYSTEM\\CurrentControlSet\\Control\\Power\\PowerSettings\\" + group + "\\" + setting + "\\DefaultPowerSchemeValues\\" + mode;
                using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(at, false)) { return k != null; }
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

        // Whether a company policy lets a user choose another plan (0: yes) and make one
        public static int MayChoose() { return (int)PowerSettingAccessCheck(19, IntPtr.Zero); }
        public static int MayCreate() { return (int)PowerSettingAccessCheck(20, IntPtr.Zero); }

        // Every number ZeroHook's plan sets for speed, as this PC has them: the CPU's from High performance where they
        // are about speed, 100% as the lowest clock and Balanced's own for the rest (also when a tool changed Balanced),
        // and no power saving for devices. Settings this PC doesn't have are left out.
        public static PowerPlanValue[] Wanted()
        {
            List<PowerPlanValue> list = new List<PowerPlanValue>();
            foreach (Guid s in SettingsOf(CpuGroup))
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
        public int Celsius;
        public double Hours;     // switched on
        public double Written;   // bytes in its life
        public double Read;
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
                const int At = 8 + 40;
                var b = new byte[At + 512];
                Buffer.BlockCopy(new int[] { 50, 0, 3, 2, 2, 0, 40, 512 }, 0, b, 0, 32);
                int got;
                if (!DeviceIoControl(h, 0x2D1400, b, b.Length, b, b.Length, out got, IntPtr.Zero) || got < b.Length) return null;
                var log = new DriveLog
                {
                    Celsius = BitConverter.ToUInt16(b, At + 1) - 273,
                    Spare = b[At + 3],
                    Used = b[At + 5],
                    Read = BitConverter.ToUInt64(b, At + 32) * 512000.0,
                    Written = BitConverter.ToUInt64(b, At + 48) * 512000.0,
                    Hours = BitConverter.ToUInt64(b, At + 128)
                };
                return log.Hours > 0 || log.Written > 0 ? log : null;
            }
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
