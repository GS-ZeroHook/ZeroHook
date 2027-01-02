// ZeroHook Launcher - Minimal GPL-3.0 host for ZeroHook.ps1
// Copyright (C) 2026 GS-ZeroHook and contributors
// SPDX-License-Identifier: GPL-3.0-only
//
// ZeroHook is free software: you can redistribute it and/or modify it under the terms of the GNU General Public
// License, version 3, as published by the Free Software Foundation. It is distributed in the hope that it will be
// useful, but WITHOUT ANY WARRANTY; without even the implied warranty of MERCHANTABILITY or FITNESS FOR A
// PARTICULAR PURPOSE. See the GNU General Public License for more details: the LICENSE file at
// https://github.com/GS-ZeroHook/ZeroHook, or https://www.gnu.org/licenses/gpl-3.0.html

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Management.Automation;
using System.Management.Automation.Host;
using System.Management.Automation.Runspaces;
using System.Reflection;
using System.Resources;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace ZeroHook
{
    internal static class Program
    {
        private static readonly HashSet<string> ValueParams = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "ForUser",
            "DataDir"
        };

        private static readonly HashSet<string> SwitchParams = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "AutoBlock",
            "DebugLog",
            "RgbTest",
            "ReapplyLaunchers",
            "ShowWelcome",
            "ShowAllApps",
            "AfterUpdate",
            "UserIsAdmin",
            "Report",
            "ReportOnly"
        };

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern bool SetDefaultDllDirectories(uint directoryFlags);

        [DllImport("kernel32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern bool SetSearchPathMode(uint flags);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern bool SetDllDirectory(string lpPathName);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFileW(
            string lpFileName, uint dwDesiredAccess, uint dwShareMode, IntPtr lpSecurityAttributes,
            uint dwCreationDisposition, uint dwFlagsAndAttributes, IntPtr hTemplateFile);

        [StructLayout(LayoutKind.Sequential)]
        private struct BY_HANDLE_FILE_INFORMATION
        {
            public uint dwFileAttributes;
            public System.Runtime.InteropServices.ComTypes.FILETIME ftCreationTime;
            public System.Runtime.InteropServices.ComTypes.FILETIME ftLastAccessTime;
            public System.Runtime.InteropServices.ComTypes.FILETIME ftLastWriteTime;
            public uint dwVolumeSerialNumber;
            public uint nFileSizeHigh;
            public uint nFileSizeLow;
            public uint nNumberOfLinks;
            public uint nFileIndexHigh;
            public uint nFileIndexLow;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern bool GetFileInformationByHandle(Microsoft.Win32.SafeHandles.SafeFileHandle hFile, out BY_HANDLE_FILE_INFORMATION lpFileInformation);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern uint GetFinalPathNameByHandleW(Microsoft.Win32.SafeHandles.SafeFileHandle hFile, StringBuilder lpszFilePath, uint cchFilePath, uint dwFlags);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern uint GetFileAttributesW(string lpFileName);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern uint GetLongPathNameW(string lpszShortPath, StringBuilder lpszLongPath, uint cchBuffer);

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void StartSplashSafe()
        {
            LauncherSplash.Start(GetDisplayVersion());
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void CloseSplashSafe()
        {
            LauncherSplash.Close();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ShowFatalMessageBox(string message)
        {
            System.Windows.MessageBox.Show(
                message,
                "ZeroHook",
                System.Windows.MessageBoxButton.OK,
                System.Windows.MessageBoxImage.Error);
        }

        // The window that offers an update never opened, so the message says where a working version is
        private const string DownloadAgainText = "\n\nIf ZeroHook doesn't open next time either, download the newest version from github.com/GS-ZeroHook/ZeroHook/releases.";

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int RunEmbeddedScript(Dictionary<string, object> parsedArgs, string logDataDir, bool headless)
        {
            string scriptText = Properties.Resources.MainScript;
            Properties.Resources.ResourceManager.ReleaseAllResources();
            if (string.IsNullOrEmpty(scriptText))
            {
                if (!headless) CloseSplashSafe();
                ReportFatal("ZeroHook could not load its script resource." + DownloadAgainText, headless && !IsReportArgs(parsedArgs));
                return 1;
            }

            var host = new ZeroHookHost();
            InitialSessionState iss = InitialSessionState.CreateDefault2();
            using (Runspace runspace = RunspaceFactory.CreateRunspace(host, iss))
            {
                runspace.ApartmentState = ApartmentState.STA;
                runspace.ThreadOptions = PSThreadOptions.UseCurrentThread;
                runspace.Open();

                using (PowerShell ps = PowerShell.Create())
                {
                    ps.Runspace = runspace;
                    ps.AddScript(scriptText, false);
                    scriptText = null;
                    BindArguments(ps, parsedArgs);
                    ps.Invoke();

                    if (ps.HadErrors && (!host.ExitRequested || host.ExitCode != 0) && ps.Streams.Error.Count > 0)
                    {
                        var sb = new StringBuilder();
                        foreach (ErrorRecord err in ps.Streams.Error)
                        {
                            sb.AppendLine(err.ToString() + GetScriptPosition(err));
                        }
                        WriteHostErrorLog(sb.ToString(), logDataDir, headless);
                    }
                }
            }
            return host.ExitCode;
        }

        // Where in the script an error happened, on one line of its own: the message alone doesn't say which of the
        // script's many lines it came from, and a bug report has only the log's last 80 lines
        private static string GetScriptPosition(ErrorRecord err)
        {
            string trace = err != null ? err.ScriptStackTrace : null;
            if (string.IsNullOrEmpty(trace)) return string.Empty;
            return Environment.NewLine + "    " + Regex.Replace(trace.Trim(), @"\s*[\r\n]+\s*", " | ");
        }

        [STAThread]
        private static int Main(string[] args)
        {
            OwnProgram.Hold();
            HardenProcessEnvironment();
            if (args != null && args.Length == 1 && args[0] == FreeSyncAsk.Switch) return FreeSyncAsk.Answer();
            DisplayRefreshNative.AskFreeSyncOutside = FreeSyncAsk.Ask;
            return Run(args);
        }

        // Apart from Main, so that the short run above doesn't have to load PowerShell and WPF first
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int Run(string[] args)
        {
            Dictionary<string, object> parsedArgs = ParseArguments(args);
            bool headless = IsHeadlessArgs(parsedArgs);
            string logDataDir = null;
            object ddObj;
            if (headless && parsedArgs.TryGetValue("DataDir", out ddObj) && ddObj is string)
            {
                logDataDir = (string)ddObj;
            }
            AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs ueArgs)
            {
                try
                {
                    object eo = ueArgs != null ? ueArgs.ExceptionObject : null;
                    string msg = eo != null ? eo.ToString() : "Unhandled background thread exception.";
                    WriteHostErrorLog("UNHANDLED BACKGROUND EXCEPTION: " + msg, logDataDir, headless);
                }
                catch { }
            };
            // Defense-in-depth note: warn in launcher error log if an unexpected sibling .exe.config sits beside ZeroHook.exe
            try
            {
                string exeLoc = typeof(Program).Assembly.Location;
                if (!string.IsNullOrEmpty(exeLoc))
                {
                    string cfgPath = exeLoc + ".config";
                    if (File.Exists(cfgPath))
                    {
                        WriteHostErrorLog("SECURITY WARNING: Unexpected configuration file detected beside executable: " + cfgPath, logDataDir, headless);
                    }
                }
            }
            catch { }
            if (!headless)
            {
                // Pre-cache the small 26 KB icon before splash and MainScript load so ResourceManager
                // can release its 9.5 MB MainScript LOH string immediately without re-hydrating later.
                Properties.Resources.PreloadAppIcon();
                if (Environment.UserInteractive) StartSplashSafe();
            }
            try
            {
                return RunEmbeddedScript(parsedArgs, logDataDir, headless);
            }
            catch (Exception ex)
            {
                if (!headless) CloseSplashSafe();
                var scriptError = ex as RuntimeException;
                WriteHostErrorLog(ex.ToString() + GetScriptPosition(scriptError != null ? scriptError.ErrorRecord : null), logDataDir, headless);
                ReportFatal("ZeroHook failed to start: " + ex.Message + DownloadAgainText, headless && !IsReportArgs(parsedArgs));
                return 1;
            }
            finally
            {
                if (!headless) CloseSplashSafe();
            }
        }

        private static string GetDisplayVersion()
        {
            try
            {
                Assembly asm = typeof(Program).Assembly;
                object[] attrs = asm.GetCustomAttributes(typeof(AssemblyInformationalVersionAttribute), false);
                if (attrs != null && attrs.Length > 0)
                {
                    var info = attrs[0] as AssemblyInformationalVersionAttribute;
                    if (info != null && !string.IsNullOrEmpty(info.InformationalVersion))
                    {
                        return info.InformationalVersion;
                    }
                }
                Version v = asm.GetName().Version;
                if (v != null) return v.Major + "." + v.Minor + "." + v.Build;
            }
            catch
            {
            }
            return string.Empty;
        }

        private static Dictionary<string, object> ParseArguments(string[] args)
        {
            var result = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
            if (args == null || args.Length == 0) return result;

            for (int i = 0; i < args.Length; i++)
            {
                string raw = args[i];
                if (string.IsNullOrEmpty(raw)) continue;
                if (raw[0] != '-' && raw[0] != '/') continue;

                string body = raw.Substring(1);
                string name = body;
                string inlineVal = null;
                int colon = body.IndexOf(':');
                if (colon > 0)
                {
                    name = body.Substring(0, colon);
                    inlineVal = body.Substring(colon + 1);
                }

                if (SwitchParams.Contains(name))
                {
                    bool sw = true;
                    if (inlineVal != null)
                    {
                        string v = inlineVal.Trim().TrimStart('$');
                        if (v.Equals("false", StringComparison.OrdinalIgnoreCase) || v == "0")
                        {
                            sw = false;
                        }
                    }
                    result[name] = sw;
                }
                else if (ValueParams.Contains(name))
                {
                    string val = inlineVal;
                    if (val == null && i + 1 < args.Length)
                    {
                        string next = args[i + 1];
                        bool nextIsKnownParam = false;
                        if (!string.IsNullOrEmpty(next) && (next[0] == '-' || next[0] == '/'))
                        {
                            string nb = next.Substring(1);
                            int nc = nb.IndexOf(':');
                            string nn = nc > 0 ? nb.Substring(0, nc) : nb;
                            nextIsKnownParam = SwitchParams.Contains(nn) || ValueParams.Contains(nn);
                        }
                        if (!nextIsKnownParam)
                        {
                            val = args[++i];
                        }
                    }
                    result[name] = val ?? string.Empty;
                }
            }
            return result;
        }

        private static bool IsSwitchEnabled(Dictionary<string, object> parsedArgs, string name)
        {
            object val;
            return parsedArgs != null && parsedArgs.TryGetValue(name, out val) && val is bool && (bool)val;
        }

        // -Report writes a bug report without the window: no start picture, but a fatal error is still shown
        private static bool IsReportArgs(Dictionary<string, object> parsedArgs)
        {
            return IsSwitchEnabled(parsedArgs, "Report") || IsSwitchEnabled(parsedArgs, "ReportOnly");
        }

        private static bool IsHeadlessArgs(Dictionary<string, object> parsedArgs)
        {
            return IsSwitchEnabled(parsedArgs, "AutoBlock") ||
                   IsSwitchEnabled(parsedArgs, "RgbTest") ||
                   IsSwitchEnabled(parsedArgs, "ReapplyLaunchers") ||
                   IsReportArgs(parsedArgs);
        }

        private static void BindArguments(PowerShell ps, Dictionary<string, object> parsedArgs)
        {
            if (parsedArgs == null || parsedArgs.Count == 0) return;

            foreach (KeyValuePair<string, object> kv in parsedArgs)
            {
                ps.AddParameter(kv.Key, kv.Value);
            }
        }

        private static void HardenProcessEnvironment()
        {
            // Lock Win32 default DLL search path strictly to System32 (removes both CWD and application dir from
            // unqualified LoadLibrary/PInvoke searches inside hosted PowerShell / Windows / driver DLLs).
            // Fall back to SetDllDirectory("") only if SetDefaultDllDirectories is unavailable.
            try
            {
                const uint LOAD_LIBRARY_SEARCH_SYSTEM32 = 0x00000800u;
                if (!SetDefaultDllDirectories(LOAD_LIBRARY_SEARCH_SYSTEM32))
                {
                    SetDllDirectory(string.Empty);
                }
            }
            catch
            {
                try { SetDllDirectory(string.Empty); } catch { }
            }
            try
            {
                // BASE_SEARCH_PATH_ENABLE_SAFE_SEARCHMODE | BASE_SEARCH_PATH_PERMANENT
                SetSearchPathMode(0x00008001u);
            }
            catch { }
            // Move working directory away from portable launch folders (e.g., Downloads) so child processes don't inherit it.
            try
            {
                if (!string.IsNullOrEmpty(Environment.SystemDirectory) && Directory.Exists(Environment.SystemDirectory))
                {
                    Environment.CurrentDirectory = Environment.SystemDirectory;
                }
            }
            catch { }

            // An elevated program also gets its account's variables, which every normal program can set (HKCU\Environment).
            // ZeroHook starts Windows' own tools from these folders, so they come from Windows itself.
            try
            {
                string win = Path.GetDirectoryName(Environment.SystemDirectory);
                if (!string.IsNullOrEmpty(win) && win.Length > 3)
                {
                    Environment.SetEnvironmentVariable("SystemDrive", win.Substring(0, 2));
                    Environment.SetEnvironmentVariable("SystemRoot", win);
                    Environment.SetEnvironmentVariable("windir", win);
                }
            }
            catch { }

            // Restrict PowerShell 5.1 module auto-loading to trusted system module roots.
            try
            {
                var moduleDirs = new List<string>();
                string sysMods = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\Modules");
                if (Directory.Exists(sysMods)) moduleDirs.Add(sysMods);
                string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
                if (!string.IsNullOrEmpty(pf))
                {
                    string pfMods = Path.Combine(pf, @"WindowsPowerShell\Modules");
                    if (Directory.Exists(pfMods)) moduleDirs.Add(pfMods);
                }
                if (moduleDirs.Count > 0)
                {
                    Environment.SetEnvironmentVariable("PSModulePath", string.Join(";", moduleDirs));
                }
            }
            catch { }
        }

        private static string ExpandLongPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return path;
            try
            {
                var sb = new StringBuilder(1024);
                uint len = GetLongPathNameW(path, sb, (uint)sb.Capacity);
                if (len >= (uint)sb.Capacity && len <= 32768u)
                {
                    sb.Clear();
                    sb.EnsureCapacity((int)len + 2);
                    len = GetLongPathNameW(path, sb, (uint)sb.Capacity);
                }
                if (len > 0 && len < (uint)sb.Capacity) return sb.ToString();
            }
            catch { }
            return path;
        }

        private static bool IsReparsePoint(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            try
            {
                const uint INVALID_FILE_ATTRIBUTES = 0xFFFFFFFFu;
                const uint FILE_ATTRIBUTE_REPARSE_POINT = 0x00000400u;
                string full = Path.GetFullPath(path);
                uint attrs = GetFileAttributesW(full);
                if (attrs == INVALID_FILE_ATTRIBUTES)
                {
                    int err = Marshal.GetLastWin32Error();
                    return !(err == 2 || err == 3); // fail closed on ERROR_ACCESS_DENIED etc.
                }
                return (attrs & FILE_ATTRIBUTE_REPARSE_POINT) != 0;
            }
            catch
            {
                return true;
            }
        }

        private static bool HasReparsePointInChain(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path)) return true;
                string cur = Path.GetFullPath(path).TrimEnd('\\', '/');
                while (!string.IsNullOrEmpty(cur))
                {
                    if (IsReparsePoint(cur)) return true;
                    string parent = Path.GetDirectoryName(cur);
                    if (string.IsNullOrEmpty(parent) || string.Equals(parent, cur, StringComparison.OrdinalIgnoreCase)) break;
                    cur = parent;
                }
                return false;
            }
            catch
            {
                return true;
            }
        }

        private static string MaskHostLogText(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            string masked = text;
            try
            {
                string prof = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                if (!string.IsNullOrEmpty(prof))
                {
                    masked = Regex.Replace(masked, Regex.Escape(prof) + @"(?![\w.-])", @"C:\Users\%USERNAME%", RegexOptions.IgnoreCase);
                }
                string user = Environment.UserName;
                if (!string.IsNullOrEmpty(user) && user.Length >= 3 && !string.Equals(user, "SYSTEM", StringComparison.OrdinalIgnoreCase))
                {
                    masked = Regex.Replace(masked, @"(?<![\w%])" + Regex.Escape(user) + @"(?![\w%])", "%USERNAME%", RegexOptions.IgnoreCase);
                }
                masked = Regex.Replace(masked, @"([\\/]Users[\\/])(?!(?:%|(?:Public|Default(?:\s+User)?|All\s+Users)(?:[\\/"",\s]|$)))[^\\/:*?""<>|,\r\n]+(?=[\\/"",\s]|$)", "$1%OTHERUSER%", RegexOptions.IgnoreCase);
                string comp = Environment.MachineName;
                if (!string.IsNullOrEmpty(comp) && comp.Length >= 3)
                {
                    masked = Regex.Replace(masked, @"(?<![\w%])" + Regex.Escape(comp) + @"(?![\w%])", "%COMPUTERNAME%", RegexOptions.IgnoreCase);
                }
            }
            catch
            {
            }
            return masked;
        }

        private static string StripExtendedPrefix(string path)
        {
            if (string.IsNullOrEmpty(path)) return string.Empty;
            if (path.StartsWith(@"\\?\UNC\", StringComparison.OrdinalIgnoreCase)) return @"\\" + path.Substring(8);
            if (path.StartsWith(@"\\?\", StringComparison.Ordinal)) return path.Substring(4);
            return path;
        }

        private static bool IsStrictLocalDrivePath(string p)
        {
            return !string.IsNullOrEmpty(p) && p.Length >= 3 &&
                   ((p[0] >= 'A' && p[0] <= 'Z') || (p[0] >= 'a' && p[0] <= 'z')) &&
                   p[1] == ':' && p[2] == '\\' && !p.StartsWith(@"\\", StringComparison.Ordinal);
        }

        private static void WriteHostErrorLog(string text, string dataDir, bool allowDataDir)
        {
            try
            {
                string rootDir = null;
                if (allowDataDir && !string.IsNullOrEmpty(dataDir))
                {
                    string normData = dataDir.Trim().Trim('"').TrimEnd('\\', '/');
                    if (IsStrictLocalDrivePath(normData))
                    {
                        string fullData = Path.GetFullPath(normData).TrimEnd('\\', '/');
                        string leaf = Path.GetFileName(fullData);
                        if (IsStrictLocalDrivePath(fullData) &&
                            string.Equals(leaf, "ZeroHook", StringComparison.OrdinalIgnoreCase) &&
                            Directory.Exists(fullData) &&
                            !HasReparsePointInChain(fullData))
                        {
                            rootDir = fullData;
                        }
                    }
                }
                if (string.IsNullOrEmpty(rootDir))
                {
                    string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                    if (string.IsNullOrEmpty(localAppData) || !IsStrictLocalDrivePath(localAppData) || HasReparsePointInChain(localAppData)) return;
                    rootDir = Path.GetFullPath(Path.Combine(localAppData, "ZeroHook")).TrimEnd('\\', '/');
                    if (IsReparsePoint(rootDir)) return;
                }
                string dir = Path.Combine(rootDir, "Logs");
                if (HasReparsePointInChain(dir)) return;
                Directory.CreateDirectory(dir);
                if (HasReparsePointInChain(dir)) return;
                string dirLong = ExpandLongPath(Path.GetFullPath(dir));
                string path = Path.GetFullPath(Path.Combine(dirLong, "zerohook-launcher-error.log"));

                // Open via CreateFileW with FILE_FLAG_OPEN_REPARSE_POINT and verify handle attributes & final path
                // to eliminate check-then-open symlink/junction TOCTOU races.
                const uint GENERIC_READ = 0x80000000u;
                const uint GENERIC_WRITE = 0x40000000u;
                const uint FILE_SHARE_READ = 0x00000001u;
                const uint OPEN_ALWAYS = 4u;
                const uint FILE_ATTRIBUTE_NORMAL = 0x00000080u;
                const uint FILE_ATTRIBUTE_REPARSE_POINT = 0x00000400u;
                const uint FILE_ATTRIBUTE_DIRECTORY = 0x00000010u;
                const uint FILE_FLAG_OPEN_REPARSE_POINT = 0x00200000u;

                using (var h = CreateFileW(path, GENERIC_READ | GENERIC_WRITE, FILE_SHARE_READ, IntPtr.Zero, OPEN_ALWAYS,
                    FILE_ATTRIBUTE_NORMAL | FILE_FLAG_OPEN_REPARSE_POINT, IntPtr.Zero))
                {
                    if (h == null || h.IsInvalid) return;
                    BY_HANDLE_FILE_INFORMATION fi;
                    if (!GetFileInformationByHandle(h, out fi)) return;
                    if ((fi.dwFileAttributes & (FILE_ATTRIBUTE_REPARSE_POINT | FILE_ATTRIBUTE_DIRECTORY)) != 0 || fi.nNumberOfLinks > 1u) return;
                    var finalBuf = new StringBuilder(1024);
                    uint flen = GetFinalPathNameByHandleW(h, finalBuf, (uint)finalBuf.Capacity, 0u);
                    if (flen == 0 || flen >= finalBuf.Capacity) return;
                    string resolved = StripExtendedPrefix(finalBuf.ToString());
                    if (!string.Equals(resolved, path, StringComparison.OrdinalIgnoreCase)) return;

                    using (var fs = new FileStream(h, FileAccess.ReadWrite, 4096, false))
                    {
                        // Keep launcher error log bounded (read only the last 64 KB when over 256 KB; keep last 200 lines)
                        if (fs.Length > 262144)
                        {
                            int tailBytes = (int)Math.Min(fs.Length, 65536L);
                            byte[] buf = new byte[tailBytes];
                            fs.Seek(-tailBytes, SeekOrigin.End);
                            int got = fs.Read(buf, 0, tailBytes);
                            string tailStr = Encoding.UTF8.GetString(buf, 0, got);
                            string[] lines = tailStr.Replace("\r\n", "\n").Split('\n');
                            int skip = lines.Length > 200 ? lines.Length - 200 : 1; // drop possible partial first line
                            if (skip < 0) skip = 0;
                            var kept = new StringBuilder();
                            for (int i = skip; i < lines.Length; i++)
                            {
                                if (i == lines.Length - 1 && lines[i].Length == 0) continue;
                                kept.Append(lines[i]).Append("\r\n");
                            }
                            byte[] outBytes = new UTF8Encoding(false).GetBytes(kept.ToString());
                            fs.Seek(0, SeekOrigin.Begin);
                            fs.Write(outBytes, 0, outBytes.Length);
                            fs.SetLength(outBytes.Length);
                        }
                        else
                        {
                            fs.Seek(0, SeekOrigin.End);
                        }
                        string safeText = MaskHostLogText(text);
                        string entry = "[" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + "]\r\n" + safeText + "\r\n";
                        byte[] entryBytes = new UTF8Encoding(false).GetBytes(entry);
                        fs.Write(entryBytes, 0, entryBytes.Length);
                        fs.Flush();
                    }
                }
            }
            catch
            {
            }
        }

        private static void ReportFatal(string message, bool headless)
        {
            // Without a desktop nobody can click the message away, and ZeroHook.exe would never end
            if (headless || !Environment.UserInteractive) return;
            try
            {
                ShowFatalMessageBox(message);
            }
            catch
            {
            }
        }
    }

    namespace Properties
    {
        internal static class Resources
        {
            private static readonly ResourceManager _resourceManager = new ResourceManager(
                "ZeroHook.Properties.Resources",
                typeof(Resources).Assembly);

            internal static ResourceManager ResourceManager
            {
                get { return _resourceManager; }
            }

            internal static string MainScript
            {
                get { return ResourceManager.GetString("MainScript", CultureInfo.InvariantCulture); }
            }

            private static byte[] _cachedAppIcon;
            private static bool _appIconLoaded;

            internal static void PreloadAppIcon()
            {
                if (_appIconLoaded) return;
                try { _cachedAppIcon = ResourceManager.GetObject("AppIcon", CultureInfo.InvariantCulture) as byte[]; }
                catch { _cachedAppIcon = null; }
                _appIconLoaded = true;
            }

            internal static byte[] AppIcon
            {
                get
                {
                    if (!_appIconLoaded) PreloadAppIcon();
                    return _cachedAppIcon;
                }
            }
        }
    }

    // AMD's library is asked in a process of its own (see DisplayRefreshNative.AskFreeSyncOutside): this program, started once more
    // with one switch, hidden, and gone after a moment. How it ends is the answer.
    internal static class FreeSyncAsk
    {
        internal const string Switch = "-AskFreeSync";

        [DllImport("kernel32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern uint SetErrorMode(uint mode);

        [DllImport("kernel32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern IntPtr GetCurrentProcess();

        [DllImport("kernel32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern bool TerminateProcess(IntPtr process, uint exitCode);

        // Starts that process and returns its exit code. 0: it couldn't be started, 258: it had no answer in time.
        internal static uint Ask()
        {
            try
            {
                // It runs as administrator, so no other program may have a hand in it. Best is Auto-Run's copy of this very program, because
                // only administrators can change anything in its folder. Otherwise the file this process runs from
                string copy = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "ZeroHook\\ZeroHook.exe");
                System.Diagnostics.Process asked = null;
                if (SecNative.TestPathAdminOwnedOnly(Path.GetDirectoryName(copy)) && SecNative.TestPathAdminOwnedOnly(copy)) asked = Start(copy, IsSameProgram);
                if (asked == null) asked = Start(typeof(FreeSyncAsk).Assembly.Location, OwnProgram.IsRunningImage);
                if (asked == null) return 0u;
                using (asked)
                {
                    if (asked.WaitForExit(8000)) return unchecked((uint)asked.ExitCode);
                    try { asked.Kill(); } catch { }
                    return 258u;
                }
            }
            catch { return 0u; }
        }

        private static bool IsSameProgram(FileStream file)
        {
            if (file.Length != OwnProgram.Length) return false;
            using (var sha = System.Security.Cryptography.SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "") == OwnProgram.Sha256;
        }

        // What lies at the path can be another file by now, and a folder on the way to it can be a link that leads elsewhere a moment later. So the
        // file is held open until the process is there: until then nobody can put another one in its place or move a folder above it. And it is
        // started by its own path, which Windows names without any link. null: it isn't the right one, or it couldn't be started
        private static System.Diagnostics.Process Start(string path, Predicate<FileStream> isRight)
        {
            try
            {
                using (var held = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    string own = isRight(held) ? SecNative.GetFinalPathClean(held.SafeFileHandle) : "";
                    // .NET reads a settings file that lies beside a program, and that can name code to load
                    if (own.Length == 0 || File.Exists(own + ".config")) return null;
                    var how = new System.Diagnostics.ProcessStartInfo(own, Switch);
                    how.UseShellExecute = false;
                    how.CreateNoWindow = true;
                    how.WorkingDirectory = Environment.SystemDirectory;
                    return System.Diagnostics.Process.Start(how);
                }
            }
            catch { return null; }
        }

        // In that process
        internal static int Answer()
        {
            SetErrorMode(0x8003u); // when AMD's library ends this process, Windows doesn't list it as a crash of ZeroHook
            uint answer = 258u;
            var ask = new System.Threading.Thread(delegate() { try { answer = DisplayRefreshNative.AnswerFreeSync(); } catch { answer = 1u; } });
            ask.IsBackground = true;
            ask.Start();
            ask.Join(7000);
            // At once: while it is unloaded, AMD's library could still end the process with a code of its own
            TerminateProcess(GetCurrentProcess(), answer);
            return 1;
        }
    }

    // The exe this process was started from, held open from its first moment. Windows lets any program rename a running exe
    // and put another file in its place, so what lies at the path later proves nothing. The script copies and compares this
    // file: Auto-Run starts the copy as SYSTEM. The updater can still move the exe away, and nobody can write to it.
    public static class OwnProgram
    {
        private static readonly object _sync = new object();
        private static FileStream _file;
        private static string _sha = string.Empty;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern IntPtr GetModuleHandleW(string name);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern IntPtr CreateFileMappingW(Microsoft.Win32.SafeHandles.SafeFileHandle hFile, IntPtr attributes, uint protect, uint sizeHigh, uint sizeLow, string name);

        [DllImport("kernel32.dll", SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern IntPtr MapViewOfFile(IntPtr map, uint access, uint offsetHigh, uint offsetLow, UIntPtr size);

        [DllImport("kernel32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern bool UnmapViewOfFile(IntPtr view);

        [DllImport("kernel32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern bool CloseHandle(IntPtr handle);

        [DllImport("ntdll.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern int NtAreMappedFilesTheSame(IntPtr runningImage, IntPtr mappedFile);

        // Whether this process runs from the very file that is open. Windows compares the files themselves. Their names prove
        // nothing: a program started by its short name, or again after its folder was renamed, still has the other name in memory.
        internal static bool IsRunningImage(FileStream file)
        {
            IntPtr map = CreateFileMappingW(file.SafeFileHandle, IntPtr.Zero, 2u, 0u, 0u, null); // PAGE_READONLY
            if (map == IntPtr.Zero) return false;
            try
            {
                IntPtr view = MapViewOfFile(map, 4u, 0u, 0u, UIntPtr.Zero); // FILE_MAP_READ
                if (view == IntPtr.Zero) return false;
                try { return NtAreMappedFilesTheSame(GetModuleHandleW(null), view) == 0; }
                finally { UnmapViewOfFile(view); }
            }
            finally { CloseHandle(map); }
        }

        internal static void Hold()
        {
            FileStream file = null;
            try
            {
                file = new FileStream(typeof(OwnProgram).Assembly.Location, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
                // Swapped before this line already
                if (!IsRunningImage(file))
                {
                    file.Dispose();
                    return;
                }
                _file = file;
            }
            catch
            {
                if (file != null) file.Dispose();
            }
        }

        // -1 when the running program can't be read
        public static long Length
        {
            get
            {
                try { return _file != null ? _file.Length : -1; }
                catch { return -1; }
            }
        }

        // Its content; null when there is none to read
        public static Stream Open()
        {
            if (_file == null) return null;
            lock (_sync)
            {
                var all = new byte[_file.Length];
                _file.Position = 0;
                int at = 0;
                while (at < all.Length)
                {
                    int n = _file.Read(all, at, all.Length - at);
                    if (n <= 0) throw new EndOfStreamException();
                    at += n;
                }
                return new MemoryStream(all, false);
            }
        }

        // As Get-FileSha256Hex writes it; empty when the running program can't be read
        public static string Sha256
        {
            get
            {
                lock (_sync)
                {
                    if (_sha.Length > 0) return _sha;
                    try
                    {
                        using (Stream all = Open())
                        using (var sha = System.Security.Cryptography.SHA256.Create())
                        {
                            if (all != null) _sha = BitConverter.ToString(sha.ComputeHash(all)).Replace("-", "");
                        }
                    }
                    catch { }
                    return _sha;
                }
            }
        }
    }

    public static class LauncherSplash
    {
        private static readonly object _sync = new object();
        private static Dispatcher _dispatcher;
        private static Window _window;
        private static bool _closed;

        public static byte[] GetIconBytes()
        {
            try { return Properties.Resources.AppIcon; }
            catch { return null; }
        }

        internal static void Start(string versionText)
        {
            lock (_sync)
            {
                _closed = false;
            }
            try
            {
                var thread = new Thread(new ParameterizedThreadStart(RunSplash));
                thread.Name = "ZeroHookSplash";
                thread.IsBackground = true;
                thread.SetApartmentState(ApartmentState.STA);
                thread.Start(versionText ?? string.Empty);
            }
            catch
            {
            }
        }

        public static void Close()
        {
            Dispatcher disp;
            Window win;
            lock (_sync)
            {
                _closed = true;
                disp = _dispatcher;
                win = _window;
                _dispatcher = null;
                _window = null;
            }
            if (disp == null) return;
            try
            {
                disp.BeginInvoke(DispatcherPriority.Send, new Action(delegate
                {
                    try { if (win != null) win.Close(); } catch { }
                    try { disp.InvokeShutdown(); } catch { }
                }));
            }
            catch
            {
            }
        }

        private static SolidColorBrush FrozenBrush(byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
            brush.Freeze();
            return brush;
        }

        private static BitmapSource DecodeSplashLogo()
        {
            try
            {
                byte[] iconBytes = Properties.Resources.AppIcon;
                if (iconBytes == null || iconBytes.Length == 0) return null;
                using (var ms = new MemoryStream(iconBytes, false))
                {
                    BitmapDecoder decoder = BitmapDecoder.Create(
                        ms,
                        BitmapCreateOptions.None,
                        BitmapCacheOption.OnLoad);
                    if (decoder == null || decoder.Frames == null || decoder.Frames.Count == 0) return null;

                    BitmapFrame best = decoder.Frames[0];
                    for (int i = 1; i < decoder.Frames.Count; i++)
                    {
                        if (decoder.Frames[i].PixelWidth > best.PixelWidth)
                        {
                            best = decoder.Frames[i];
                        }
                    }
                    return best;
                }
            }
            catch
            {
                return null;
            }
        }

        [DllImport("dwmapi.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

        // Windows 11 rounds the corners of this window like those of the app's other windows, and draws its edge. Windows 10 can't
        // do that and answers with an error: there the window stays square, with an edge of its own.
        private static bool RoundCorners(Window win)
        {
            try
            {
                IntPtr handle = new System.Windows.Interop.WindowInteropHelper(win).EnsureHandle();
                int round = 2;
                if (DwmSetWindowAttribute(handle, 33, ref round, sizeof(int)) != 0) return false;
                int edge = 0x2F2424;    // #24242F, the other way round
                DwmSetWindowAttribute(handle, 34, ref edge, sizeof(int));
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static void RunSplash(object state)
        {
            try
            {
                lock (_sync) { if (_closed) return; }

                BitmapSource splashLogo = DecodeSplashLogo();

                lock (_sync) { if (_closed) return; }

                string versionText = state as string;
                var bgBrush = FrozenBrush(0x00, 0x00, 0x00);
                var borderBrush = FrozenBrush(0x24, 0x24, 0x2F);
                var barTrack = FrozenBrush(0x17, 0x17, 0x1F);
                var barFill = FrozenBrush(0x22, 0xC5, 0x5E);
                var textPrimary = FrozenBrush(0xFF, 0xFF, 0xFF);
                var textMuted = FrozenBrush(0xA1, 0xA1, 0xAE);
                var uiFont = new FontFamily("Segoe UI");

                var root = new Grid();
                root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
                root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

                var body = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(18, 12, 18, 6)
                };

                if (splashLogo != null)
                {
                    var img = new Image
                    {
                        Source = splashLogo,
                        Width = 42,
                        Height = 42,
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(0, 0, 14, 0)
                    };
                    RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                    body.Children.Add(img);
                }

                var textCol = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                var titleRow = new StackPanel { Orientation = Orientation.Horizontal };
                titleRow.Children.Add(new TextBlock
                {
                    Text = "ZeroHook",
                    FontFamily = uiFont,
                    FontSize = 18,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = textPrimary
                });
                if (!string.IsNullOrEmpty(versionText))
                {
                    titleRow.Children.Add(new TextBlock
                    {
                        Text = "v" + versionText,
                        FontFamily = uiFont,
                        FontSize = 12,
                        Foreground = textMuted,
                        VerticalAlignment = VerticalAlignment.Bottom,
                        Margin = new Thickness(8, 0, 0, 2)
                    });
                }
                textCol.Children.Add(titleRow);
                textCol.Children.Add(new TextBlock
                {
                    Text = "Starting...",
                    FontFamily = uiFont,
                    FontSize = 12.5,
                    Foreground = textMuted,
                    Margin = new Thickness(0, 1, 0, 0)
                });
                body.Children.Add(textCol);
                root.Children.Add(body);

                // A short piece with round ends that runs through its track again and again
                var bar = new Grid { Height = 4, Margin = new Thickness(18, 0, 18, 16) };
                var move = new TranslateTransform(-90, 0);
                bar.Children.Add(new Border { Background = barTrack, CornerRadius = new CornerRadius(2) });
                bar.Children.Add(new Border
                {
                    Background = barFill,
                    CornerRadius = new CornerRadius(2),
                    Width = 90,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    RenderTransform = move
                });
                Grid.SetRow(bar, 1);
                root.Children.Add(bar);

                var outer = new Border
                {
                    Background = bgBrush,
                    BorderBrush = borderBrush,
                    BorderThickness = new Thickness(1),
                    Child = root
                };

                var win = new Window
                {
                    Title = "ZeroHook",
                    Width = 344,
                    Height = 104,
                    WindowStyle = WindowStyle.None,
                    ResizeMode = ResizeMode.NoResize,
                    AllowsTransparency = false,
                    WindowStartupLocation = WindowStartupLocation.CenterScreen,
                    ShowInTaskbar = false,
                    Topmost = true,
                    Background = bgBrush,
                    Content = outer
                };

                Dispatcher disp = null;
                try
                {
                    disp = Dispatcher.CurrentDispatcher;
                    // The script's handlers for all windows can't run on this thread, which has no PowerShell: an error here
                    // must not end ZeroHook
                    disp.UnhandledException += delegate(object s, DispatcherUnhandledExceptionEventArgs e) { e.Handled = true; };
                    var safetyTimer = new DispatcherTimer(DispatcherPriority.Normal, disp);
                    safetyTimer.Interval = TimeSpan.FromSeconds(20);
                    safetyTimer.Tick += delegate
                    {
                        safetyTimer.Stop();
                        Close();
                    };
                    win.Closed += delegate
                    {
                        safetyTimer.Stop();
                        lock (_sync)
                        {
                            if (_window == win) _window = null;
                            if (_dispatcher == disp) _dispatcher = null;
                        }
                        try { if (!disp.HasShutdownStarted) disp.InvokeShutdown(); } catch { }
                    };

                    lock (_sync)
                    {
                        if (_closed) return;
                        _dispatcher = disp;
                        _window = win;
                    }

                    safetyTimer.Start();
                    if (RoundCorners(win)) outer.BorderThickness = new Thickness(0);
                    bar.Clip = new RectangleGeometry(new Rect(0, 0, 308 - 2 * outer.BorderThickness.Left, 4), 2, 2);
                    // The main window can be there already
                    lock (_sync)
                    {
                        if (_closed)
                        {
                            safetyTimer.Stop();
                            return;
                        }
                    }
                    win.Show();
                    move.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(-90, 310, new Duration(TimeSpan.FromSeconds(1.6))) { RepeatBehavior = RepeatBehavior.Forever });
                    if (!disp.HasShutdownStarted)
                    {
                        Dispatcher.Run();
                    }
                }
                finally
                {
                    if (disp != null && !disp.HasShutdownStarted)
                    {
                        try { disp.InvokeShutdown(); } catch { }
                    }
                }
            }
            catch
            {
            }
        }
    }

    internal sealed class ZeroHookHost : PSHost
    {
        private readonly Guid _instanceId = Guid.NewGuid();
        private readonly ZeroHookHostUI _ui = new ZeroHookHostUI();
        private readonly Version _version = typeof(ZeroHookHost).Assembly.GetName().Version;

        public int ExitCode { get; private set; }
        public bool ExitRequested { get; private set; }

        public override CultureInfo CurrentCulture { get { return CultureInfo.CurrentCulture; } }
        public override CultureInfo CurrentUICulture { get { return CultureInfo.CurrentUICulture; } }
        public override Guid InstanceId { get { return _instanceId; } }
        public override string Name { get { return "ZeroHook"; } }
        public override PSHostUserInterface UI { get { return _ui; } }
        public override Version Version { get { return _version; } }

        public override void EnterNestedPrompt() { }
        public override void ExitNestedPrompt() { }
        public override void NotifyBeginApplication() { }
        public override void NotifyEndApplication() { }

        public override void SetShouldExit(int exitCode)
        {
            ExitCode = exitCode;
            ExitRequested = true;
        }
    }

    internal sealed class ZeroHookHostUI : PSHostUserInterface
    {
        private readonly ZeroHookRawUI _rawUi = new ZeroHookRawUI();

        public override PSHostRawUserInterface RawUI { get { return _rawUi; } }

        public override Dictionary<string, PSObject> Prompt(string caption, string message, Collection<FieldDescription> descriptions)
        {
            return new Dictionary<string, PSObject>();
        }

        public override int PromptForChoice(string caption, string message, Collection<ChoiceDescription> choices, int defaultChoice)
        {
            return defaultChoice;
        }

        public override PSCredential PromptForCredential(string caption, string message, string userName, string targetName)
        {
            return null;
        }

        public override PSCredential PromptForCredential(string caption, string message, string userName, string targetName, PSCredentialTypes allowedCredentialTypes, PSCredentialUIOptions options)
        {
            return null;
        }

        public override string ReadLine() { return string.Empty; }
        public override SecureString ReadLineAsSecureString() { return new SecureString(); }
        public override void Write(string value) { }
        public override void Write(ConsoleColor foregroundColor, ConsoleColor backgroundColor, string value) { }
        public override void WriteDebugLine(string message) { }
        public override void WriteErrorLine(string value) { }
        public override void WriteLine() { }
        public override void WriteLine(string value) { }
        public override void WriteLine(ConsoleColor foregroundColor, ConsoleColor backgroundColor, string value) { }
        public override void WriteProgress(long sourceId, ProgressRecord record) { }
        public override void WriteVerboseLine(string message) { }
        public override void WriteWarningLine(string message) { }
    }

    internal sealed class ZeroHookRawUI : PSHostRawUserInterface
    {
        private System.Management.Automation.Host.Size _bufferSize = new System.Management.Automation.Host.Size(120, 3000);
        private System.Management.Automation.Host.Size _windowSize = new System.Management.Automation.Host.Size(120, 40);
        private Coordinates _cursorPosition = new Coordinates(0, 0);
        private Coordinates _windowPosition = new Coordinates(0, 0);
        private string _windowTitle = "ZeroHook";

        public override ConsoleColor BackgroundColor { get { return ConsoleColor.Black; } set { } }
        public override System.Management.Automation.Host.Size BufferSize { get { return _bufferSize; } set { _bufferSize = value; } }
        public override Coordinates CursorPosition { get { return _cursorPosition; } set { _cursorPosition = value; } }
        public override int CursorSize { get { return 25; } set { } }
        public override ConsoleColor ForegroundColor { get { return ConsoleColor.Gray; } set { } }
        public override bool KeyAvailable { get { return false; } }
        public override System.Management.Automation.Host.Size MaxPhysicalWindowSize { get { return _windowSize; } }
        public override System.Management.Automation.Host.Size MaxWindowSize { get { return _windowSize; } }
        public override Coordinates WindowPosition { get { return _windowPosition; } set { _windowPosition = value; } }
        public override System.Management.Automation.Host.Size WindowSize { get { return _windowSize; } set { _windowSize = value; } }
        public override string WindowTitle { get { return _windowTitle; } set { _windowTitle = value; } }

        public override void FlushInputBuffer() { }
        public override BufferCell[,] GetBufferContents(Rectangle rectangle) { return new BufferCell[0, 0]; }
        public override KeyInfo ReadKey(ReadKeyOptions options) { return new KeyInfo(); }
        public override void ScrollBufferContents(Rectangle source, Coordinates destination, Rectangle clip, BufferCell fill) { }
        public override void SetBufferContents(Coordinates origin, BufferCell[,] contents) { }
        public override void SetBufferContents(Rectangle rectangle, BufferCell fill) { }
    }
}
