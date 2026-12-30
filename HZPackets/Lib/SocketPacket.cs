using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace HZPackets.Lib
{
    public class SocketPacket
    {
        private string type;
        private int socket;
        private int length;
        private byte[] buffer;
        private sockaddr addr;
        private string fromAddr;
        private string toAddr;
        private bool isUdp;
        private string time;

        [StructLayout(LayoutKind.Sequential)]
        public struct in_addr
        {
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 4)]
            public byte[] sin_addr;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct sockaddr
        {
            public short sin_family;
            public ushort sin_port;
            public SocketPacket.in_addr sin_addr;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 8)]
            public byte[] sin_zero;
        }

        public SocketPacket(string type, int socket, int length, byte[] buffer, sockaddr addr)
            : this(type, socket, length, buffer, addr, string.Empty, string.Empty, type == "ST" || type == "RF")
        {
        }

        public SocketPacket(string type, int socket, int length, byte[] buffer, sockaddr addr, string fromAddr, string toAddr, bool isUdp, string time = null)
        {
            this.type = type;
            this.socket = socket;
            this.length = length;
            this.buffer = buffer;
            this.addr = addr;
            this.fromAddr = fromAddr ?? string.Empty;
            this.toAddr = toAddr ?? string.Empty;
            this.isUdp = isUdp;
            this.time = string.IsNullOrEmpty(time) ? DateTime.Now.ToString("HH:mm:ss") : time;
        }

        public string Type
        {
            get { return type; }
            set { type = value; }
        }

        public int Socket
        {
            get { return socket; }
            set { socket = value; }
        }

        public int Length
        {
            get { return length; }
            set { length = value; }
        }

        public byte[] Buffer
        {
            get { return buffer; }
            set { buffer = value; }
        }

        public sockaddr Addr
        {
            get { return addr; }
            set { addr = value; }
        }

        public string FromAddr
        {
            get { return fromAddr; }
            set { fromAddr = value; }
        }

        public string ToAddr
        {
            get { return toAddr; }
            set { toAddr = value; }
        }

        public bool IsUdp
        {
            get { return isUdp; }
            set { isUdp = value; }
        }

        public string Time
        {
            get { return time; }
            set { time = value; }
        }
    }
}
