using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace HZPackets.Lib
{
    public class SocketOperation
    {
        private const short AF_INET = 2;
        private const short AF_INET6 = 23;

        public bool Filter_Size = false;
        public bool Filter_Socket = false;
        public bool Filter_IP = false;
        public bool Filter_Packet = false;
        public string Filter_Size_From = string.Empty;
        public string Filter_Size_To = string.Empty;
        public string Filter_Socket_txt = string.Empty;
        public string Filter_IP_txt = string.Empty;
        public string Filter_Packet_txt = string.Empty;

        [DllImport("ws2_32.dll")]
        private static extern IntPtr inet_ntoa(SocketPacket.in_addr a);
        [DllImport("ws2_32.dll")]
        private static extern ushort ntohs(ushort netshort);

        [DllImport("ws2_32.dll")]
        private static extern int getsockname(IntPtr s, byte[] address, ref int namelen);
        [DllImport("ws2_32.dll")]
        private static extern int getpeername(IntPtr s, byte[] address, ref int namelen);

        /// <summary>
        /// Convert bytes to binary string
        /// </summary>
        /// <param name="buffer">Byte array</param>
        /// <returns>Binary string</returns>
        public string Byte_To_Bin(byte[] buffer)
        {
            StringBuilder sb = new StringBuilder(buffer.Length * 9);
            foreach (byte b in buffer)
            {
                string strTemp = Convert.ToString(b, 2).PadLeft(8, '0');
                sb.Append(strTemp).Append(' ');
            }
            return sb.ToString();
        }

        /// <summary>
        /// Convert bytes to decimal string
        /// </summary>
        /// <param name="buffer">Byte array</param>
        /// <returns>Decimal string</returns>
        public string Byte_To_Dec(byte[] buffer)
        {
            StringBuilder sb = new StringBuilder(buffer.Length * 4);
            foreach (byte b in buffer)
            {
                sb.Append(b.ToString("D3")).Append(' ');
            }
            return sb.ToString();
        }

        /// <summary>
        /// Convert bytes to default-encoded string
        /// </summary>
        /// <param name="buffer">Byte array</param>
        /// <returns>Decoded string</returns>
        public string Byte_To_Default(byte[] buffer)
        {
            return Encoding.Default.GetString(buffer);
        }

        /// <summary>
        /// Convert bytes to GB2312 string
        /// </summary>
        /// <param name="buffer">Byte array</param>
        /// <returns>GB2312 string</returns>
        public string Byte_To_GB2312(byte[] buffer)
        {
            return Encoding.GetEncoding("gb2312").GetString(buffer);
        }

        /// <summary>
        /// Convert bytes to hexadecimal string
        /// </summary>
        /// <param name="buffer">Byte array</param>
        /// <returns>Hexadecimal string</returns>
        public string Byte_To_Hex(byte[] buffer)
        {
            StringBuilder sb = new StringBuilder(buffer.Length * 3);
            foreach (byte b in buffer)
            {
                sb.Append(b.ToString("X2")).Append(' ');
            }
            return sb.ToString();
        }

        /// <summary>
        /// Convert bytes to Unicode (UTF-16) string
        /// </summary>
        /// <param name="buffer">Byte array</param>
        /// <returns>Unicode string</returns>
        public string Byte_To_Unicode(byte[] buffer)
        {
            return Encoding.GetEncoding("utf-16").GetString(buffer);
        }

        /// <summary>
        /// Convert bytes to UTF-8 string
        /// </summary>
        /// <param name="buffer">Byte array</param>
        /// <returns>UTF-8 string</returns>
        public string Byte_To_UTF8(byte[] buffer)
        {
            return Encoding.GetEncoding("utf-8").GetString(buffer);
        }

        private bool DoFilter_IP(string sIP_From, string sIP_To)
        {
            if (this.Filter_IP)
            {
                try
                {
                    string[] strArray = this.Filter_IP_txt.Split(';');
                    foreach (string raw in strArray)
                    {
                        string str = raw.Trim();
                        if (string.IsNullOrEmpty(str)) continue;
                        if ((sIP_From.IndexOf(str, StringComparison.OrdinalIgnoreCase) >= 0) ||
                            (sIP_To.IndexOf(str, StringComparison.OrdinalIgnoreCase) >= 0))
                        {
                            return true;
                        }
                    }
                }
                catch
                {
                }
            }
            return false;
        }

        private bool DoFilter_Packet(string sPacket)
        {
            if (this.Filter_Packet)
            {
                try
                {
                    string[] strArray = this.Filter_Packet_txt.Split(';');
                    foreach (string raw in strArray)
                    {
                        string str = raw.Trim();
                        if (string.IsNullOrEmpty(str)) continue;
                        if (sPacket.IndexOf(str, StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            return true;
                        }
                    }
                }
                catch
                {
                }
            }
            return false;
        }

        private bool DoFilter_Size(int iLength)
        {
            bool flag = false;
            if (this.Filter_Size)
            {
                try
                {
                    int size_from = int.Parse(this.Filter_Size_From);
                    int size_to = int.Parse(this.Filter_Size_To);
                    if ((iLength >= size_from) && (iLength <= size_to))
                    {
                        return false;
                    }
                    flag = true;
                }
                catch
                {
                }
            }
            return flag;
        }

        private bool DoFilter_Socket(int iSocket)
        {
            if (this.Filter_Socket)
            {
                try
                {
                    string[] strArray = this.Filter_Socket_txt.Split(';');
                    foreach (string raw in strArray)
                    {
                        string str = raw.Trim();
                        if (string.IsNullOrEmpty(str)) continue;
                        if (iSocket == int.Parse(str))
                        {
                            return true;
                        }
                    }
                }
                catch
                {
                }
            }
            return false;
        }

        public bool Filter(SocketPacket s)
        {
            int socket = s.Socket;
            byte[] buffer = s.Buffer;
            int length = s.Length;
            string sIP_From = !string.IsNullOrEmpty(s.FromAddr) ? s.FromAddr : this.GetSocketIP(socket, "F");
            string sIP_To = !string.IsNullOrEmpty(s.ToAddr) ? s.ToAddr : this.GetSocketIP(socket, "T");
            if (this.DoFilter_Size(length))
            {
                return false;
            }
            if (this.DoFilter_Socket(socket))
            {
                return false;
            }
            if (this.DoFilter_IP(sIP_From, sIP_To))
            {
                return false;
            }
            if (this.Filter_Packet)
            {
                string sPacket = this.Byte_To_Hex(buffer);
                if (this.DoFilter_Packet(sPacket))
                {
                    return false;
                }
            }
            return true;
        }

        public bool Filter_Default(SocketPacket s)
        {
            string sIP_From = !string.IsNullOrEmpty(s.FromAddr) ? s.FromAddr : this.GetSocketIP(s.Socket, "F");
            string sIP_To = !string.IsNullOrEmpty(s.ToAddr) ? s.ToAddr : this.GetSocketIP(s.Socket, "T");
            if (sIP_From.Equals("0.0.0.0:0") || sIP_To.Equals("0.0.0.0:0"))
            {
                return false;
            }
            return true;
        }

        private string GetAddr_IP(SocketPacket.in_addr in_Addr)
        {
            return Marshal.PtrToStringAnsi(inet_ntoa(in_Addr));
        }

        private string GetAddr_Port(ushort NetPort)
        {
            return ntohs(NetPort).ToString();
        }

        public static string ParseSockAddr(byte[] raw, int len)
        {
            if (raw == null || len < 4)
            {
                return "0.0.0.0:0";
            }

            short family = BitConverter.ToInt16(raw, 0);
            ushort port = (ushort)((raw[2] << 8) | raw[3]);

            if (family == AF_INET && len >= 8)
            {
                byte[] ipBytes = new byte[4];
                Buffer.BlockCopy(raw, 4, ipBytes, 0, 4);
                IPAddress ip = new IPAddress(ipBytes);
                return ip.ToString() + ":" + port.ToString();
            }
            else if (family == AF_INET6 && len >= 24)
            {
                byte[] ipBytes = new byte[16];
                Buffer.BlockCopy(raw, 8, ipBytes, 0, 16);
                IPAddress ip = new IPAddress(ipBytes);
                if (ip.IsIPv4MappedToIPv6)
                {
                    return ip.MapToIPv4().ToString() + ":" + port.ToString();
                }
                return "[" + ip.ToString() + "]:" + port.ToString();
            }

            return "0.0.0.0:0";
        }

        public static string ParseSockAddrPtr(IntPtr addrPtr, int addrLen)
        {
            if (addrPtr == IntPtr.Zero || addrLen < 8)
            {
                return "0.0.0.0:0";
            }

            try
            {
                int copyLen = Math.Min(addrLen, 28);
                byte[] raw = new byte[copyLen];
                Marshal.Copy(addrPtr, raw, 0, copyLen);
                return ParseSockAddr(raw, copyLen);
            }
            catch
            {
                return "0.0.0.0:0";
            }
        }

        public static string GetSocketEndpoint(IntPtr s, bool peer)
        {
            try
            {
                byte[] raw = new byte[28];
                int namelen = raw.Length;
                int ret = peer ? getpeername(s, raw, ref namelen) : getsockname(s, raw, ref namelen);
                if (ret == 0 && namelen >= 8)
                {
                    return ParseSockAddr(raw, namelen);
                }
            }
            catch
            {
            }
            return "0.0.0.0:0";
        }

        public static bool TryBuildSockAddr(string ipPort, out byte[] sockAddr)
        {
            sockAddr = null;
            if (string.IsNullOrWhiteSpace(ipPort))
            {
                return false;
            }

            try
            {
                string ipStr;
                string portStr;
                ipPort = ipPort.Trim();
                if (ipPort.StartsWith("["))
                {
                    int closeIdx = ipPort.IndexOf(']');
                    if (closeIdx < 0 || closeIdx + 2 >= ipPort.Length || ipPort[closeIdx + 1] != ':')
                    {
                        return false;
                    }
                    ipStr = ipPort.Substring(1, closeIdx - 1);
                    portStr = ipPort.Substring(closeIdx + 2);
                }
                else
                {
                    int colonIdx = ipPort.LastIndexOf(':');
                    if (colonIdx <= 0 || colonIdx + 1 >= ipPort.Length)
                    {
                        return false;
                    }
                    ipStr = ipPort.Substring(0, colonIdx);
                    portStr = ipPort.Substring(colonIdx + 1);
                }

                IPAddress ip;
                int port;
                if (!IPAddress.TryParse(ipStr, out ip) || !int.TryParse(portStr, out port) || port <= 0 || port > 65535)
                {
                    return false;
                }

                if (ip.Equals(IPAddress.Any) || ip.Equals(IPAddress.IPv6Any))
                {
                    return false;
                }

                if (ip.AddressFamily == AddressFamily.InterNetwork)
                {
                    sockAddr = new byte[16];
                    sockAddr[0] = (byte)(AF_INET & 0xFF);
                    sockAddr[1] = (byte)((AF_INET >> 8) & 0xFF);
                    sockAddr[2] = (byte)((port >> 8) & 0xFF);
                    sockAddr[3] = (byte)(port & 0xFF);
                    byte[] ipBytes = ip.GetAddressBytes();
                    Buffer.BlockCopy(ipBytes, 0, sockAddr, 4, 4);
                    return true;
                }
                else if (ip.AddressFamily == AddressFamily.InterNetworkV6)
                {
                    sockAddr = new byte[28];
                    sockAddr[0] = (byte)(AF_INET6 & 0xFF);
                    sockAddr[1] = (byte)((AF_INET6 >> 8) & 0xFF);
                    sockAddr[2] = (byte)((port >> 8) & 0xFF);
                    sockAddr[3] = (byte)(port & 0xFF);
                    byte[] ipBytes = ip.GetAddressBytes();
                    Buffer.BlockCopy(ipBytes, 0, sockAddr, 8, 16);
                    return true;
                }
            }
            catch
            {
            }

            return false;
        }

        public string GetSocketIP(int iSocket, string sIP_Type)
        {
            return GetSocketEndpoint(new IntPtr(iSocket), sIP_Type.Equals("T"));
        }

        public string GetSocketIP(SocketPacket.in_addr in_Addr, ushort NetPort)
        {
            string sIP = this.GetAddr_IP(in_Addr);
            string sPort = this.GetAddr_Port(NetPort);
            return (sIP + ":" + sPort);
        }

        public string GetValueByIndex_HEX(string sHex, int iIndex)
        {
            string hexString = string.Empty;
            try
            {
                string[] strArray = sHex.Split(' ');
                if (strArray.Length > iIndex)
                {
                    hexString = strArray[iIndex];
                }
            }
            catch
            {
            }
            return hexString;
        }

        public string GetValueByLen_HEX(string sHex, int iLen)
        {
            string hexString = string.Empty;
            try
            {
                hexString = (Convert.ToInt32(sHex, 0x10) + iLen).ToString("X2");
            }
            catch
            {
            }
            return hexString;
        }

        public byte[] Hex_To_Byte(string hexString)
        {
            hexString = hexString.Replace(" ", "").Replace("\r", "").Replace("\n", "").Replace("\t", "");
            if ((hexString.Length % 2) != 0)
            {
                hexString = hexString + "0";
            }
            byte[] buffer = new byte[hexString.Length / 2];
            for (int i = 0; i < buffer.Length; i++)
            {
                buffer[i] = Convert.ToByte(hexString.Substring(i * 2, 2), 0x10);
            }
            return buffer;
        }

        public string ReplaceValueByIndexAndLen_HEX(string sHex, int iIndex, int iLen)
        {
            string strResult = string.Empty;
            try
            {
                string hexString = this.GetValueByIndex_HEX(sHex, iIndex);
                string sHexValue = this.GetValueByLen_HEX(hexString, iLen);
                int startIndex = iIndex * 3;
                strResult = sHex.Remove(startIndex, 2).Insert(startIndex, sHexValue);
            }
            catch
            {
            }
            return strResult;
        }
    }
}
