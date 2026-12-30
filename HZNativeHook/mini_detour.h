#pragma once
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <stdint.h>
#include <string.h>

namespace MiniDetour {

struct HookEntry {
    void* target;
    void* detour;
    void* trampoline;
    void* relay;
    uint8_t origBytes[32];
    uint8_t patchBytes[32];
    size_t stolenLen;
    bool installed;
};

struct DecodedInsn {
    size_t len;
    bool isRipRel;
    size_t dispOffset;
    bool isRel32Branch; // E8 or E9
    bool isRel8Jmp;     // EB
    bool isRel8Jcc;     // 70..7F
    bool isUnsupportedBranch; // near conditional or ret inside prologue
};

// Accurate x86/x64 instruction length decoder covering standard Windows DLL prologues,
// hotpatch stubs, jump thunks, RIP-relative addressing, ModRM/SIB, VEX-free system code.
static bool DecodeInsn(const uint8_t* p, bool is64, DecodedInsn& out) {
    memset(&out, 0, sizeof(out));
    size_t i = 0;
    bool hasOpSize = false;
    bool hasAddrSize = false;
    uint8_t rex = 0;

    // 1. Legacy prefixes
    while (i < 15) {
        uint8_t b = p[i];
        if (b == 0x66) { hasOpSize = true; i++; }
        else if (b == 0x67) { hasAddrSize = true; i++; }
        else if (b == 0xF0 || b == 0xF2 || b == 0xF3 ||
                 b == 0x26 || b == 0x2E || b == 0x36 || b == 0x3E ||
                 b == 0x64 || b == 0x65) {
            i++;
        } else {
            break;
        }
    }

    // 2. REX prefix (x64 only)
    if (is64 && i < 15 && (p[i] & 0xF0) == 0x40) {
        rex = p[i++];
    }

    if (i >= 15) return false;

    bool rexW = (rex & 0x08) != 0;
    uint8_t op = p[i++];
    bool twoByte = false;
    bool threeByte38 = false;
    bool threeByte3A = false;

    if (op == 0x0F) {
        if (i >= 15) return false;
        op = p[i++];
        twoByte = true;
        if (op == 0x38) {
            if (i >= 15) return false;
            op = p[i++];
            threeByte38 = true;
        } else if (op == 0x3A) {
            if (i >= 15) return false;
            op = p[i++];
            threeByte3A = true;
        }
    }

    bool hasModRM = false;
    size_t immSize = 0;

    auto imm32Or16 = [&]() -> size_t {
        if (hasOpSize && !rexW) return 2;
        return 4;
    };

    if (!twoByte) {
        if (op <= 0x3F) {
            uint8_t col = op & 0x07;
            if (col <= 3) hasModRM = true;
            else if (col == 4) immSize = 1;
            else if (col == 5) immSize = imm32Or16();
            // col 6, 7: 1-byte (push/pop seg, daa/das/aaa/aas)
        } else if (op >= 0x40 && op <= 0x5F) {
            // inc/dec (x86) or push/pop reg
        } else if (op >= 0x60 && op <= 0x6F) {
            switch (op) {
                case 0x62: hasModRM = true; break;
                case 0x63: hasModRM = true; break; // MOVSXD / ARPL
                case 0x68: immSize = imm32Or16(); break;
                case 0x69: hasModRM = true; immSize = imm32Or16(); break;
                case 0x6A: immSize = 1; break;
                case 0x6B: hasModRM = true; immSize = 1; break;
                default: break;
            }
        } else if (op >= 0x70 && op <= 0x7F) {
            out.isRel8Jcc = true;
            out.dispOffset = i;
            immSize = 1;
        } else if (op >= 0x80 && op <= 0x8F) {
            hasModRM = true;
            if (op == 0x80 || op == 0x82 || op == 0x83) immSize = 1;
            else if (op == 0x81) immSize = imm32Or16();
        } else if (op >= 0x90 && op <= 0x9F) {
            if (op == 0x9A) { immSize = imm32Or16() + 2; out.isUnsupportedBranch = true; }
        } else if (op >= 0xA0 && op <= 0xA3) {
            immSize = is64 ? (hasAddrSize ? 4 : 8) : (hasAddrSize ? 2 : 4);
        } else if (op >= 0xA4 && op <= 0xAF) {
            if (op == 0xA8) immSize = 1;
            else if (op == 0xA9) immSize = imm32Or16();
        } else if (op >= 0xB0 && op <= 0xB7) {
            immSize = 1;
        } else if (op >= 0xB8 && op <= 0xBF) {
            immSize = rexW ? 8 : (hasOpSize ? 2 : 4);
        } else if (op >= 0xC0 && op <= 0xCF) {
            switch (op) {
                case 0xC0: case 0xC1: hasModRM = true; immSize = 1; break;
                case 0xC2: immSize = 2; out.isUnsupportedBranch = true; break;
                case 0xC3: out.isUnsupportedBranch = true; break;
                case 0xC4: case 0xC5: hasModRM = true; break;
                case 0xC6: hasModRM = true; immSize = 1; break;
                case 0xC7: hasModRM = true; immSize = imm32Or16(); break;
                case 0xC8: immSize = 3; break;
                case 0xCA: immSize = 2; out.isUnsupportedBranch = true; break;
                case 0xCB: out.isUnsupportedBranch = true; break;
                case 0xCD: immSize = 1; break;
                default: break;
            }
        } else if (op >= 0xD0 && op <= 0xDF) {
            if (op <= 0xD3 || op >= 0xD8) hasModRM = true;
            else if (op == 0xD4 || op == 0xD5) immSize = 1;
        } else if (op >= 0xE0 && op <= 0xEF) {
            switch (op) {
                case 0xE0: case 0xE1: case 0xE2: case 0xE3:
                    immSize = 1; out.isUnsupportedBranch = true; break;
                case 0xE4: case 0xE5: case 0xE6: case 0xE7:
                    immSize = 1; break;
                case 0xE8: case 0xE9:
                    out.isRel32Branch = true;
                    out.dispOffset = i;
                    immSize = 4;
                    break;
                case 0xEA:
                    immSize = imm32Or16() + 2; out.isUnsupportedBranch = true; break;
                case 0xEB:
                    out.isRel8Jmp = true;
                    out.dispOffset = i;
                    immSize = 1;
                    break;
                default: break;
            }
        } else if (op >= 0xF0 && op <= 0xFF) {
            if (op == 0xF6 || op == 0xF7 || op == 0xFE || op == 0xFF) {
                hasModRM = true;
                if (op == 0xF6 || op == 0xF7) {
                    if (i >= 15) return false;
                    uint8_t reg = (p[i] >> 3) & 7;
                    if (reg == 0 || reg == 1) {
                        immSize = (op == 0xF6) ? 1 : imm32Or16();
                    }
                }
            }
        }
    } else if (threeByte38) {
        hasModRM = true;
    } else if (threeByte3A) {
        hasModRM = true;
        immSize = 1;
    } else {
        // 2-byte 0F xx opcodes
        if (op >= 0x80 && op <= 0x8F) {
            immSize = 4;
            out.isUnsupportedBranch = true;
        } else if (op == 0x05 || op == 0x07 || op == 0x08 || op == 0x09 || op == 0x0B ||
                   op == 0x30 || op == 0x31 || op == 0x32 || op == 0x33 ||
                   op == 0x77 || op == 0xA0 || op == 0xA1 || op == 0xA2 ||
                   op == 0xA8 || op == 0xA9 || (op >= 0xC8 && op <= 0xCF)) {
            hasModRM = false;
        } else {
            hasModRM = true;
            if (op == 0x70 || op == 0x71 || op == 0x72 || op == 0x73 ||
                op == 0xA4 || op == 0xAC || op == 0xBA || op == 0xC2 ||
                op == 0xC4 || op == 0xC5 || op == 0xC6) {
                immSize = 1;
            }
        }
    }

    if (hasModRM) {
        if (i >= 15) return false;
        uint8_t modrm = p[i++];
        uint8_t mod = (modrm >> 6) & 3;
        uint8_t rm = modrm & 7;

        if (!is64 && hasAddrSize) {
            // 16-bit addressing
            if (mod == 0 && rm == 6) i += 2;
            else if (mod == 1) i += 1;
            else if (mod == 2) i += 2;
        } else {
            if (mod != 3 && rm == 4) {
                // SIB byte present
                if (i >= 15) return false;
                uint8_t sib = p[i++];
                uint8_t base = sib & 7;
                if (mod == 0 && base == 5) {
                    i += 4;
                }
            }
            if (mod == 0 && rm == 5) {
                if (is64) {
                    out.isRipRel = true;
                    out.dispOffset = i;
                }
                i += 4;
            } else if (mod == 1) {
                i += 1;
            } else if (mod == 2) {
                i += 4;
            }
        }
    }

    i += immSize;
    if (i > 15) return false;
    out.len = i;
    return true;
}

static uint8_t* AllocNearbyPage(void* target) {
#if defined(_M_X64) || defined(__x86_64__)
    SYSTEM_INFO si = {};
    GetSystemInfo(&si);
    uintptr_t gran = si.dwAllocationGranularity ? si.dwAllocationGranularity : 0x10000;
    uintptr_t base = (uintptr_t)target;
    uintptr_t minAddr = (base > 0x70000000ULL) ? (base - 0x70000000ULL) : (uintptr_t)si.lpMinimumApplicationAddress;
    uintptr_t maxAddr = base + 0x70000000ULL;
    if (maxAddr < base || maxAddr > (uintptr_t)si.lpMaximumApplicationAddress) {
        maxAddr = (uintptr_t)si.lpMaximumApplicationAddress;
    }

    // Search upward then downward for a free region within +-1.75GB
    for (int dir = 0; dir < 2; dir++) {
        uintptr_t cur = (dir == 0) ? ((base + gran) & ~(gran - 1)) : ((base - gran) & ~(gran - 1));
        while ((dir == 0 && cur < maxAddr) || (dir == 1 && cur > minAddr)) {
            MEMORY_BASIC_INFORMATION mbi = {};
            if (!VirtualQuery((void*)cur, &mbi, sizeof(mbi))) break;
            if (mbi.State == MEM_FREE) {
                uintptr_t tryAddr = (dir == 0)
                    ? (((uintptr_t)mbi.BaseAddress + gran - 1) & ~(gran - 1))
                    : ((((uintptr_t)mbi.BaseAddress + mbi.RegionSize) - gran) & ~(gran - 1));
                if (tryAddr >= (uintptr_t)mbi.BaseAddress &&
                    tryAddr + 0x1000 <= (uintptr_t)mbi.BaseAddress + mbi.RegionSize &&
                    tryAddr >= minAddr && tryAddr <= maxAddr) {
                    void* p = VirtualAlloc((void*)tryAddr, 0x1000, MEM_COMMIT | MEM_RESERVE, PAGE_EXECUTE_READWRITE);
                    if (p) return (uint8_t*)p;
                }
            }
            if (dir == 0) {
                uintptr_t next = (uintptr_t)mbi.BaseAddress + mbi.RegionSize;
                if (next <= cur) break;
                cur = (next + gran - 1) & ~(gran - 1);
            } else {
                if ((uintptr_t)mbi.BaseAddress <= gran) break;
                uintptr_t next = ((uintptr_t)mbi.BaseAddress - gran) & ~(gran - 1);
                if (next >= cur) break;
                cur = next;
            }
        }
    }
    return nullptr;
#else
    (void)target;
    return (uint8_t*)VirtualAlloc(nullptr, 0x1000, MEM_COMMIT | MEM_RESERVE, PAGE_EXECUTE_READWRITE);
#endif
}

static bool WriteAbsJump(uint8_t* dst, void* target) {
#if defined(_M_X64) || defined(__x86_64__)
    // FF 25 00 00 00 00 <uint64_t target>
    dst[0] = 0xFF;
    dst[1] = 0x25;
    dst[2] = 0x00;
    dst[3] = 0x00;
    dst[4] = 0x00;
    dst[5] = 0x00;
    uint64_t addr = (uint64_t)(uintptr_t)target;
    memcpy(dst + 6, &addr, 8);
    return true;
#else
    intptr_t rel = (intptr_t)target - ((intptr_t)dst + 5);
    dst[0] = 0xE9;
    int32_t r32 = (int32_t)rel;
    memcpy(dst + 1, &r32, 4);
    return true;
#endif
}

static bool Install(HookEntry& entry, uint8_t* slotBase, void* target, void* detour) {
    memset(&entry, 0, sizeof(entry));
    if (!slotBase || !target || !detour) return false;

#if defined(_M_X64) || defined(__x86_64__)
    const bool is64 = true;
#else
    const bool is64 = false;
#endif

    // Slot layout (128 bytes):
    // [0..95]   trampoline (relocated stolen bytes + jump back to target + stolenLen)
    // [96..127] relay jump (on x64: FF 25 00 00 00 00 <detour64>; on x86: direct E9)
    uint8_t* tramp = slotBase;
    uint8_t* relay = slotBase + 96;
    uint8_t* src = (uint8_t*)target;

    // Verify relay is within int32 range of target (guaranteed on x86 and nearby x64 page)
    void* jumpDest = is64 ? (void*)relay : detour;
    int64_t relToDest = (int64_t)(intptr_t)jumpDest - (int64_t)((intptr_t)src + 5);
    if (relToDest < INT32_MIN || relToDest > INT32_MAX) {
        return false;
    }

    // Decode at least 5 bytes of complete instructions and build relocated trampoline
    size_t srcOff = 0;
    size_t trampOff = 0;
    while (srcOff < 5) {
        DecodedInsn d = {};
        if (!DecodeInsn(src + srcOff, is64, d) || d.len == 0) {
            return false;
        }
        if (d.isUnsupportedBranch) {
            return false;
        }
        if (srcOff + d.len > sizeof(entry.origBytes) || trampOff + d.len + 16 > 96) {
            return false;
        }

        if (d.isRel8Jmp) {
            // Convert EB rel8 -> E9 rel32 (or abs jump) to original destination
            int8_t rel8 = (int8_t)src[srcOff + d.dispOffset];
            uintptr_t origTarget = (uintptr_t)(src + srcOff + d.len) + (intptr_t)rel8;
            int64_t newRel = (int64_t)origTarget - (int64_t)((uintptr_t)(tramp + trampOff) + 5);
            if (newRel >= INT32_MIN && newRel <= INT32_MAX) {
                tramp[trampOff] = 0xE9;
                int32_t r32 = (int32_t)newRel;
                memcpy(tramp + trampOff + 1, &r32, 4);
                trampOff += 5;
            } else {
                WriteAbsJump(tramp + trampOff, (void*)origTarget);
                trampOff += is64 ? 14 : 5;
            }
        } else if (d.isRel8Jcc) {
            if (d.dispOffset == 0) return false;
            uint8_t cc = src[srcOff + d.dispOffset - 1] & 0x0F;
            int8_t rel8 = (int8_t)src[srcOff + d.dispOffset];
            uintptr_t origTarget = (uintptr_t)(src + srcOff + d.len) + (intptr_t)rel8;
            int64_t newRel = (int64_t)origTarget - (int64_t)((uintptr_t)(tramp + trampOff) + 6);
            if (newRel < INT32_MIN || newRel > INT32_MAX) {
                return false;
            }
            tramp[trampOff] = 0x0F;
            tramp[trampOff + 1] = (uint8_t)(0x80 | cc);
            int32_t r32 = (int32_t)newRel;
            memcpy(tramp + trampOff + 2, &r32, 4);
            trampOff += 6;
        } else {
            memcpy(tramp + trampOff, src + srcOff, d.len);
            if (d.isRipRel || d.isRel32Branch) {
                int32_t origDisp = 0;
                memcpy(&origDisp, src + srcOff + d.dispOffset, 4);
                uintptr_t origTarget = (uintptr_t)(src + srcOff + d.len) + (intptr_t)origDisp;
                int64_t newDisp = (int64_t)origTarget - (int64_t)((uintptr_t)(tramp + trampOff + d.len));
                if (newDisp < INT32_MIN || newDisp > INT32_MAX) {
                    return false;
                }
                int32_t nd32 = (int32_t)newDisp;
                memcpy(tramp + trampOff + d.dispOffset, &nd32, 4);
            }
            trampOff += d.len;
        }

        srcOff += d.len;
    }

    // Append jump back from trampoline to (target + srcOff)
    WriteAbsJump(tramp + trampOff, src + srcOff);

    // Write x64 relay jump to detour
    if (is64) {
        WriteAbsJump(relay, detour);
    }

    FlushInstructionCache(GetCurrentProcess(), slotBase, 128);

    // Prepare original & patch byte buffers
    memcpy(entry.origBytes, src, srcOff);
    memcpy(entry.patchBytes, src, srcOff);
    entry.patchBytes[0] = 0xE9;
    int32_t jmpRel = (int32_t)relToDest;
    memcpy(entry.patchBytes + 1, &jmpRel, 4);
    for (size_t k = 5; k < srcOff; k++) {
        entry.patchBytes[k] = 0x90; // NOP padding for clean disassembly
    }

    entry.target = target;
    entry.detour = detour;
    entry.trampoline = tramp;
    entry.relay = relay;
    entry.stolenLen = srcOff;

    // Atomically patch the target prologue
    DWORD oldProt = 0;
    if (!VirtualProtect(src, srcOff < 8 ? 8 : srcOff, PAGE_EXECUTE_READWRITE, &oldProt)) {
        return false;
    }

    if (srcOff <= 8) {
        uint8_t buf8[8];
        memcpy(buf8, src, 8);
        memcpy(buf8, entry.patchBytes, srcOff);
        LONG64 val = 0;
        memcpy(&val, buf8, 8);
        InterlockedExchange64((volatile LONG64*)src, val);
    } else {
        memcpy(src, entry.patchBytes, srcOff);
    }

    DWORD dummy = 0;
    VirtualProtect(src, srcOff < 8 ? 8 : srcOff, oldProt, &dummy);
    FlushInstructionCache(GetCurrentProcess(), src, srcOff);

    entry.installed = true;
    return true;
}

static void Uninstall(HookEntry& entry) {
    if (!entry.installed || !entry.target || entry.stolenLen == 0) return;
    uint8_t* src = (uint8_t*)entry.target;
    DWORD oldProt = 0;
    if (VirtualProtect(src, entry.stolenLen < 8 ? 8 : entry.stolenLen, PAGE_EXECUTE_READWRITE, &oldProt)) {
        if (entry.stolenLen <= 8) {
            uint8_t buf8[8];
            memcpy(buf8, src, 8);
            memcpy(buf8, entry.origBytes, entry.stolenLen);
            LONG64 val = 0;
            memcpy(&val, buf8, 8);
            InterlockedExchange64((volatile LONG64*)src, val);
        } else {
            memcpy(src, entry.origBytes, entry.stolenLen);
        }
        DWORD dummy = 0;
        VirtualProtect(src, entry.stolenLen < 8 ? 8 : entry.stolenLen, oldProt, &dummy);
        FlushInstructionCache(GetCurrentProcess(), src, entry.stolenLen);
    }
    entry.installed = false;
}

} // namespace MiniDetour
