using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace HZPackets.Lib
{
    public static class HZLogger
    {
        private static readonly object _lock = new object();
        private static string _logPath;
        private static bool _handlersInstalled = false;
        private static IntPtr _vehHandle = IntPtr.Zero;
        private static VectoredExceptionHandler _vehDelegate; // pinned against GC

        [ThreadStatic]
        private static bool _inVeh;

        private const uint EXCEPTION_ACCESS_VIOLATION = 0xC0000005;
        private const uint EXCEPTION_ARRAY_BOUNDS_EXCEEDED = 0xC000008C;
        private const uint EXCEPTION_ILLEGAL_INSTRUCTION = 0xC000001D;
        private const uint EXCEPTION_STACK_OVERFLOW = 0xC00000FD;
        private const uint EXCEPTION_INT_DIVIDE_BY_ZERO = 0xC0000094;
        private const uint EXCEPTION_PRIV_INSTRUCTION = 0xC0000096;
        private const uint STATUS_STACK_BUFFER_OVERRUN = 0xC0000409;
        private const int EXCEPTION_CONTINUE_SEARCH = 0;

        private const uint GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS = 0x00000004;
        private const uint GET_MODULE_HANDLE_EX_FLAG_UNCHANGED_REFCOUNT = 0x00000002;

        [StructLayout(LayoutKind.Sequential)]
        private struct EXCEPTION_RECORD
        {
            public uint ExceptionCode;
            public uint ExceptionFlags;
            public IntPtr ExceptionRecord;
            public IntPtr ExceptionAddress;
            public uint NumberParameters;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 15)]
            public IntPtr[] ExceptionInformation;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct EXCEPTION_POINTERS
        {
            public IntPtr ExceptionRecord;
            public IntPtr ContextRecord;
        }

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int VectoredExceptionHandler(IntPtr exceptionPointers);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr AddVectoredExceptionHandler(uint first, VectoredExceptionHandler handler);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern uint RemoveVectoredExceptionHandler(IntPtr handle);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetModuleHandleEx(uint dwFlags, IntPtr lpModuleName, out IntPtr phModule);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern uint GetModuleFileName(IntPtr hModule, StringBuilder lpFilename, uint nSize);

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentThreadId();

        public static string LogPath
        {
            get
            {
                if (_logPath == null)
                {
                    InitPath();
                }
                return _logPath;
            }
        }

        private static void InitPath()
        {
            try
            {
                string dllDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
                if (!string.IsNullOrEmpty(dllDir))
                {
                    string candidate = Path.Combine(dllDir, "hz_packets.log");
                    File.AppendAllText(candidate, string.Empty);
                    _logPath = candidate;
                    return;
                }
            }
            catch
            {
            }

            try
            {
                string fallbackDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "HZPackets");
                Directory.CreateDirectory(fallbackDir);
                _logPath = Path.Combine(fallbackDir, "hz_packets.log");
            }
            catch
            {
                _logPath = Path.Combine(Path.GetTempPath(), "hz_packets.log");
            }
        }

        public static void InstallCrashHandlers()
        {
            lock (_lock)
            {
                if (_handlersInstalled) return;
                _handlersInstalled = true;
            }

            try
            {
                Process p = Process.GetCurrentProcess();
                Info($"=== HZPACKETS SESSION START | proc={p.ProcessName} pid={p.Id} bits={(IntPtr.Size == 8 ? 64 : 32)} clr={Environment.Version} log={LogPath} ===");
            }
            catch { }

            try
            {
                AppDomain.CurrentDomain.UnhandledException += (s, e) =>
                {
                    Error($"[UNHANDLED_EXCEPTION] isTerminating={e.IsTerminating} ex={e.ExceptionObject}");
                };
            }
            catch { }

            try
            {
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += (s, e) =>
                {
                    Error($"[UI_THREAD_EXCEPTION] ex={e.Exception}");
                };
            }
            catch { }

            try
            {
                _vehDelegate = new VectoredExceptionHandler(OnVectoredException);
                _vehHandle = AddVectoredExceptionHandler(1, _vehDelegate);
                Info($"VEH crash handler installed handle=0x{_vehHandle.ToInt64():X}");
            }
            catch (Exception ex)
            {
                Error("Failed to install VEH handler: " + ex.Message);
            }
        }

        public static void UninstallCrashHandlers()
        {
            try
            {
                if (_vehHandle != IntPtr.Zero)
                {
                    RemoveVectoredExceptionHandler(_vehHandle);
                    _vehHandle = IntPtr.Zero;
                }
            }
            catch { }
        }

        private static string ResolveModule(IntPtr addr)
        {
            if (addr == IntPtr.Zero) return "0x0";
            try
            {
                IntPtr hMod;
                if (GetModuleHandleEx(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS | GET_MODULE_HANDLE_EX_FLAG_UNCHANGED_REFCOUNT, addr, out hMod) && hMod != IntPtr.Zero)
                {
                    StringBuilder sb = new StringBuilder(512);
                    GetModuleFileName(hMod, sb, (uint)sb.Capacity);
                    string modName = Path.GetFileName(sb.ToString());
                    long rva = addr.ToInt64() - hMod.ToInt64();
                    return $"{modName}+0x{rva:X} (0x{addr.ToInt64():X})";
                }
            }
            catch { }
            return $"0x{addr.ToInt64():X}";
        }

        private static int OnVectoredException(IntPtr exceptionPointers)
        {
            if (_inVeh) return EXCEPTION_CONTINUE_SEARCH;
            _inVeh = true;
            try
            {
                if (exceptionPointers == IntPtr.Zero) return EXCEPTION_CONTINUE_SEARCH;
                EXCEPTION_POINTERS ep = (EXCEPTION_POINTERS)Marshal.PtrToStructure(exceptionPointers, typeof(EXCEPTION_POINTERS));
                if (ep.ExceptionRecord == IntPtr.Zero) return EXCEPTION_CONTINUE_SEARCH;
                EXCEPTION_RECORD rec = (EXCEPTION_RECORD)Marshal.PtrToStructure(ep.ExceptionRecord, typeof(EXCEPTION_RECORD));

                uint code = rec.ExceptionCode;
                if (code == EXCEPTION_ACCESS_VIOLATION ||
                    code == EXCEPTION_STACK_OVERFLOW ||
                    code == EXCEPTION_ILLEGAL_INSTRUCTION ||
                    code == EXCEPTION_PRIV_INSTRUCTION ||
                    code == EXCEPTION_ARRAY_BOUNDS_EXCEEDED ||
                    code == EXCEPTION_INT_DIVIDE_BY_ZERO ||
                    code == STATUS_STACK_BUFFER_OVERRUN)
                {
                    string extra = string.Empty;
                    if (code == EXCEPTION_ACCESS_VIOLATION && rec.NumberParameters >= 2 && rec.ExceptionInformation != null)
                    {
                        long op = rec.ExceptionInformation[0].ToInt64();
                        long faultAddr = rec.ExceptionInformation[1].ToInt64();
                        extra = $" op={(op == 0 ? "READ" : (op == 1 ? "WRITE" : "EXEC"))} faultAddr=0x{faultAddr:X}";
                    }
                    string loc = ResolveModule(rec.ExceptionAddress);
                    WriteRaw("CRASH", $"[VEH] code=0x{code:X8} at={loc}{extra} tid={GetCurrentThreadId()}");
                }
            }
            catch
            {
            }
            finally
            {
                _inVeh = false;
            }
            return EXCEPTION_CONTINUE_SEARCH;
        }

        public static void Info(string msg)
        {
            WriteRaw("INFO", msg);
        }

        public static void Error(string msg)
        {
            WriteRaw("ERROR", msg);
        }

        private static void WriteRaw(string level, string msg)
        {
            try
            {
                string line = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] [T:{GetCurrentThreadId()}] [{level}] {msg}{Environment.NewLine}";
                lock (_lock)
                {
                    File.AppendAllText(LogPath, line, Encoding.UTF8);
                }
            }
            catch
            {
            }
        }
    }
}
