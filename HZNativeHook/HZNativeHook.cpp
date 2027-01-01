#define WIN32_LEAN_AND_MEAN
#include <winsock2.h>
#include <ws2tcpip.h>
#include <windows.h>
#include <stdint.h>
#include <stddef.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include "mini_detour.h"

#pragma comment(lib, "ws2_32.lib")

namespace {

constexpr int MAX_CAPTURE_BYTES = 1048576; // 1 MB safety cap per packet
constexpr int MAX_QUEUE_PACKETS = 8192;
constexpr int MAX_PENDING_OV    = 4096;
constexpr int MAX_WSABUFS       = 64;

enum PacketTypeCode : int {
    PKT_SEND      = 0, // "S"
    PKT_RECV      = 1, // "R"
    PKT_SENDTO    = 2, // "ST"
    PKT_RECVFROM  = 3, // "RF"
    PKT_ENET_SEND = 4, // "ES"
    PKT_ENET_RECV = 5  // "ER"
};

struct QueuedPacket {
    int typeCode;
    int isUdp;
    int64_t socketHandle;
    int timePacked; // HH*10000 + MM*100 + SS (local time at capture)
    char fromAddr[64];
    char toAddr[64];
    int length;
    uint8_t* data;
};

struct PendingRecvEntry {
    LPOVERLAPPED key;
    SOCKET s;
    uint32_t bufCount;
    CHAR* bufPtrs[MAX_WSABUFS];
    ULONG bufLens[MAX_WSABUFS];
    sockaddr* fromPtr;
    INT* fromLenPtr;
    bool isRecvFrom;
    bool isUdp;
    DWORD createdTick;
};

// Function pointer typedefs
typedef int (WSAAPI* fn_send)(SOCKET, const char*, int, int);
typedef int (WSAAPI* fn_recv)(SOCKET, char*, int, int);
typedef int (WSAAPI* fn_sendto)(SOCKET, const char*, int, int, const sockaddr*, int);
typedef int (WSAAPI* fn_recvfrom)(SOCKET, char*, int, int, sockaddr*, int*);
typedef int (WSAAPI* fn_WSASend)(SOCKET, LPWSABUF, DWORD, LPDWORD, DWORD, LPWSAOVERLAPPED, LPWSAOVERLAPPED_COMPLETION_ROUTINE);
typedef int (WSAAPI* fn_WSARecv)(SOCKET, LPWSABUF, DWORD, LPDWORD, LPDWORD, LPWSAOVERLAPPED, LPWSAOVERLAPPED_COMPLETION_ROUTINE);
typedef int (WSAAPI* fn_WSASendTo)(SOCKET, LPWSABUF, DWORD, LPDWORD, DWORD, const sockaddr*, int, LPWSAOVERLAPPED, LPWSAOVERLAPPED_COMPLETION_ROUTINE);
typedef int (WSAAPI* fn_WSARecvFrom)(SOCKET, LPWSABUF, DWORD, LPDWORD, LPDWORD, sockaddr*, LPINT, LPWSAOVERLAPPED, LPWSAOVERLAPPED_COMPLETION_ROUTINE);
typedef BOOL (WSAAPI* fn_WSAGetOverlappedResult)(SOCKET, LPWSAOVERLAPPED, LPDWORD, BOOL, LPDWORD);

// Originals
static fn_send                  orig_send                  = nullptr;
static fn_recv                  orig_recv                  = nullptr;
static fn_sendto                orig_sendto                = nullptr;
static fn_recvfrom              orig_recvfrom              = nullptr;
static fn_WSASend               orig_WSASend               = nullptr;
static fn_WSARecv               orig_WSARecv               = nullptr;
static fn_WSASendTo             orig_WSASendTo             = nullptr;
static fn_WSARecvFrom           orig_WSARecvFrom           = nullptr;
static fn_WSAGetOverlappedResult orig_WSAGetOverlappedResult = nullptr;

// Hook slots
static MiniDetour::HookEntry g_hooks[9] = {};
static uint8_t* g_trampPage = nullptr;
static SRWLOCK g_hookLock = SRWLOCK_INIT;
static volatile LONG g_hooksActive = 0;

// ENet hook state (optional, activates whenever enet.dll is loaded in target process)
struct ENetAddressRaw {
    uint16_t family;
    uint16_t port;
    union {
        uint8_t  bytes[24];
        uint32_t u32[6];
    } host;
};

struct ENetPacketRaw {
    size_t   referenceCount;
    uint32_t flags;
    uint8_t* data;
    size_t   dataLength;
    void*    freeCallback;
    void*    userData;
};

struct ENetPeerRaw {
    void*          dispatchListNext;
    void*          dispatchListPrev;
    void*          host;
    uint16_t       outgoingPeerID;
    uint16_t       incomingPeerID;
    uint32_t       connectID;
    uint8_t        outgoingSessionID;
    uint8_t        incomingSessionID;
    ENetAddressRaw address;
};

struct ENetEventRaw {
    int            type;
    ENetPeerRaw*   peer;
    uint8_t        channelID;
    uint32_t       data;
    ENetPacketRaw* packet;
};

#if defined(_M_X64) || defined(__x86_64__)
static_assert(sizeof(ENetPacketRaw) == 0x30, "ENetPacketRaw x64 size mismatch");
static_assert(offsetof(ENetPacketRaw, data) == 0x10, "ENetPacketRaw::data x64 offset mismatch");
static_assert(offsetof(ENetPacketRaw, dataLength) == 0x18, "ENetPacketRaw::dataLength x64 offset mismatch");
static_assert(offsetof(ENetPeerRaw, address) == 0x24, "ENetPeerRaw::address x64 offset mismatch");
static_assert(sizeof(ENetEventRaw) == 0x20, "ENetEventRaw x64 size mismatch");
static_assert(offsetof(ENetEventRaw, peer) == 0x08, "ENetEventRaw::peer x64 offset mismatch");
static_assert(offsetof(ENetEventRaw, channelID) == 0x10, "ENetEventRaw::channelID x64 offset mismatch");
static_assert(offsetof(ENetEventRaw, packet) == 0x18, "ENetEventRaw::packet x64 offset mismatch");
#endif

typedef int (__cdecl* fn_enet_host_service)(void* host, ENetEventRaw* event, uint32_t timeout);
typedef int (__cdecl* fn_enet_host_check_events)(void* host, ENetEventRaw* event);
typedef int (__cdecl* fn_enet_peer_send)(ENetPeerRaw* peer, uint8_t channelID, ENetPacketRaw* packet);
typedef int (__cdecl* fn_enet_address_get_host_ip)(const ENetAddressRaw* address, char* hostName, size_t nameLength);
typedef void* (__cdecl* fn_enet_packet_create)(const void* data, size_t dataLength, uint32_t flags);
typedef void  (__cdecl* fn_enet_packet_destroy)(void* packet);
typedef void  (__cdecl* fn_enet_host_flush)(void* host);

static fn_enet_host_service        orig_enet_host_service      = nullptr;
static fn_enet_host_check_events   orig_enet_host_check_events = nullptr;
static fn_enet_peer_send           orig_enet_peer_send         = nullptr;
static fn_enet_address_get_host_ip fn_enet_get_host_ip         = nullptr;
static fn_enet_packet_create       fn_enet_pkt_create          = nullptr;
static fn_enet_packet_destroy      fn_enet_pkt_destroy         = nullptr;
static fn_enet_host_flush          pfn_enet_host_flush         = nullptr;
static fn_enet_peer_send           pfn_enet_peer_send_export   = nullptr;
static volatile LONG_PTR           g_enetLastPeer              = 0;
static volatile LONG_PTR           g_enetLastHost              = 0;

static MiniDetour::HookEntry g_enetHooks[3] = {};
static uint8_t* g_enetTrampPage = nullptr;
static HMODULE  g_enetModule = nullptr;
static volatile LONG g_enetHookedMask = 0;
static volatile LONG g_enetLastTryTick = 0;

// Options (updated by UI before StartHook)
static volatile LONG g_optInterceptRecv     = 0;
static volatile LONG g_optInterceptRecvFrom = 0;
static volatile LONG g_optInterceptSend     = 0;
static volatile LONG g_optInterceptSendTo   = 0;
static volatile LONG g_optDisplayRecv       = 1;
static volatile LONG g_optDisplayRecvFrom   = 1;
static volatile LONG g_optDisplaySend       = 1;
static volatile LONG g_optDisplaySendTo     = 1;
static volatile LONG g_optDisplayEnetSend   = 1;
static volatile LONG g_optDisplayEnetRecv   = 1;

// Counters
static volatile LONG g_sendCnt      = 0;
static volatile LONG g_recvCnt      = 0;
static volatile LONG g_enetSendCnt  = 0;
static volatile LONG g_enetRecvCnt  = 0;
static volatile LONG g_interceptCnt = 0;
static volatile LONG g_droppedCnt   = 0;

// Per-hook hit counters (diagnostics)
static volatile LONG g_hitsSend      = 0;
static volatile LONG g_hitsRecv      = 0;
static volatile LONG g_hitsSendTo    = 0;
static volatile LONG g_hitsRecvFrom  = 0;
static volatile LONG g_hitsWSASend   = 0;
static volatile LONG g_hitsWSARecv   = 0;
static volatile LONG g_hitsWSASendTo = 0;
static volatile LONG g_hitsWSARecvFrom = 0;
static volatile LONG g_hitsWSAOverlapped = 0;
static volatile LONG g_hitsEnetService = 0;
static volatile LONG g_hitsEnetCheck   = 0;
static volatile LONG g_hitsEnetSend    = 0;

// Thread-local re-entrancy guards (zero Win32 calls, zero LastError side effects)
static __declspec(thread) int t_hookDepth = 0;
static __declspec(thread) int t_enetDepth = 0;

// Ring queue for captured packets
static SRWLOCK g_queueLock = SRWLOCK_INIT;
static QueuedPacket g_queue[MAX_QUEUE_PACKETS] = {};
static int g_qHead = 0;
static int g_qTail = 0;
static volatile LONG g_qCount = 0;

// Pending overlapped recv table
static SRWLOCK g_pendingLock = SRWLOCK_INIT;
static PendingRecvEntry g_pending[MAX_PENDING_OV] = {};
static int g_pendingCount = 0;

// ----------------- Safe Formatting & Helpers -----------------

static void FormatSockAddr(const sockaddr* sa, int saLen, char* outBuf, size_t outCap) {
    if (!outBuf || outCap == 0) return;
    outBuf[0] = '\0';
    if (!sa || saLen < 8) return;

    __try {
        ADDRESS_FAMILY fam = sa->sa_family;
        if (fam == AF_INET && saLen >= (int)sizeof(sockaddr_in)) {
            const sockaddr_in* sin = (const sockaddr_in*)sa;
            const uint8_t* ip = (const uint8_t*)&sin->sin_addr;
            uint16_t port = ntohs(sin->sin_port);
            sprintf_s(outBuf, outCap, "%u.%u.%u.%u:%u", ip[0], ip[1], ip[2], ip[3], port);
        } else if (fam == AF_INET6 && saLen >= (int)sizeof(sockaddr_in6)) {
            const sockaddr_in6* sin6 = (const sockaddr_in6*)sa;
            uint16_t port = ntohs(sin6->sin6_port);
            const uint8_t* b = (const uint8_t*)&sin6->sin6_addr;
            // Check IPv4-mapped IPv6 (::ffff:a.b.c.d)
            bool isMapped = true;
            for (int i = 0; i < 10; i++) {
                if (b[i] != 0) { isMapped = false; break; }
            }
            if (isMapped && b[10] == 0xFF && b[11] == 0xFF) {
                sprintf_s(outBuf, outCap, "%u.%u.%u.%u:%u", b[12], b[13], b[14], b[15], port);
            } else {
                char ipStr[64] = {};
                if (inet_ntop(AF_INET6, (void*)&sin6->sin6_addr, ipStr, sizeof(ipStr))) {
                    sprintf_s(outBuf, outCap, "[%s]:%u", ipStr, port);
                }
            }
        }
    } __except (EXCEPTION_EXECUTE_HANDLER) {
        outBuf[0] = '\0';
    }
}

static void GetSocketEndpoint(SOCKET s, bool peer, char* outBuf, size_t outCap) {
    if (!outBuf || outCap == 0) return;
    outBuf[0] = '\0';
    sockaddr_storage ss = {};
    int len = sizeof(ss);
    int rc = peer ? getpeername(s, (sockaddr*)&ss, &len) : getsockname(s, (sockaddr*)&ss, &len);
    if (rc == 0) {
        FormatSockAddr((const sockaddr*)&ss, len, outBuf, outCap);
    }
}

static bool IsUdpSocket(SOCKET s) {
    int sockType = 0;
    int optLen = sizeof(sockType);
    if (getsockopt(s, SOL_SOCKET, SO_TYPE, (char*)&sockType, &optLen) == 0) {
        return sockType == SOCK_DGRAM;
    }
    return false;
}

static bool PushPacketOwned(int typeCode, bool isUdp, SOCKET s, const char* fromAddr, const char* toAddr, uint8_t* ownedBuf, int len) {
    if (!ownedBuf || len <= 0) {
        if (ownedBuf) free(ownedBuf);
        return false;
    }

    AcquireSRWLockExclusive(&g_queueLock);
    if (g_qCount >= MAX_QUEUE_PACKETS) {
        // Drop oldest packet to keep memory bounded
        QueuedPacket& old = g_queue[g_qHead];
        if (old.data) {
            free(old.data);
            old.data = nullptr;
        }
        g_qHead = (g_qHead + 1) % MAX_QUEUE_PACKETS;
        g_qCount--;
        InterlockedIncrement(&g_droppedCnt);
    }

    SYSTEMTIME st = {};
    GetLocalTime(&st);
    int timePacked = (int)st.wHour * 10000 + (int)st.wMinute * 100 + (int)st.wSecond;

    QueuedPacket& slot = g_queue[g_qTail];
    slot.typeCode = typeCode;
    slot.isUdp = isUdp ? 1 : 0;
    slot.socketHandle = (int64_t)(intptr_t)s;
    slot.timePacked = timePacked;
    strncpy_s(slot.fromAddr, sizeof(slot.fromAddr), fromAddr ? fromAddr : "", _TRUNCATE);
    strncpy_s(slot.toAddr, sizeof(slot.toAddr), toAddr ? toAddr : "", _TRUNCATE);
    slot.length = len;
    slot.data = ownedBuf;

    g_qTail = (g_qTail + 1) % MAX_QUEUE_PACKETS;
    g_qCount++;
    ReleaseSRWLockExclusive(&g_queueLock);
    return true;
}

static uint8_t* SafeCopyRaw(const void* src, int len, int* outCopyLen) {
    *outCopyLen = 0;
    if (!src || len <= 0) return nullptr;
    int copyLen = len > MAX_CAPTURE_BYTES ? MAX_CAPTURE_BYTES : len;
    uint8_t* dst = (uint8_t*)malloc((size_t)copyLen);
    if (!dst) return nullptr;

    bool ok = false;
    __try {
        memcpy(dst, src, (size_t)copyLen);
        ok = true;
    } __except (EXCEPTION_EXECUTE_HANDLER) {
        ok = false;
    }
    if (!ok) {
        free(dst);
        return nullptr;
    }
    *outCopyLen = copyLen;
    return dst;
}

static int SafeSnapshotWsaBufs(LPWSABUF lpBuffers, DWORD dwBufferCount, CHAR** ptrs, ULONG* lens, uint32_t* outCount) {
    *outCount = 0;
    if (!lpBuffers || dwBufferCount == 0) return 0;
    uint32_t count = dwBufferCount > MAX_WSABUFS ? MAX_WSABUFS : dwBufferCount;
    int total = 0;

    __try {
        for (uint32_t i = 0; i < count; i++) {
            ptrs[i] = lpBuffers[i].buf;
            lens[i] = lpBuffers[i].len;
            int64_t next = (int64_t)total + (int64_t)lens[i];
            total = (next > MAX_CAPTURE_BYTES) ? MAX_CAPTURE_BYTES : (int)next;
        }
        *outCount = count;
    } __except (EXCEPTION_EXECUTE_HANDLER) {
        *outCount = 0;
        total = 0;
    }
    return total;
}

static uint8_t* SafeCopyWsaBufs(CHAR* const* ptrs, const ULONG* lens, uint32_t count, int maxBytes, int* outCopyLen) {
    *outCopyLen = 0;
    if (!ptrs || !lens || count == 0 || maxBytes <= 0) return nullptr;

    int cap = maxBytes > MAX_CAPTURE_BYTES ? MAX_CAPTURE_BYTES : maxBytes;
    int64_t avail = 0;
    for (uint32_t i = 0; i < count; i++) {
        if (ptrs[i] && lens[i] > 0) avail += lens[i];
    }
    int copyTotal = (avail > cap) ? cap : (int)avail;
    if (copyTotal <= 0) return nullptr;

    uint8_t* dst = (uint8_t*)malloc((size_t)copyTotal);
    if (!dst) return nullptr;

    int offset = 0;
    bool ok = false;
    __try {
        for (uint32_t i = 0; i < count && offset < copyTotal; i++) {
            if (!ptrs[i] || lens[i] == 0) continue;
            int rem = copyTotal - offset;
            int chunk = ((int64_t)lens[i] > rem) ? rem : (int)lens[i];
            memcpy(dst + offset, ptrs[i], (size_t)chunk);
            offset += chunk;
        }
        ok = (offset > 0);
    } __except (EXCEPTION_EXECUTE_HANDLER) {
        ok = false;
    }

    if (!ok) {
        free(dst);
        return nullptr;
    }
    *outCopyLen = offset;
    return dst;
}

static int SafeReadInt(const int* ptr) {
    if (!ptr) return 0;
    __try {
        return *ptr;
    } __except (EXCEPTION_EXECUTE_HANDLER) {
        return 0;
    }
}

static DWORD SafeReadDword(const DWORD* ptr) {
    if (!ptr) return 0;
    __try {
        return *ptr;
    } __except (EXCEPTION_EXECUTE_HANDLER) {
        return 0;
    }
}

static void SafeWriteDword(DWORD* ptr, DWORD val) {
    if (!ptr) return;
    __try {
        *ptr = val;
    } __except (EXCEPTION_EXECUTE_HANDLER) {
    }
}

// ----------------- Pending Overlapped Tracking -----------------

static void TrackPendingRecv(
    LPOVERLAPPED ov,
    SOCKET s,
    CHAR* const* ptrs,
    const ULONG* lens,
    uint32_t count,
    sockaddr* fromPtr,
    INT* fromLenPtr,
    bool isRecvFrom,
    bool isUdp)
{
    if (!ov || count == 0) return;
    DWORD now = GetTickCount();

    AcquireSRWLockExclusive(&g_pendingLock);

    // Update existing entry if same OVERLAPPED pointer reused
    for (int i = 0; i < g_pendingCount; i++) {
        if (g_pending[i].key == ov) {
            PendingRecvEntry& e = g_pending[i];
            e.s = s;
            e.bufCount = count;
            memcpy(e.bufPtrs, ptrs, count * sizeof(CHAR*));
            memcpy(e.bufLens, lens, count * sizeof(ULONG));
            e.fromPtr = fromPtr;
            e.fromLenPtr = fromLenPtr;
            e.isRecvFrom = isRecvFrom;
            e.isUdp = isUdp;
            e.createdTick = now;
            ReleaseSRWLockExclusive(&g_pendingLock);
            return;
        }
    }

    // Evict stale entries (> 30s old) if table is near capacity
    if (g_pendingCount >= MAX_PENDING_OV) {
        int dst = 0;
        for (int i = 0; i < g_pendingCount; i++) {
            if ((DWORD)(now - g_pending[i].createdTick) < 30000U) {
                if (dst != i) g_pending[dst] = g_pending[i];
                dst++;
            }
        }
        g_pendingCount = dst;
        // If still full, drop oldest half
        if (g_pendingCount >= MAX_PENDING_OV) {
            int drop = MAX_PENDING_OV / 4;
            memmove(&g_pending[0], &g_pending[drop], (size_t)(g_pendingCount - drop) * sizeof(PendingRecvEntry));
            g_pendingCount -= drop;
        }
    }

    PendingRecvEntry& e = g_pending[g_pendingCount++];
    e.key = ov;
    e.s = s;
    e.bufCount = count;
    memcpy(e.bufPtrs, ptrs, count * sizeof(CHAR*));
    memcpy(e.bufLens, lens, count * sizeof(ULONG));
    e.fromPtr = fromPtr;
    e.fromLenPtr = fromLenPtr;
    e.isRecvFrom = isRecvFrom;
    e.isUdp = isUdp;
    e.createdTick = now;

    ReleaseSRWLockExclusive(&g_pendingLock);
}

static bool PopPendingRecv(LPOVERLAPPED ov, PendingRecvEntry& out) {
    if (!ov) return false;
    AcquireSRWLockExclusive(&g_pendingLock);
    for (int i = 0; i < g_pendingCount; i++) {
        if (g_pending[i].key == ov) {
            out = g_pending[i];
            g_pending[i] = g_pending[g_pendingCount - 1];
            g_pendingCount--;
            ReleaseSRWLockExclusive(&g_pendingLock);
            return true;
        }
    }
    ReleaseSRWLockExclusive(&g_pendingLock);
    return false;
}

static void ClearPendingRecv() {
    AcquireSRWLockExclusive(&g_pendingLock);
    g_pendingCount = 0;
    ReleaseSRWLockExclusive(&g_pendingLock);
}

static void ClearQueue() {
    AcquireSRWLockExclusive(&g_queueLock);
    while (g_qCount > 0) {
        QueuedPacket& p = g_queue[g_qHead];
        if (p.data) {
            free(p.data);
            p.data = nullptr;
        }
        g_qHead = (g_qHead + 1) % MAX_QUEUE_PACKETS;
        g_qCount--;
    }
    g_qHead = 0;
    g_qTail = 0;
    ReleaseSRWLockExclusive(&g_queueLock);
}

// ----------------- Pure Native Hook Functions -----------------
// CRITICAL GUARANTEE: Every hook saves WSAGetLastError() immediately after
// calling orig_* and restores WSASetLastError(savedErr) as the VERY LAST
// operation before returning!

static int WSAAPI Hook_send(SOCKET s, const char* buf, int len, int flags) {
    if (t_hookDepth > 0 || !g_hooksActive) {
        return orig_send(s, buf, len, flags);
    }

    t_hookDepth++;
    int ret = SOCKET_ERROR;
    int savedErr = 0;

    if (g_optInterceptSend) {
        if (len > 0) InterlockedIncrement(&g_interceptCnt);
        ret = len;
        savedErr = 0;
    } else {
        ret = orig_send(s, buf, len, flags);
        savedErr = WSAGetLastError();
    }

    if (ret > 0 && g_optDisplaySend) {
        InterlockedIncrement(&g_hitsSend);
        int copyLen = 0;
        uint8_t* copy = SafeCopyRaw(buf, ret, &copyLen);
        if (copy && copyLen > 0) {
            bool isUdp = IsUdpSocket(s);
            char fromAddr[64], toAddr[64];
            GetSocketEndpoint(s, false, fromAddr, sizeof(fromAddr));
            GetSocketEndpoint(s, true, toAddr, sizeof(toAddr));
            InterlockedIncrement(&g_sendCnt);
            PushPacketOwned(PKT_SEND, isUdp, s, fromAddr, toAddr, copy, copyLen);
        } else if (copy) {
            free(copy);
        }
    }

    t_hookDepth--;
    WSASetLastError(savedErr);
    return ret;
}

static int WSAAPI Hook_sendto(SOCKET s, const char* buf, int len, int flags, const sockaddr* to, int tolen) {
    if (t_hookDepth > 0 || !g_hooksActive) {
        return orig_sendto(s, buf, len, flags, to, tolen);
    }

    t_hookDepth++;
    int ret = SOCKET_ERROR;
    int savedErr = 0;

    if (g_optInterceptSendTo) {
        if (len > 0) InterlockedIncrement(&g_interceptCnt);
        ret = len;
        savedErr = 0;
    } else {
        ret = orig_sendto(s, buf, len, flags, to, tolen);
        savedErr = WSAGetLastError();
    }

    if (ret > 0 && g_optDisplaySendTo) {
        InterlockedIncrement(&g_hitsSendTo);
        int copyLen = 0;
        uint8_t* copy = SafeCopyRaw(buf, ret, &copyLen);
        if (copy && copyLen > 0) {
            char fromAddr[64], toAddr[64];
            GetSocketEndpoint(s, false, fromAddr, sizeof(fromAddr));
            if (to && tolen >= 8) {
                FormatSockAddr(to, tolen, toAddr, sizeof(toAddr));
            } else {
                GetSocketEndpoint(s, true, toAddr, sizeof(toAddr));
            }
            InterlockedIncrement(&g_sendCnt);
            PushPacketOwned(PKT_SENDTO, true, s, fromAddr, toAddr, copy, copyLen);
        } else if (copy) {
            free(copy);
        }
    }

    t_hookDepth--;
    WSASetLastError(savedErr);
    return ret;
}

static int WSAAPI Hook_recv(SOCKET s, char* buf, int len, int flags) {
    if (t_hookDepth > 0 || !g_hooksActive) {
        return orig_recv(s, buf, len, flags);
    }

    t_hookDepth++;
    int ret = SOCKET_ERROR;
    int savedErr = 0;

    if (g_optInterceptRecv) {
        if (len > 0) InterlockedIncrement(&g_interceptCnt);
        ret = len;
        savedErr = 0;
    } else {
        ret = orig_recv(s, buf, len, flags);
        savedErr = WSAGetLastError();
    }

    if (ret > 0 && g_optDisplayRecv) {
        InterlockedIncrement(&g_hitsRecv);
        int copyLen = 0;
        uint8_t* copy = SafeCopyRaw(buf, ret, &copyLen);
        if (copy && copyLen > 0) {
            bool isUdp = IsUdpSocket(s);
            char fromAddr[64], toAddr[64];
            GetSocketEndpoint(s, true, fromAddr, sizeof(fromAddr));
            GetSocketEndpoint(s, false, toAddr, sizeof(toAddr));
            InterlockedIncrement(&g_recvCnt);
            PushPacketOwned(PKT_RECV, isUdp, s, fromAddr, toAddr, copy, copyLen);
        } else if (copy) {
            free(copy);
        }
    }

    t_hookDepth--;
    WSASetLastError(savedErr);
    return ret;
}

static int WSAAPI Hook_recvfrom(SOCKET s, char* buf, int len, int flags, sockaddr* from, int* fromlen) {
    if (t_hookDepth > 0 || !g_hooksActive) {
        return orig_recvfrom(s, buf, len, flags, from, fromlen);
    }

    t_hookDepth++;
    int ret = SOCKET_ERROR;
    int savedErr = 0;

    if (g_optInterceptRecvFrom) {
        if (len > 0) InterlockedIncrement(&g_interceptCnt);
        ret = len;
        savedErr = 0;
    } else {
        ret = orig_recvfrom(s, buf, len, flags, from, fromlen);
        savedErr = WSAGetLastError();
    }

    if (ret > 0 && g_optDisplayRecvFrom) {
        InterlockedIncrement(&g_hitsRecvFrom);
        int copyLen = 0;
        uint8_t* copy = SafeCopyRaw(buf, ret, &copyLen);
        if (copy && copyLen > 0) {
            char fromAddr[64], toAddr[64];
            int flen = SafeReadInt(fromlen);
            if (from && flen >= 8) {
                FormatSockAddr(from, flen, fromAddr, sizeof(fromAddr));
            } else {
                GetSocketEndpoint(s, true, fromAddr, sizeof(fromAddr));
            }
            GetSocketEndpoint(s, false, toAddr, sizeof(toAddr));
            InterlockedIncrement(&g_recvCnt);
            PushPacketOwned(PKT_RECVFROM, true, s, fromAddr, toAddr, copy, copyLen);
        } else if (copy) {
            free(copy);
        }
    }

    t_hookDepth--;
    WSASetLastError(savedErr);
    return ret;
}

static int WSAAPI Hook_WSASend(
    SOCKET s,
    LPWSABUF lpBuffers,
    DWORD dwBufferCount,
    LPDWORD lpNumberOfBytesSent,
    DWORD dwFlags,
    LPWSAOVERLAPPED lpOverlapped,
    LPWSAOVERLAPPED_COMPLETION_ROUTINE lpCompletionRoutine)
{
    if (t_hookDepth > 0 || !g_hooksActive) {
        return orig_WSASend(s, lpBuffers, dwBufferCount, lpNumberOfBytesSent, dwFlags, lpOverlapped, lpCompletionRoutine);
    }

    t_hookDepth++;
    uint8_t* preCopy = nullptr;
    int preCopyLen = 0;
    int totalLen = 0;

    if (g_optInterceptSend || g_optDisplaySend) {
        CHAR* ptrs[MAX_WSABUFS];
        ULONG lens[MAX_WSABUFS];
        uint32_t cnt = 0;
        totalLen = SafeSnapshotWsaBufs(lpBuffers, dwBufferCount, ptrs, lens, &cnt);
        if (g_optDisplaySend && totalLen > 0 && cnt > 0) {
            preCopy = SafeCopyWsaBufs(ptrs, lens, cnt, totalLen, &preCopyLen);
        }
    }

    int ret = SOCKET_ERROR;
    int savedErr = 0;

    if (g_optInterceptSend) {
        if (totalLen > 0) InterlockedIncrement(&g_interceptCnt);
        SafeWriteDword(lpNumberOfBytesSent, (DWORD)totalLen);
        ret = 0;
        savedErr = 0;
    } else {
        ret = orig_WSASend(s, lpBuffers, dwBufferCount, lpNumberOfBytesSent, dwFlags, lpOverlapped, lpCompletionRoutine);
        savedErr = WSAGetLastError();
    }

    bool ok = (ret == 0) || (ret == SOCKET_ERROR && savedErr == WSA_IO_PENDING);
    if (ok && g_optDisplaySend && preCopy && preCopyLen > 0) {
        InterlockedIncrement(&g_hitsWSASend);
        int finalLen = preCopyLen;
        if (ret == 0 && lpNumberOfBytesSent) {
            DWORD sent = SafeReadDword(lpNumberOfBytesSent);
            if (sent > 0 && (int)sent < finalLen) finalLen = (int)sent;
        }
        bool isUdp = IsUdpSocket(s);
        char fromAddr[64], toAddr[64];
        GetSocketEndpoint(s, false, fromAddr, sizeof(fromAddr));
        GetSocketEndpoint(s, true, toAddr, sizeof(toAddr));
        InterlockedIncrement(&g_sendCnt);
        PushPacketOwned(PKT_SEND, isUdp, s, fromAddr, toAddr, preCopy, finalLen);
        preCopy = nullptr;
    }

    if (preCopy) free(preCopy);

    t_hookDepth--;
    WSASetLastError(savedErr);
    return ret;
}

static int WSAAPI Hook_WSASendTo(
    SOCKET s,
    LPWSABUF lpBuffers,
    DWORD dwBufferCount,
    LPDWORD lpNumberOfBytesSent,
    DWORD dwFlags,
    const sockaddr* lpTo,
    int iTolen,
    LPWSAOVERLAPPED lpOverlapped,
    LPWSAOVERLAPPED_COMPLETION_ROUTINE lpCompletionRoutine)
{
    if (t_hookDepth > 0 || !g_hooksActive) {
        return orig_WSASendTo(s, lpBuffers, dwBufferCount, lpNumberOfBytesSent, dwFlags, lpTo, iTolen, lpOverlapped, lpCompletionRoutine);
    }

    t_hookDepth++;
    uint8_t* preCopy = nullptr;
    int preCopyLen = 0;
    int totalLen = 0;
    char toAddr[64] = {};

    if (g_optInterceptSendTo || g_optDisplaySendTo) {
        CHAR* ptrs[MAX_WSABUFS];
        ULONG lens[MAX_WSABUFS];
        uint32_t cnt = 0;
        totalLen = SafeSnapshotWsaBufs(lpBuffers, dwBufferCount, ptrs, lens, &cnt);
        if (g_optDisplaySendTo && totalLen > 0 && cnt > 0) {
            preCopy = SafeCopyWsaBufs(ptrs, lens, cnt, totalLen, &preCopyLen);
            if (lpTo && iTolen >= 8) {
                FormatSockAddr(lpTo, iTolen, toAddr, sizeof(toAddr));
            } else {
                GetSocketEndpoint(s, true, toAddr, sizeof(toAddr));
            }
        }
    }

    int ret = SOCKET_ERROR;
    int savedErr = 0;

    if (g_optInterceptSendTo) {
        if (totalLen > 0) InterlockedIncrement(&g_interceptCnt);
        SafeWriteDword(lpNumberOfBytesSent, (DWORD)totalLen);
        ret = 0;
        savedErr = 0;
    } else {
        ret = orig_WSASendTo(s, lpBuffers, dwBufferCount, lpNumberOfBytesSent, dwFlags, lpTo, iTolen, lpOverlapped, lpCompletionRoutine);
        savedErr = WSAGetLastError();
    }

    bool ok = (ret == 0) || (ret == SOCKET_ERROR && savedErr == WSA_IO_PENDING);
    if (ok && g_optDisplaySendTo && preCopy && preCopyLen > 0) {
        InterlockedIncrement(&g_hitsWSASendTo);
        int finalLen = preCopyLen;
        if (ret == 0 && lpNumberOfBytesSent) {
            DWORD sent = SafeReadDword(lpNumberOfBytesSent);
            if (sent > 0 && (int)sent < finalLen) finalLen = (int)sent;
        }
        char fromAddr[64];
        GetSocketEndpoint(s, false, fromAddr, sizeof(fromAddr));
        InterlockedIncrement(&g_sendCnt);
        PushPacketOwned(PKT_SENDTO, true, s, fromAddr, toAddr, preCopy, finalLen);
        preCopy = nullptr;
    }

    if (preCopy) free(preCopy);

    t_hookDepth--;
    WSASetLastError(savedErr);
    return ret;
}

static int WSAAPI Hook_WSARecv(
    SOCKET s,
    LPWSABUF lpBuffers,
    DWORD dwBufferCount,
    LPDWORD lpNumberOfBytesRecvd,
    LPDWORD lpFlags,
    LPWSAOVERLAPPED lpOverlapped,
    LPWSAOVERLAPPED_COMPLETION_ROUTINE lpCompletionRoutine)
{
    if (t_hookDepth > 0 || !g_hooksActive) {
        return orig_WSARecv(s, lpBuffers, dwBufferCount, lpNumberOfBytesRecvd, lpFlags, lpOverlapped, lpCompletionRoutine);
    }

    t_hookDepth++;
    int ret = SOCKET_ERROR;
    int savedErr = 0;

    if (g_optInterceptRecv) {
        InterlockedIncrement(&g_interceptCnt);
        SafeWriteDword(lpNumberOfBytesRecvd, 0);
        ret = 0;
        savedErr = 0;
    } else {
        ret = orig_WSARecv(s, lpBuffers, dwBufferCount, lpNumberOfBytesRecvd, lpFlags, lpOverlapped, lpCompletionRoutine);
        savedErr = WSAGetLastError();
    }

    if (g_optDisplayRecv && !(ret == SOCKET_ERROR && savedErr == WSAEWOULDBLOCK)) {
        if (ret == 0 && lpNumberOfBytesRecvd) {
            DWORD recvd = SafeReadDword(lpNumberOfBytesRecvd);
            if (recvd > 0) {
                CHAR* ptrs[MAX_WSABUFS];
                ULONG lens[MAX_WSABUFS];
                uint32_t cnt = 0;
                SafeSnapshotWsaBufs(lpBuffers, dwBufferCount, ptrs, lens, &cnt);
                int copyLen = 0;
                uint8_t* copy = SafeCopyWsaBufs(ptrs, lens, cnt, (int)recvd, &copyLen);
                if (copy && copyLen > 0) {
                    InterlockedIncrement(&g_hitsWSARecv);
                    bool isUdp = IsUdpSocket(s);
                    char fromAddr[64], toAddr[64];
                    GetSocketEndpoint(s, true, fromAddr, sizeof(fromAddr));
                    GetSocketEndpoint(s, false, toAddr, sizeof(toAddr));
                    InterlockedIncrement(&g_recvCnt);
                    PushPacketOwned(PKT_RECV, isUdp, s, fromAddr, toAddr, copy, copyLen);
                } else if (copy) {
                    free(copy);
                }
            }
        } else if (lpOverlapped &&
                   ((ret == SOCKET_ERROR && savedErr == WSA_IO_PENDING) || (ret == 0 && !lpNumberOfBytesRecvd))) {
            CHAR* ptrs[MAX_WSABUFS];
            ULONG lens[MAX_WSABUFS];
            uint32_t cnt = 0;
            SafeSnapshotWsaBufs(lpBuffers, dwBufferCount, ptrs, lens, &cnt);
            if (cnt > 0) {
                TrackPendingRecv(lpOverlapped, s, ptrs, lens, cnt, nullptr, nullptr, false, IsUdpSocket(s));
            }
        }
    }

    t_hookDepth--;
    WSASetLastError(savedErr);
    return ret;
}

static int WSAAPI Hook_WSARecvFrom(
    SOCKET s,
    LPWSABUF lpBuffers,
    DWORD dwBufferCount,
    LPDWORD lpNumberOfBytesRecvd,
    LPDWORD lpFlags,
    sockaddr* lpFrom,
    LPINT lpFromlen,
    LPWSAOVERLAPPED lpOverlapped,
    LPWSAOVERLAPPED_COMPLETION_ROUTINE lpCompletionRoutine)
{
    if (t_hookDepth > 0 || !g_hooksActive) {
        return orig_WSARecvFrom(s, lpBuffers, dwBufferCount, lpNumberOfBytesRecvd, lpFlags, lpFrom, lpFromlen, lpOverlapped, lpCompletionRoutine);
    }

    t_hookDepth++;
    int ret = SOCKET_ERROR;
    int savedErr = 0;

    if (g_optInterceptRecvFrom) {
        InterlockedIncrement(&g_interceptCnt);
        SafeWriteDword(lpNumberOfBytesRecvd, 0);
        ret = 0;
        savedErr = 0;
    } else {
        ret = orig_WSARecvFrom(s, lpBuffers, dwBufferCount, lpNumberOfBytesRecvd, lpFlags, lpFrom, lpFromlen, lpOverlapped, lpCompletionRoutine);
        savedErr = WSAGetLastError();
    }

    if (g_optDisplayRecvFrom && !(ret == SOCKET_ERROR && savedErr == WSAEWOULDBLOCK)) {
        if (ret == 0 && lpNumberOfBytesRecvd) {
            DWORD recvd = SafeReadDword(lpNumberOfBytesRecvd);
            if (recvd > 0) {
                CHAR* ptrs[MAX_WSABUFS];
                ULONG lens[MAX_WSABUFS];
                uint32_t cnt = 0;
                SafeSnapshotWsaBufs(lpBuffers, dwBufferCount, ptrs, lens, &cnt);
                int copyLen = 0;
                uint8_t* copy = SafeCopyWsaBufs(ptrs, lens, cnt, (int)recvd, &copyLen);
                if (copy && copyLen > 0) {
                    InterlockedIncrement(&g_hitsWSARecvFrom);
                    char fromAddr[64], toAddr[64];
                    int flen = SafeReadInt(lpFromlen);
                    if (lpFrom && flen >= 8) {
                        FormatSockAddr(lpFrom, flen, fromAddr, sizeof(fromAddr));
                    } else {
                        GetSocketEndpoint(s, true, fromAddr, sizeof(fromAddr));
                    }
                    GetSocketEndpoint(s, false, toAddr, sizeof(toAddr));
                    InterlockedIncrement(&g_recvCnt);
                    PushPacketOwned(PKT_RECVFROM, true, s, fromAddr, toAddr, copy, copyLen);
                } else if (copy) {
                    free(copy);
                }
            }
        } else if (lpOverlapped &&
                   ((ret == SOCKET_ERROR && savedErr == WSA_IO_PENDING) || (ret == 0 && !lpNumberOfBytesRecvd))) {
            CHAR* ptrs[MAX_WSABUFS];
            ULONG lens[MAX_WSABUFS];
            uint32_t cnt = 0;
            SafeSnapshotWsaBufs(lpBuffers, dwBufferCount, ptrs, lens, &cnt);
            if (cnt > 0) {
                TrackPendingRecv(lpOverlapped, s, ptrs, lens, cnt, lpFrom, lpFromlen, true, true);
            }
        }
    }

    t_hookDepth--;
    WSASetLastError(savedErr);
    return ret;
}

static BOOL WSAAPI Hook_WSAGetOverlappedResult(
    SOCKET s,
    LPWSAOVERLAPPED lpOverlapped,
    LPDWORD lpcbTransfer,
    BOOL fWait,
    LPDWORD lpdwFlags)
{
    if (!g_hooksActive) {
        return orig_WSAGetOverlappedResult(s, lpOverlapped, lpcbTransfer, fWait, lpdwFlags);
    }

    BOOL ret = orig_WSAGetOverlappedResult(s, lpOverlapped, lpcbTransfer, fWait, lpdwFlags);
    int savedErr = WSAGetLastError();

    if (lpOverlapped && g_pendingCount > 0) {
        if (ret) {
            PendingRecvEntry pending = {};
            if (PopPendingRecv(lpOverlapped, pending)) {
                DWORD bytes = SafeReadDword(lpcbTransfer);
                bool want = pending.isRecvFrom ? (g_optDisplayRecvFrom != 0) : (g_optDisplayRecv != 0);
                if (want && bytes > 0) {
                    int copyLen = 0;
                    uint8_t* copy = SafeCopyWsaBufs(pending.bufPtrs, pending.bufLens, pending.bufCount, (int)bytes, &copyLen);
                    if (copy && copyLen > 0) {
                        InterlockedIncrement(&g_hitsWSAOverlapped);
                        char fromAddr[64], toAddr[64];
                        if (pending.isRecvFrom && pending.fromPtr) {
                            int flen = SafeReadInt(pending.fromLenPtr);
                            if (flen < 8) flen = (int)sizeof(sockaddr_in6);
                            FormatSockAddr(pending.fromPtr, flen, fromAddr, sizeof(fromAddr));
                        } else {
                            GetSocketEndpoint(pending.s, true, fromAddr, sizeof(fromAddr));
                        }
                        GetSocketEndpoint(pending.s, false, toAddr, sizeof(toAddr));
                        InterlockedIncrement(&g_recvCnt);
                        PushPacketOwned(pending.isRecvFrom ? PKT_RECVFROM : PKT_RECV, pending.isUdp, pending.s, fromAddr, toAddr, copy, copyLen);
                    } else if (copy) {
                        free(copy);
                    }
                }
            }
        } else if (savedErr != WSA_IO_PENDING) {
            PendingRecvEntry ignored = {};
            PopPendingRecv(lpOverlapped, ignored);
        }
    }

    WSASetLastError(savedErr);
    return ret;
}

static bool ParseIpPort(const char* ipPort, sockaddr_storage* outAddr, int* outLen) {
    if (!ipPort || !ipPort[0] || !outAddr || !outLen) return false;
    memset(outAddr, 0, sizeof(*outAddr));
    *outLen = 0;

    char host[128] = {};
    int port = 0;

    if (ipPort[0] == '[') {
        const char* closeBr = strchr(ipPort, ']');
        if (!closeBr || closeBr[1] != ':') return false;
        size_t hlen = (size_t)(closeBr - (ipPort + 1));
        if (hlen == 0 || hlen >= sizeof(host)) return false;
        memcpy(host, ipPort + 1, hlen);
        host[hlen] = '\0';
        port = atoi(closeBr + 2);
        if (port <= 0 || port > 65535) return false;

        sockaddr_in6* sin6 = (sockaddr_in6*)outAddr;
        sin6->sin6_family = AF_INET6;
        sin6->sin6_port = htons((uint16_t)port);
        if (inet_pton(AF_INET6, host, &sin6->sin6_addr) != 1) return false;
        *outLen = sizeof(sockaddr_in6);
        return true;
    } else {
        const char* colon = strrchr(ipPort, ':');
        if (!colon) return false;
        size_t hlen = (size_t)(colon - ipPort);
        if (hlen == 0 || hlen >= sizeof(host)) return false;
        memcpy(host, ipPort, hlen);
        host[hlen] = '\0';
        port = atoi(colon + 1);
        if (port <= 0 || port > 65535) return false;

        sockaddr_in* sin = (sockaddr_in*)outAddr;
        sin->sin_family = AF_INET;
        sin->sin_port = htons((uint16_t)port);
        if (inet_pton(AF_INET, host, &sin->sin_addr) != 1) return false;
        *outLen = sizeof(sockaddr_in);
        return true;
    }
}

// ----------------- ENet Capture Hooks (enet.dll) -----------------

static void FormatENetPeer(const ENetPeerRaw* peer, char* outBuf, size_t outCap) {
    if (!outBuf || outCap == 0) return;
    outBuf[0] = '\0';
    if (!peer) return;

    __try {
        const ENetAddressRaw* addr = &peer->address;
        char ipBuf[64] = {};
        if (fn_enet_get_host_ip && fn_enet_get_host_ip(addr, ipBuf, sizeof(ipBuf)) == 0 && ipBuf[0] != '\0') {
            if (addr->family == AF_INET6) {
                sprintf_s(outBuf, outCap, "[%s]:%u", ipBuf, (unsigned)addr->port);
            } else {
                sprintf_s(outBuf, outCap, "%s:%u", ipBuf, (unsigned)addr->port);
            }
            return;
        }
        if (addr->family == AF_INET) {
            const uint8_t* b = addr->host.bytes;
            sprintf_s(outBuf, outCap, "%u.%u.%u.%u:%u", b[0], b[1], b[2], b[3], (unsigned)addr->port);
        } else if (addr->family == AF_INET6) {
            if (inet_ntop(AF_INET6, (void*)(addr->host.bytes + 4), ipBuf, sizeof(ipBuf))) {
                sprintf_s(outBuf, outCap, "[%s]:%u", ipBuf, (unsigned)addr->port);
            }
        }
    } __except (EXCEPTION_EXECUTE_HANDLER) {
        outBuf[0] = '\0';
    }
}

static void CaptureENetEvent(const ENetEventRaw* ev) {
    if (!ev || !g_optDisplayEnetRecv) return;

    ENetPeerRaw* peer = nullptr;
    uint8_t ch = 0;
    const uint8_t* pktData = nullptr;
    size_t pktLen = 0;

    __try {
        if (ev->type != 3) return; // ENET_EVENT_TYPE_RECEIVE
        peer = ev->peer;
        ch = ev->channelID;
        ENetPacketRaw* pkt = ev->packet;
        if (!pkt) return;
        pktData = pkt->data;
        pktLen = pkt->dataLength;
    } __except (EXCEPTION_EXECUTE_HANDLER) {
        return;
    }

    if (!pktData || pktLen == 0) return;
    int copyLen = 0;
    int capLen = (pktLen > (size_t)MAX_CAPTURE_BYTES) ? MAX_CAPTURE_BYTES : (int)pktLen;
    uint8_t* copy = SafeCopyRaw(pktData, capLen, &copyLen);
    if (copy && copyLen > 0) {
        char fromAddr[64] = {};
        char toAddr[64] = {};
        FormatENetPeer(peer, fromAddr, sizeof(fromAddr));
        if (!fromAddr[0]) strncpy_s(fromAddr, sizeof(fromAddr), "ENet Server", _TRUNCATE);
        sprintf_s(toAddr, sizeof(toAddr), "ENet ch%u", (unsigned)ch);
        InterlockedIncrement(&g_recvCnt);
        InterlockedIncrement(&g_enetRecvCnt);
        PushPacketOwned(PKT_ENET_RECV, true, (SOCKET)(uintptr_t)ch, fromAddr, toAddr, copy, copyLen);
    } else if (copy) {
        free(copy);
    }
}

static int __cdecl Hook_enet_host_service(void* host, ENetEventRaw* ev, uint32_t timeout) {
    if (!g_hooksActive || t_enetDepth > 0) {
        return orig_enet_host_service(host, ev, timeout);
    }
    t_enetDepth++;
    int ret = orig_enet_host_service(host, ev, timeout);
    if (ret > 0) {
        InterlockedIncrement(&g_hitsEnetService);
        CaptureENetEvent(ev);
    }
    t_enetDepth--;
    return ret;
}

static int __cdecl Hook_enet_host_check_events(void* host, ENetEventRaw* ev) {
    if (!g_hooksActive || t_enetDepth > 0) {
        return orig_enet_host_check_events(host, ev);
    }
    t_enetDepth++;
    int ret = orig_enet_host_check_events(host, ev);
    if (ret > 0) {
        InterlockedIncrement(&g_hitsEnetCheck);
        CaptureENetEvent(ev);
    }
    t_enetDepth--;
    return ret;
}

static int __cdecl Hook_enet_peer_send(ENetPeerRaw* peer, uint8_t channelID, ENetPacketRaw* packet) {
    if (!g_hooksActive || t_enetDepth > 0) {
        return orig_enet_peer_send(peer, channelID, packet);
    }
    t_enetDepth++;

    // Remember the live peer (and its host) used by the game so we can replay packets through ENet later
    if (peer) {
        InterlockedExchangePointer((PVOID volatile*)&g_enetLastPeer, (PVOID)peer);
        void* hostPtr = nullptr;
        __try { hostPtr = peer->host; } __except (EXCEPTION_EXECUTE_HANDLER) { hostPtr = nullptr; }
        if (hostPtr) InterlockedExchangePointer((PVOID volatile*)&g_enetLastHost, hostPtr);
    }

    uint8_t* preCopy = nullptr;
    int preCopyLen = 0;
    char toAddr[64] = {};

    if (g_optDisplayEnetSend && packet) {
        const uint8_t* pktData = nullptr;
        size_t pktLen = 0;
        __try {
            pktData = packet->data;
            pktLen = packet->dataLength;
        } __except (EXCEPTION_EXECUTE_HANDLER) {
            pktData = nullptr;
            pktLen = 0;
        }
        if (pktData && pktLen > 0) {
            int capLen = (pktLen > (size_t)MAX_CAPTURE_BYTES) ? MAX_CAPTURE_BYTES : (int)pktLen;
            preCopy = SafeCopyRaw(pktData, capLen, &preCopyLen);
            FormatENetPeer(peer, toAddr, sizeof(toAddr));
        }
    }

    int ret = orig_enet_peer_send(peer, channelID, packet);
    if (ret == 0 && preCopy && preCopyLen > 0) {
        InterlockedIncrement(&g_hitsEnetSend);
        if (!toAddr[0]) strncpy_s(toAddr, sizeof(toAddr), "ENet Server", _TRUNCATE);
        char fromAddr[64] = {};
        sprintf_s(fromAddr, sizeof(fromAddr), "ENet ch%u", (unsigned)channelID);
        InterlockedIncrement(&g_sendCnt);
        InterlockedIncrement(&g_enetSendCnt);
        PushPacketOwned(PKT_ENET_SEND, true, (SOCKET)(uintptr_t)channelID, fromAddr, toAddr, preCopy, preCopyLen);
        preCopy = nullptr;
    }
    if (preCopy) free(preCopy);

    t_enetDepth--;
    return ret;
}

static bool IsWithinRel32Range(const void* a, const void* b) {
#if defined(_M_X64) || defined(__x86_64__)
    int64_t diff = (int64_t)(uintptr_t)a - (int64_t)(uintptr_t)b;
    return diff >= -0x78000000LL && diff <= 0x78000000LL;
#else
    (void)a;
    (void)b;
    return true;
#endif
}

static int TryHookEnetLocked() {
    HMODULE hEnet = GetModuleHandleW(L"enet.dll");
    if (!hEnet) {
        g_enetModule = nullptr;
        InterlockedExchange(&g_enetHookedMask, 0);
        return 0;
    }

    if (hEnet == g_enetModule && g_enetHookedMask != 0) {
        return (int)g_enetHookedMask;
    }

    if (hEnet != g_enetModule) {
        memset(g_enetHooks, 0, sizeof(g_enetHooks));
        g_enetModule = hEnet;
        InterlockedExchangePointer((PVOID volatile*)&g_enetLastPeer, nullptr);
        InterlockedExchangePointer((PVOID volatile*)&g_enetLastHost, nullptr);
    }

    fn_enet_get_host_ip = (fn_enet_address_get_host_ip)GetProcAddress(hEnet, "enet_address_get_host_ip");
    fn_enet_pkt_create  = (fn_enet_packet_create)GetProcAddress(hEnet, "enet_packet_create");
    fn_enet_pkt_destroy = (fn_enet_packet_destroy)GetProcAddress(hEnet, "enet_packet_destroy");
    pfn_enet_host_flush = (fn_enet_host_flush)GetProcAddress(hEnet, "enet_host_flush");
    pfn_enet_peer_send_export = (fn_enet_peer_send)GetProcAddress(hEnet, "enet_peer_send");

    const char* names[3] = {
        "enet_host_service",
        "enet_host_check_events",
        "enet_peer_send"
    };
    void* detours[3] = {
        (void*)&Hook_enet_host_service,
        (void*)&Hook_enet_host_check_events,
        (void*)&Hook_enet_peer_send
    };
    void** origSlots[3] = {
        (void**)&orig_enet_host_service,
        (void**)&orig_enet_host_check_events,
        (void**)&orig_enet_peer_send
    };

    void* anchor = (void*)GetProcAddress(hEnet, names[0]);
    if (!anchor) anchor = (void*)GetProcAddress(hEnet, names[2]);
    if (!anchor) return 0;

    if (!g_enetTrampPage || !IsWithinRel32Range(g_enetTrampPage, anchor)) {
        g_enetTrampPage = MiniDetour::AllocNearbyPage(anchor);
    }
    if (!g_enetTrampPage) return 0;

    int mask = 0;
    for (int i = 0; i < 3; i++) {
        void* target = (void*)GetProcAddress(hEnet, names[i]);
        if (!target) continue;
        if (g_enetHooks[i].installed && g_enetHooks[i].target == target) {
            mask |= (1 << i);
            continue;
        }
        uint8_t* slot = g_enetTrampPage + (i * 128);
        InterlockedExchangePointer(origSlots[i], (void*)slot);
        if (MiniDetour::Install(g_enetHooks[i], slot, target, detours[i])) {
            mask |= (1 << i);
        } else {
            InterlockedExchangePointer(origSlots[i], nullptr);
        }
    }

    InterlockedExchange(&g_enetHookedMask, mask);
    return mask;
}

static void UnhookEnetLocked() {
    if (g_enetModule && GetModuleHandleW(L"enet.dll") == g_enetModule) {
        for (int i = 0; i < 3; i++) {
            MiniDetour::Uninstall(g_enetHooks[i]);
        }
    } else {
        memset(g_enetHooks, 0, sizeof(g_enetHooks));
    }
    InterlockedExchange(&g_enetHookedMask, 0);
}

} // anonymous namespace

// ----------------- Exported C API -----------------

extern "C" {

void __stdcall HZNative_SetOptions(
    int interceptRecv,
    int interceptRecvFrom,
    int interceptSend,
    int interceptSendTo,
    int displayRecv,
    int displayRecvFrom,
    int displaySend,
    int displaySendTo)
{
    InterlockedExchange(&g_optInterceptRecv,     interceptRecv ? 1 : 0);
    InterlockedExchange(&g_optInterceptRecvFrom, interceptRecvFrom ? 1 : 0);
    InterlockedExchange(&g_optInterceptSend,     interceptSend ? 1 : 0);
    InterlockedExchange(&g_optInterceptSendTo,   interceptSendTo ? 1 : 0);
    InterlockedExchange(&g_optDisplayRecv,       displayRecv ? 1 : 0);
    InterlockedExchange(&g_optDisplayRecvFrom,   displayRecvFrom ? 1 : 0);
    InterlockedExchange(&g_optDisplaySend,       displaySend ? 1 : 0);
    InterlockedExchange(&g_optDisplaySendTo,     displaySendTo ? 1 : 0);
}

void __stdcall HZNative_SetEnetOptions(int displayEnetSend, int displayEnetRecv) {
    InterlockedExchange(&g_optDisplayEnetSend, displayEnetSend ? 1 : 0);
    InterlockedExchange(&g_optDisplayEnetRecv, displayEnetRecv ? 1 : 0);
}

void __stdcall HZNative_ResetCounters() {
    InterlockedExchange(&g_sendCnt, 0);
    InterlockedExchange(&g_recvCnt, 0);
    InterlockedExchange(&g_enetSendCnt, 0);
    InterlockedExchange(&g_enetRecvCnt, 0);
    InterlockedExchange(&g_interceptCnt, 0);
    InterlockedExchange(&g_droppedCnt, 0);
    InterlockedExchange(&g_hitsSend, 0);
    InterlockedExchange(&g_hitsRecv, 0);
    InterlockedExchange(&g_hitsSendTo, 0);
    InterlockedExchange(&g_hitsRecvFrom, 0);
    InterlockedExchange(&g_hitsWSASend, 0);
    InterlockedExchange(&g_hitsWSARecv, 0);
    InterlockedExchange(&g_hitsWSASendTo, 0);
    InterlockedExchange(&g_hitsWSARecvFrom, 0);
    InterlockedExchange(&g_hitsWSAOverlapped, 0);
    InterlockedExchange(&g_hitsEnetService, 0);
    InterlockedExchange(&g_hitsEnetCheck, 0);
    InterlockedExchange(&g_hitsEnetSend, 0);
    ClearQueue();
    ClearPendingRecv();
}

int __stdcall HZNative_StartHook() {
    AcquireSRWLockExclusive(&g_hookLock);

    if (g_hooksActive) {
        int mask = 0;
        for (int i = 0; i < 9; i++) {
            if (g_hooks[i].installed) mask |= (1 << i);
        }
        ReleaseSRWLockExclusive(&g_hookLock);
        return mask;
    }

    HMODULE hWs2 = LoadLibraryW(L"ws2_32.dll");
    if (!hWs2) {
        ReleaseSRWLockExclusive(&g_hookLock);
        return 0;
    }

    const char* names[9] = {
        "send", "recv", "sendto", "recvfrom",
        "WSASend", "WSARecv", "WSASendTo", "WSARecvFrom", "WSAGetOverlappedResult"
    };
    void* detours[9] = {
        (void*)&Hook_send,
        (void*)&Hook_recv,
        (void*)&Hook_sendto,
        (void*)&Hook_recvfrom,
        (void*)&Hook_WSASend,
        (void*)&Hook_WSARecv,
        (void*)&Hook_WSASendTo,
        (void*)&Hook_WSARecvFrom,
        (void*)&Hook_WSAGetOverlappedResult
    };
    void** origSlots[9] = {
        (void**)&orig_send,
        (void**)&orig_recv,
        (void**)&orig_sendto,
        (void**)&orig_recvfrom,
        (void**)&orig_WSASend,
        (void**)&orig_WSARecv,
        (void**)&orig_WSASendTo,
        (void**)&orig_WSARecvFrom,
        (void**)&orig_WSAGetOverlappedResult
    };

    if (!g_trampPage) {
        void* anchor = (void*)GetProcAddress(hWs2, "send");
        if (anchor) {
            g_trampPage = MiniDetour::AllocNearbyPage(anchor);
        }
    }

    if (!g_trampPage) {
        ReleaseSRWLockExclusive(&g_hookLock);
        return 0;
    }

    int installedMask = 0;
    for (int i = 0; i < 9; i++) {
        void* target = (void*)GetProcAddress(hWs2, names[i]);
        if (!target) continue;
        uint8_t* slot = g_trampPage + (i * 128);
        // Publish trampoline pointer BEFORE patching target so concurrent threads never see null orig_*
        InterlockedExchangePointer(origSlots[i], (void*)slot);
        if (MiniDetour::Install(g_hooks[i], slot, target, detours[i])) {
            installedMask |= (1 << i);
        } else {
            InterlockedExchangePointer(origSlots[i], nullptr);
        }
    }

    if (installedMask != 0) {
        TryHookEnetLocked();
        InterlockedExchange(&g_hooksActive, 1);
    }

    ReleaseSRWLockExclusive(&g_hookLock);
    return installedMask;
}

void __stdcall HZNative_StopHook() {
    AcquireSRWLockExclusive(&g_hookLock);
    InterlockedExchange(&g_hooksActive, 0);
    for (int i = 0; i < 9; i++) {
        MiniDetour::Uninstall(g_hooks[i]);
    }
    UnhookEnetLocked();
    ClearPendingRecv();
    ReleaseSRWLockExclusive(&g_hookLock);
}

void __stdcall HZNative_GetStats(int* queueCnt, int* sendCnt, int* recvCnt, int* interceptCnt) {
    if (g_hooksActive && g_enetHookedMask == 0) {
        DWORD now = GetTickCount();
        DWORD prev = (DWORD)g_enetLastTryTick;
        if ((DWORD)(now - prev) >= 500U && GetModuleHandleW(L"enet.dll") != nullptr) {
            if (InterlockedCompareExchange(&g_enetLastTryTick, (LONG)now, (LONG)prev) == (LONG)prev) {
                AcquireSRWLockExclusive(&g_hookLock);
                if (g_hooksActive && g_enetHookedMask == 0) {
                    TryHookEnetLocked();
                }
                ReleaseSRWLockExclusive(&g_hookLock);
            }
        }
    }
    if (queueCnt)     *queueCnt     = (int)g_qCount;
    if (sendCnt)      *sendCnt      = (int)g_sendCnt;
    if (recvCnt)      *recvCnt      = (int)g_recvCnt;
    if (interceptCnt) *interceptCnt = (int)g_interceptCnt;
}

int __stdcall HZNative_PopPacket(
    int* typeCode,
    int* isUdp,
    int64_t* socketHandle,
    int* outTimePacked,
    char* fromBuf,
    int fromBufCap,
    char* toBuf,
    int toBufCap,
    uint8_t* dataBuf,
    int dataBufCap,
    int* outDataLen)
{
    AcquireSRWLockExclusive(&g_queueLock);
    if (g_qCount <= 0) {
        ReleaseSRWLockExclusive(&g_queueLock);
        return 0;
    }

    QueuedPacket pkt = g_queue[g_qHead];
    g_queue[g_qHead].data = nullptr;
    g_qHead = (g_qHead + 1) % MAX_QUEUE_PACKETS;
    g_qCount--;
    ReleaseSRWLockExclusive(&g_queueLock);

    if (typeCode)      *typeCode      = pkt.typeCode;
    if (isUdp)         *isUdp         = pkt.isUdp;
    if (socketHandle)  *socketHandle  = pkt.socketHandle;
    if (outTimePacked) *outTimePacked = pkt.timePacked;
    if (fromBuf && fromBufCap > 0) strncpy_s(fromBuf, (size_t)fromBufCap, pkt.fromAddr, _TRUNCATE);
    if (toBuf && toBufCap > 0)     strncpy_s(toBuf, (size_t)toBufCap, pkt.toAddr, _TRUNCATE);

    int copyLen = pkt.length;
    if (dataBuf && dataBufCap > 0 && pkt.data) {
        if (copyLen > dataBufCap) copyLen = dataBufCap;
        memcpy(dataBuf, pkt.data, (size_t)copyLen);
    } else {
        copyLen = 0;
    }
    if (outDataLen) *outDataLen = copyLen;

    if (pkt.data) free(pkt.data);
    return 1;
}

int __stdcall HZNative_SendPacket(
    int64_t socketHandle,
    const uint8_t* data,
    int length,
    const char* destIpPort,
    int* outWsaError)
{
    if (outWsaError) *outWsaError = 0;
    if (!data || length <= 0) return 0;

    SOCKET s = (SOCKET)(intptr_t)socketHandle;
    fn_sendto pSendTo = (g_hooks[2].installed && orig_sendto) ? orig_sendto : &::sendto;
    fn_send   pSend   = (g_hooks[0].installed && orig_send)   ? orig_send   : &::send;

    sockaddr_storage dest = {};
    int destLen = 0;
    if (IsUdpSocket(s) && destIpPort && ParseIpPort(destIpPort, &dest, &destLen)) {
        int sent = pSendTo(s, (const char*)data, length, 0, (const sockaddr*)&dest, destLen);
        if (sent > 0) return 1;
        int err = WSAGetLastError();
        if (err == WSAEISCONN) {
            int sent2 = pSend(s, (const char*)data, length, 0);
            if (sent2 > 0) return 1;
            if (outWsaError) *outWsaError = WSAGetLastError();
            return 0;
        }
        if (outWsaError) *outWsaError = err;
        return 0;
    }

    int sent = pSend(s, (const char*)data, length, 0);
    if (sent > 0) return 1;
    if (outWsaError) *outWsaError = WSAGetLastError();
    return 0;
}

void __stdcall HZNative_GetDiagnostic(char* outBuf, int bufCap) {
    if (!outBuf || bufCap <= 0) return;
    int mask = 0;
    for (int i = 0; i < 9; i++) {
        if (g_hooks[i].installed) mask |= (1 << i);
    }
    sprintf_s(outBuf, (size_t)bufCap,
        "mask=0x%X enetMask=0x%lX active=%ld q=%ld drop=%ld send=%ld recv=%ld esend=%ld erecv=%ld icpt=%ld | hits: send=%ld recv=%ld sendto=%ld recvfrom=%ld WSASend=%ld WSARecv=%ld WSASendTo=%ld WSARecvFrom=%ld WSAOv=%ld enetSvc=%ld enetChk=%ld enetSnd=%ld",
        mask, g_enetHookedMask, g_hooksActive, g_qCount, g_droppedCnt, g_sendCnt, g_recvCnt, g_enetSendCnt, g_enetRecvCnt, g_interceptCnt,
        g_hitsSend, g_hitsRecv, g_hitsSendTo, g_hitsRecvFrom,
        g_hitsWSASend, g_hitsWSARecv, g_hitsWSASendTo, g_hitsWSARecvFrom, g_hitsWSAOverlapped,
        g_hitsEnetService, g_hitsEnetCheck, g_hitsEnetSend);
}

// Replay an ENet application payload (e.g. spawn_car) through the live game peer.
// flags: 1 = ENET_PACKET_FLAG_RELIABLE (use 1 unless you know what you're doing).
int __stdcall HZNative_SendEnetPacket(
    int channelID,
    const uint8_t* data,
    int length,
    int flags,
    int* outEnetError)
{
    if (outEnetError) *outEnetError = 0;
    if (!data || length <= 0) { if (outEnetError) *outEnetError = -100; return 0; }
    if (!fn_enet_pkt_create || !pfn_enet_peer_send_export || !pfn_enet_host_flush) {
        if (outEnetError) *outEnetError = -101; // enet.dll not hooked/resolved yet
        return 0;
    }
    void* peer = (void*)g_enetLastPeer;
    void* host = (void*)g_enetLastHost;
    if (!peer) { if (outEnetError) *outEnetError = -102; return 0; } // no game peer captured yet
    if (channelID < 0 || channelID > 255) channelID = 0;

    void* pkt = fn_enet_pkt_create(data, (size_t)length, (uint32_t)flags);
    if (!pkt) { if (outEnetError) *outEnetError = -103; return 0; }

    int r = pfn_enet_peer_send_export((ENetPeerRaw*)peer, (uint8_t)channelID, (ENetPacketRaw*)pkt);
    if (r < 0) {
        if (fn_enet_pkt_destroy) fn_enet_pkt_destroy(pkt);
        if (outEnetError) *outEnetError = r;
        return 0;
    }
    if (!host) {
        __try { host = ((ENetPeerRaw*)peer)->host; } __except (EXCEPTION_EXECUTE_HANDLER) { host = nullptr; }
    }
    if (host) pfn_enet_host_flush(host);
    return 1;
}

// Returns the peer address (ip:port) of the live ENet peer captured from enet_peer_send, or "" if none.
void __stdcall HZNative_GetEnetPeerInfo(char* outBuf, int bufCap) {
    if (!outBuf || bufCap <= 0) return;
    outBuf[0] = '\0';
    ENetPeerRaw* peer = (ENetPeerRaw*)g_enetLastPeer;
    if (!peer) { strncpy_s(outBuf, (size_t)bufCap, "no-enet-peer", _TRUNCATE); return; }
    FormatENetPeer(peer, outBuf, (size_t)bufCap);
    if (!outBuf[0]) strncpy_s(outBuf, (size_t)bufCap, "unknown-peer", _TRUNCATE);
}

} // extern "C"

BOOL WINAPI DllMain(HINSTANCE hInst, DWORD reason, LPVOID reserved) {
    (void)hInst;
    if (reason == DLL_PROCESS_DETACH && !reserved) {
        HZNative_StopHook();
        ClearQueue();
    }
    return TRUE;
}
