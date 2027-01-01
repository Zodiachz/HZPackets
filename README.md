<div align="center">

<img src="HZPackets/Assets/hypers_wordmark.png" alt="HYPERS" height="44" />

<h1>HZPackets</h1>

<p><strong>HYPERS Native x64 / x86 Winsock2 &amp; ENet Packet Interceptor and Protocol Analysis Studio for Windows</strong></p>

<p>
  <img src="https://img.shields.io/badge/HYPERS-ZONE-0a0a0a?style=flat-square&color=22d3ee&labelColor=0a0a0a" alt="HYPERS ZONE" />
  <img src="https://img.shields.io/badge/Platform-Windows%2010%2F11-0a0a0a?style=flat-square&color=161616&labelColor=0a0a0a" alt="Windows" />
  <img src="https://img.shields.io/badge/Arch-x64%20%7C%20x86%20Auto-0a0a0a?style=flat-square&color=161616&labelColor=0a0a0a" alt="x64 x86" />
  <img src="https://img.shields.io/badge/Native%20Engine-C%2B%2B%20(%2FMT)-0a0a0a?style=flat-square&color=161616&labelColor=0a0a0a" alt="C++ Native" />
  <img src="https://img.shields.io/badge/Protocols-TCP%20%7C%20UDP%20%7C%20ENet-0a0a0a?style=flat-square&color=161616&labelColor=0a0a0a" alt="Protocols" />
</p>

<br />

<img src="docs/media/showcase.gif" alt="HYPERS HZPackets Studio Showcase" width="100%" />

</div>

---

## Overview

**HZPackets** is a Windows in-process network packet interceptor, interactive hex/protocol inspector, and packet replay studio engineered under **HYPERS ZONE** for both **64-bit** and **32-bit** targets.

It pairs a **zero-dependency pure-native C++ inline-hook engine** (`HZNativeHook64.dll` / `HZNativeHook32.dll`) with a custom borderless **HYPERS dark desktop studio** (`HZPackets.dll` + `HZInjector.exe`), giving reverse engineers clean **Winsock2 (TCP/UDP)** and **ENet (`enet.dll`) uncompressed payload** visibility without corrupting target thread error state or crashing high-thread-count processes.

---

## Key Capabilities

### Native Hook Engine (`HZNativeHook`)
- **Zero-dependency C++ shim (`/MT`)**: links solely against `WS2_32.dll` and `KERNEL32.dll` — no CRT redistributables and no managed reverse P/Invoke on hot network paths.
- **Full Winsock2 coverage (9/9 hooks)**: `send`, `recv`, `sendto`, `recvfrom`, `WSASend`, `WSARecv`, `WSASendTo`, `WSARecvFrom`, and `WSAGetOverlappedResult`.
- **Guaranteed `WSAGetLastError` preservation**: restores `savedErr` via `WSASetLastError` immediately before returning, eliminating `TEB->LastErrorValue = 0` crashes (`0xC0000409 __fastfail` in `webio.dll` / WinHTTP expecting `WSA_IO_PENDING`) and ENet `ErrorHostPacket errorCode=0` errors across 150+ thread targets.
- **ENet (`enet.dll`) application-layer capture (3/3 hooks)**: detours `enet_host_service`, `enet_host_check_events` (with `rel8` `Jcc` → `rel32` trampoline relocation), and `enet_peer_send` with lazy module attach — capturing uncompressed application payloads cleanly per channel (`ch0`, `ch1`, ...).
- **ENet payload replay (`HZNative_SendEnetPacket`)**: remembers the live game peer/host seen on `enet_peer_send` and re-injects any edited payload through `enet_packet_create` → `enet_peer_send(peer, channel, pkt)` → `enet_host_flush`, so `ENet Send` / `ENet Recv` rows can be edited and resent from the Send Packet editor or the Send List (channel = the row's `SOCK` value).
- **Safe lock-light pipeline**: 5-byte near-`E9` inline jumps with ±2 GB x64 relay allocation, atomic `InterlockedExchange64` prologue patching, SEH `__try/__except` buffer guards, native `GetLocalTime` timestamps, and an 8,192-entry `SRWLOCK`-bounded ring queue.

### Analysis Studio UI (`HZPackets` & `HZInjector`)
- **Interactive Syntax-Highlighted Hex Inspector (`HypersHexView`)**: auto-scales between 8, 12, and 16 bytes/row as you drag the splitter, dims `00` null bytes, highlights printable ASCII in cyan, synchronizes Hex & ASCII byte selection, and live-decodes `Offset`, `u8`, `u16`, and `u32` (Little-Endian) in the bottom strip.
- **High-Contrast Direction Stream**: flat vector direction badges (`↑ Send` red / `↓ Recv` green), ENet channel formatting (`ch0`), IPv4/IPv6 endpoint resolution, live per-protocol tab counters (`All`, `Send`, `Recv`, `UDP`, `TCP`, `ENet`), instant **Hex + ASCII payload search**, click-to-copy metadata rows, and a `Follow` auto-scroll toggle.
- **Capture & Block Matrix**: live-synced native capture/drop toggles with one-click presets (`All`, `ENet Only`, `UDP Only`, `TCP Only`) plus incoming Socket, IP/Port, Hex pattern, and Size range rules.
- **Replay & Mutation Workbench**: dedicated **Send Packet** editor with live hex validation, live ASCII preview strip, editable UDP `Dest IP` / `Dest Port`, ENet channel replay (rows captured from `enet.dll` resend through the live ENet peer on the channel shown in `SOCK`), incremental **Byte Step** mutation, and a **Send List** batch runner with `.txt` save/load.
- **HYPERS Process Injector (`HZInjector`)**: borderless Win11 rounded chrome, sortable `PROCESS / PID / ARCH / MEMORY` dark picker, `.exe` launch-and-inject mode, privilege & module readiness strip, and color-coded timestamped logs (`hz_packets.log`).

---

## Architecture

```text
HZInjector.exe (x64/x86 Auto Launcher)
  │
  └── EasyHook RemoteHooking.Inject / CreateAndInject
        │
        ▼
  Target Process (32-bit or 64-bit)
  ├── HZPackets.dll  (.NET WinForms HYPERS Studio UI)
  │     ├── DLL_Form              Live Capture · Resizable HypersHexView · Filters · Queue · Log
  │     ├── SocketSend_Form       Hex Editor · Live ASCII Preview · Byte Step · Single/Loop Replay
  │     └── SocketBatchSend_Form  Multi-Packet Queue · Socket Override · Import/Export
  │
  └── HZNativeHook64.dll / HZNativeHook32.dll  (Pure Native C++ /MT)
        ├── mini_detour.h         ±2GB x64 Relay · Atomic 8-byte Patch · rel8 Jcc Relocation
        ├── WS2_32.dll (9 hooks)  send/recv/sendto/recvfrom/WSASend/WSARecv/WSASendTo/WSARecvFrom/WSAOv
        ├── enet.dll   (3 hooks)  enet_host_service · enet_host_check_events · enet_peer_send
        └── SRWLOCK Queue (8192)  Zero-allocation hot path · Guaranteed WSASetLastError(savedErr)
```

---

## Interface Gallery

### Live Capture & Interactive Hex Inspector
<img src="docs/media/01_live_capture.png" alt="HZPackets Live Capture and Hex Inspector" width="100%" />

### Instant ASCII Payload Search & Byte Decoder
<img src="docs/media/02_ascii_search.png" alt="HZPackets ASCII Payload Search" width="100%" />

### Filters, Capture Rules & One-Click Presets
<img src="docs/media/03_filters_rules.png" alt="HZPackets Filters and Capture Rules" width="100%" />

### Send Queue & Live Diagnostics Log
<table>
  <tr>
    <td width="50%">
      <img src="docs/media/04_send_queue.png" alt="HZPackets Send Queue" width="100%" />
      <p align="center"><sub><strong>Send Queue</strong> — queued packets synced with rail badge</sub></p>
    </td>
    <td width="50%">
      <img src="docs/media/05_activity_log.png" alt="HZPackets Activity Log" width="100%" />
      <p align="center"><sub><strong>Activity Log</strong> — native hook mask diagnostics &amp; color-coded logs</sub></p>
    </td>
  </tr>
</table>

### Packet Replay & Batch Sender
<table>
  <tr>
    <td width="50%">
      <img src="docs/media/06_send_packet.png" alt="HZPackets Send Packet Editor" width="100%" />
      <p align="center"><sub><strong>Send Packet</strong> — live hex validation, ASCII strip &amp; Byte Step mutation</sub></p>
    </td>
    <td width="50%">
      <img src="docs/media/07_batch_sender.png" alt="HZPackets Batch Send List" width="100%" />
      <p align="center"><sub><strong>Send List</strong> — looped multi-packet replay &amp; socket override</sub></p>
    </td>
  </tr>
</table>

### HZPackets Injector & Sortable Process Picker
<table>
  <tr>
    <td width="52%">
      <img src="docs/media/08_process_injector.png" alt="HZPackets Injector" width="100%" />
      <p align="center"><sub><strong>HZPackets Injector</strong> — privilege/module status &amp; injection log</sub></p>
    </td>
    <td width="48%">
      <img src="docs/media/09_process_list.png" alt="HZPackets Select Process" width="100%" />
      <p align="center"><sub><strong>Select Process</strong> — sortable Name / PID / Arch / Memory picker</sub></p>
    </td>
  </tr>
</table>

---

## Keyboard Shortcuts

| Context | Shortcut | Action |
|---|---|---|
| Main Studio | `F5` / `Alt+S` / `Alt+E` | Start / Stop packet capture |
| Main Studio | `Ctrl+F` | Jump to Live Capture and focus search bar |
| Main Studio | `Ctrl+L` | Clear active stream or activity log |
| Main Studio | `Ctrl+1` – `Ctrl+4` | Switch pages (`Live Capture`, `Filters`, `Queue`, `Log`) |
| Main Studio | `Esc` | Clear active search query |
| Hex Inspector | `Ctrl+C` | Copy packet hex bytes |
| Send Packet / List | `Ctrl+Enter` | Execute packet replay |
| Process Picker | `F5` / `Enter` / `Esc` | Refresh list / Select target / Close dialog |

---

## Build From Source

### Prerequisites
- Windows 10 / 11 (x64)
- Visual Studio 2022 (Desktop development with C++ and .NET Framework 4.8 targeting pack)

### 1. Build Native Hook Engine (`x64` + `x86`)
```bat
HZNativeHook\build_native.bat
```
Compiles `HZNativeHook64.dll` and `HZNativeHook32.dll` directly into `HZPackets\` (automatically copied to `Build\Release\`).

### 2. Build Solution (`HZInjector` + `HZPackets`)
```bat
"C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\MSBuild.exe" HZPackets.sln /t:Build /p:Configuration=Release /p:TargetFrameworkVersion=v4.8 /v:minimal
```
Release binaries are emitted to `Build\Release\`:
- `HZInjector.exe`
- `HZPackets.dll`
- `HZNativeHook64.dll` / `HZNativeHook32.dll`
- `EasyHook32.dll` / `EasyHook64.dll` / `EasyLoad32.dll` / `EasyLoad64.dll`

---

## Repository Layout

```text
├── HZInjector/              # Elevated launcher, sortable Process Picker & injection UI
├── HZPackets/               # Injected .NET Studio UI, WinSockHook bridge & HypersTheme
│   ├── Assets/              # Official HYPERS brand icons & wordmark
│   └── Lib/                 # HypersTheme, HypersHexView, SocketOperation, WinSockHook, HZLogger
├── HZNativeHook/            # Pure-native C++ inline detour engine (WS2_32 + ENet)
│   ├── mini_detour.h        # x64/x86 trampoline + rel8 Jcc relocator
│   ├── HZNativeHook.cpp     # Winsock2 + ENet detours, SRWLOCK ring buffer & diagnostics
│   ├── HZNativeHook.def     # HZNative_* stdcall export table
│   └── build_native.bat     # MSVC /MT x64 + x86 build script
├── docs/media/              # Studio showcase GIF & full-resolution UI captures
├── hypers.ico               # Official HYPERS application icon
└── HZPackets.sln            # Visual Studio solution
```

---

<div align="center">
  <sub>Built by <strong><a href="https://github.com/Zodiachz">Zodiachz</a></strong> · <strong>HYPERS ZONE</strong></sub>
</div>
