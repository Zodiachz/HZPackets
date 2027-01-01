using System;
using System.Collections.Concurrent;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

namespace HZPackets.Lib
{
    public class WinSockHook
    {
        private const int MAX_CAPTURE_BYTES = 1048576; // 1 MB safety cap per packet
        private const int SOL_SOCKET = 0xFFFF;
        private const int SO_TYPE = 0x1008;
        private const int SOCK_DGRAM = 2;

        public ConcurrentQueue<SocketPacket> _SocketQueue = new ConcurrentQueue<SocketPacket>();

        public bool Interecept_Recv;
        public bool Interecept_RecvFrom;
        public bool Interecept_Send;
        public bool Interecept_SendTo;
        public bool Display_Recv;
        public bool Display_RecvFrom;
        public bool Display_Send;
        public bool Display_SendTo;
        public bool Display_EnetSend = true;
        public bool Display_EnetRecv = true;
        public bool Reset_CNT;
        public int Interecept_CNT = 0;
        public int Recv_CNT = 0;
        public int Send_CNT = 0;
        public int NativeQueue_CNT = 0;

        public int PendingQueueCount => this._SocketQueue.Count + this.NativeQueue_CNT;

        // Reusable drain buffers (accessed only under _drainLock)
        private bool _loggedFirstCapture = false;
        private readonly object _drainLock = new object();
        private readonly byte[] _fromScratch = new byte[128];
        private readonly byte[] _toScratch = new byte[128];
        private readonly byte[] _dataScratch = new byte[MAX_CAPTURE_BYTES];

        // Native hook DLL handles & delegates (loaded dynamically by exact path for x64 or x86)
        private static readonly object _nativeInitLock = new object();
        private static IntPtr _nativeModule = IntPtr.Zero;
        private static FnSetOptions _fnSetOptions;
        private static FnSetEnetOptions _fnSetEnetOptions;
        private static FnResetCounters _fnResetCounters;
        private static FnStartHook _fnStartHook;
        private static FnStopHook _fnStopHook;
        private static FnGetStats _fnGetStats;
        private static FnPopPacket _fnPopPacket;
        private static FnSendPacket _fnSendPacket;
        private static FnSendEnetPacket _fnSendEnetPacket;
        private static FnGetEnetPeerInfo _fnGetEnetPeerInfo;
        private static FnGetDiagnostic _fnGetDiagnostic;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadLibrary(string lpFileName);

        [DllImport("kernel32.dll", CharSet = CharSet.Ansi, SetLastError = true)]
        private static extern IntPtr GetProcAddress(IntPtr hModule, string procName);

        [DllImport("ws2_32.dll", CallingConvention = CallingConvention.StdCall, SetLastError = true)]
        private static extern int getsockopt(IntPtr s, int level, int optname, out int optval, ref int optlen);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate void FnSetOptions(
            int interceptRecv,
            int interceptRecvFrom,
            int interceptSend,
            int interceptSendTo,
            int displayRecv,
            int displayRecvFrom,
            int displaySend,
            int displaySendTo);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate void FnSetEnetOptions(int displayEnetSend, int displayEnetRecv);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate void FnResetCounters();

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int FnStartHook();

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate void FnStopHook();

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate void FnGetStats(out int queueCnt, out int sendCnt, out int recvCnt, out int interceptCnt);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int FnPopPacket(
            out int typeCode,
            out int isUdp,
            out long socketHandle,
            out int outTimePacked,
            [Out] byte[] fromBuf,
            int fromBufCap,
            [Out] byte[] toBuf,
            int toBufCap,
            [Out] byte[] dataBuf,
            int dataBufCap,
            out int outDataLen);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int FnSendPacket(
            long socketHandle,
            IntPtr data,
            int length,
            [MarshalAs(UnmanagedType.LPStr)] string destIpPort,
            out int outWsaError);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int FnSendEnetPacket(
            int channelID,
            IntPtr data,
            int length,
            int flags,
            out int outEnetError);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int FnGetEnetPeerInfo([Out] byte[] outBuf, int bufCap);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate void FnGetDiagnostic([Out] byte[] outBuf, int bufCap);

        private static T ResolveExport<T>(IntPtr hMod, string name) where T : class
        {
            IntPtr proc = GetProcAddress(hMod, name);
            if (proc == IntPtr.Zero)
            {
                throw new EntryPointNotFoundException($"Missing export '{name}' in native hook DLL");
            }
            return Marshal.GetDelegateForFunctionPointer(proc, typeof(T)) as T;
        }

        private static bool EnsureNativeLoaded()
        {
            if (_nativeModule != IntPtr.Zero) return true;

            lock (_nativeInitLock)
            {
                if (_nativeModule != IntPtr.Zero) return true;

                string dllName = (IntPtr.Size == 8) ? "HZNativeHook64.dll" : "HZNativeHook32.dll";
                string baseDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? string.Empty;
                string fullPath = Path.Combine(baseDir, dllName);

                IntPtr hMod = LoadLibrary(fullPath);
                if (hMod == IntPtr.Zero)
                {
                    int err1 = Marshal.GetLastWin32Error();
                    hMod = LoadLibrary(dllName);
                    if (hMod == IntPtr.Zero)
                    {
                        int err2 = Marshal.GetLastWin32Error();
                        HZLogger.Error($"Failed to load native hook DLL '{fullPath}' (err={err1}) and '{dllName}' (err={err2})");
                        return false;
                    }
                }

                try
                {
                    _fnSetOptions     = ResolveExport<FnSetOptions>(hMod, "HZNative_SetOptions");
                    IntPtr enetOptProc = GetProcAddress(hMod, "HZNative_SetEnetOptions");
                    _fnSetEnetOptions = (enetOptProc != IntPtr.Zero)
                        ? Marshal.GetDelegateForFunctionPointer(enetOptProc, typeof(FnSetEnetOptions)) as FnSetEnetOptions
                        : null;
                    _fnResetCounters  = ResolveExport<FnResetCounters>(hMod, "HZNative_ResetCounters");
                    _fnStartHook     = ResolveExport<FnStartHook>(hMod, "HZNative_StartHook");
                    _fnStopHook      = ResolveExport<FnStopHook>(hMod, "HZNative_StopHook");
                    _fnGetStats      = ResolveExport<FnGetStats>(hMod, "HZNative_GetStats");
                    _fnPopPacket     = ResolveExport<FnPopPacket>(hMod, "HZNative_PopPacket");
                    _fnSendPacket    = ResolveExport<FnSendPacket>(hMod, "HZNative_SendPacket");
                    IntPtr sendEnetProc = GetProcAddress(hMod, "HZNative_SendEnetPacket");
                    _fnSendEnetPacket = (sendEnetProc != IntPtr.Zero)
                        ? Marshal.GetDelegateForFunctionPointer(sendEnetProc, typeof(FnSendEnetPacket)) as FnSendEnetPacket
                        : null;
                    IntPtr peerInfoProc = GetProcAddress(hMod, "HZNative_GetEnetPeerInfo");
                    _fnGetEnetPeerInfo = (peerInfoProc != IntPtr.Zero)
                        ? Marshal.GetDelegateForFunctionPointer(peerInfoProc, typeof(FnGetEnetPeerInfo)) as FnGetEnetPeerInfo
                        : null;
                    _fnGetDiagnostic = ResolveExport<FnGetDiagnostic>(hMod, "HZNative_GetDiagnostic");
                    _nativeModule    = hMod;
                    HZLogger.Info($"Loaded native hook shim: {fullPath} @ 0x{hMod.ToInt64():X}");
                    return true;
                }
                catch (Exception ex)
                {
                    HZLogger.Error($"Failed to bind exports from '{fullPath}': {ex.Message}");
                    return false;
                }
            }
        }

        private static string DecodeCString(byte[] buf)
        {
            if (buf == null || buf.Length == 0) return string.Empty;
            int len = 0;
            while (len < buf.Length && buf[len] != 0) len++;
            return len > 0 ? Encoding.ASCII.GetString(buf, 0, len) : string.Empty;
        }

        private static string MapTypeCode(int typeCode)
        {
            switch (typeCode)
            {
                case 0: return "S";
                case 1: return "R";
                case 2: return "ST";
                case 3: return "RF";
                case 4: return "ES";
                case 5: return "ER";
                default: return "S";
            }
        }

        public static bool IsUdpSocket(IntPtr s)
        {
            try
            {
                int sockType = 0;
                int optLen = 4;
                if (getsockopt(s, SOL_SOCKET, SO_TYPE, out sockType, ref optLen) == 0)
                {
                    return sockType == SOCK_DGRAM;
                }
            }
            catch
            {
            }
            return false;
        }

        public void SyncStats()
        {
            if (_nativeModule == IntPtr.Zero || _fnGetStats == null) return;
            try
            {
                int qCnt, sCnt, rCnt, iCnt;
                _fnGetStats(out qCnt, out sCnt, out rCnt, out iCnt);
                this.NativeQueue_CNT = qCnt;
                this.Send_CNT = sCnt;
                this.Recv_CNT = rCnt;
                this.Interecept_CNT = iCnt;
            }
            catch
            {
            }
        }

        public int DrainToQueue(int maxPackets = 256)
        {
            if (_nativeModule == IntPtr.Zero || _fnPopPacket == null) return 0;

            int popped = 0;
            lock (_drainLock)
            {
                while (popped < maxPackets)
                {
                    int typeCode, isUdp, timePacked, dataLen;
                    long sockHandle;
                    int hasPkt = _fnPopPacket(
                        out typeCode,
                        out isUdp,
                        out sockHandle,
                        out timePacked,
                        _fromScratch,
                        _fromScratch.Length,
                        _toScratch,
                        _toScratch.Length,
                        _dataScratch,
                        _dataScratch.Length,
                        out dataLen);

                    if (hasPkt == 0) break;

                    if (dataLen > 0)
                    {
                        byte[] payload = new byte[dataLen];
                        Buffer.BlockCopy(_dataScratch, 0, payload, 0, dataLen);
                        string fromAddr = DecodeCString(_fromScratch);
                        string toAddr = DecodeCString(_toScratch);
                        int hh = (timePacked / 10000) % 100;
                        int mm = (timePacked / 100) % 100;
                        int ss = timePacked % 100;
                        string timeStr = $"{hh:D2}:{mm:D2}:{ss:D2}";
                        int sockInt = unchecked((int)sockHandle);
                        SocketPacket pkt = new SocketPacket(
                            MapTypeCode(typeCode),
                            sockInt,
                            dataLen,
                            payload,
                            new SocketPacket.sockaddr(),
                            fromAddr,
                            toAddr,
                            isUdp != 0,
                            timeStr);
                        this._SocketQueue.Enqueue(pkt);
                        popped++;
                    }
                }
            }

            SyncStats();
            if (popped > 0 && !_loggedFirstCapture)
            {
                _loggedFirstCapture = true;
                HZLogger.Info($"Live traffic captured | {GetDiagnosticSummary()}");
            }
            return popped;
        }

        public string GetDiagnosticSummary()
        {
            if (_nativeModule == IntPtr.Zero || _fnGetDiagnostic == null)
            {
                return "native=not_loaded";
            }
            try
            {
                byte[] buf = new byte[512];
                _fnGetDiagnostic(buf, buf.Length);
                return DecodeCString(buf);
            }
            catch (Exception ex)
            {
                return "diag_err=" + ex.Message;
            }
        }

        public void PushOptionsToNative()
        {
            if (_fnSetOptions != null)
            {
                _fnSetOptions(
                    this.Interecept_Recv ? 1 : 0,
                    this.Interecept_RecvFrom ? 1 : 0,
                    this.Interecept_Send ? 1 : 0,
                    this.Interecept_SendTo ? 1 : 0,
                    this.Display_Recv ? 1 : 0,
                    this.Display_RecvFrom ? 1 : 0,
                    this.Display_Send ? 1 : 0,
                    this.Display_SendTo ? 1 : 0);
            }
            if (_fnSetEnetOptions != null)
            {
                _fnSetEnetOptions(
                    this.Display_EnetSend ? 1 : 0,
                    this.Display_EnetRecv ? 1 : 0);
            }
        }

        private void ResetCNT()
        {
            if (this.Reset_CNT)
            {
                this.Interecept_CNT = 0;
                this.Recv_CNT = 0;
                this.Send_CNT = 0;
                this.NativeQueue_CNT = 0;
                SocketPacket ignored;
                while (this._SocketQueue.TryDequeue(out ignored)) { }
                if (_fnResetCounters != null)
                {
                    _fnResetCounters();
                }
            }
        }

        public bool SendPacket(int socket, IntPtr buffer, int length, string destIpPort = null)
        {
            if (buffer == IntPtr.Zero || length <= 0) return false;
            if (!EnsureNativeLoaded() || _fnSendPacket == null) return false;

            int wsaErr;
            int ok = _fnSendPacket(socket, buffer, length, destIpPort, out wsaErr);
            if (ok == 0)
            {
                HZLogger.Error($"SendPacket failed sock={socket} dest={destIpPort ?? "-"} len={length} wsaErr={wsaErr}");
                return false;
            }
            return true;
        }

        private static string DescribeEnetError(int code)
        {
            switch (code)
            {
                case -1: return "enet_peer_send failed";
                case -100: return "empty payload";
                case -101: return "enet.dll not resolved (start capture first)";
                case -102: return "no game ENet peer captured yet (turn Capture on and wait for traffic)";
                case -103: return "enet_packet_create failed";
                default: return code < 0 ? "enet error" : "ok";
            }
        }

        public string GetEnetPeerInfo()
        {
            if (_fnGetEnetPeerInfo == null) return "n/a";
            try
            {
                byte[] buf = new byte[128];
                _fnGetEnetPeerInfo(buf, buf.Length);
                return DecodeCString(buf);
            }
            catch { return "err"; }
        }

        // Replay a raw application payload through the live ENet peer (e.g. spawn_car on channel 0).
        // flags: 1 = ENET_PACKET_FLAG_RELIABLE.
        public bool SendEnetPacket(int channel, IntPtr buffer, int length, int flags = 1)
        {
            if (buffer == IntPtr.Zero || length <= 0) return false;
            if (!EnsureNativeLoaded() || _fnSendEnetPacket == null)
            {
                HZLogger.Error("SendEnetPacket failed: native export HZNative_SendEnetPacket missing (old HZNativeHook DLL?)");
                return false;
            }

            int enetErr;
            int ok = _fnSendEnetPacket(channel, buffer, length, flags, out enetErr);
            if (ok == 0)
            {
                HZLogger.Error($"SendEnetPacket failed ch={channel} len={length} flags={flags} enetErr={enetErr} ({DescribeEnetError(enetErr)})");
                return false;
            }
            HZLogger.Info($"SendEnetPacket OK ch={channel} len={length} flags={flags} peer={GetEnetPeerInfo()}");
            return true;
        }

        public void StartHook()
        {
            HZLogger.Info("StartHook() called (pure native hook mode)");
            if (!EnsureNativeLoaded())
            {
                HZLogger.Error("StartHook() aborted: native hook shim failed to load");
                return;
            }

            this.StopHook();
            this.ResetCNT();
            this._loggedFirstCapture = false;
            this.PushOptionsToNative();

            int mask = _fnStartHook();
            HZLogger.Info($"StartHook() completed | installedMask=0x{mask:X} (expected 0x1FF) | {GetDiagnosticSummary()}");
            if (mask != 0x1FF)
            {
                HZLogger.Error($"Some Winsock hooks did not install: mask=0x{mask:X}");
            }
        }

        public void StopHook()
        {
            if (_nativeModule == IntPtr.Zero || _fnStopHook == null) return;
            string diagBefore = GetDiagnosticSummary();
            _fnStopHook();
            SyncStats();
            HZLogger.Info($"StopHook() completed | {diagBefore}");
        }
    }
}
