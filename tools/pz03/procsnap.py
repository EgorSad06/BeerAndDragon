#!/usr/bin/env python3
"""Снимок процесса Windows системными средствами (МДК.01.04 ПЗ-3, Р1): потоки, память, процессорное время, дескрипторы.

  python tools/pz03/procsnap.py <pid> [--files] [--types] [--label "после запуска"]

Только API Windows (ctypes), без сторонних программ и без прав администратора: наблюдаются процессы своего пользователя.
  - потоки -- CreateToolhelp32Snapshot(TH32CS_SNAPTHREAD);
  - память -- GetProcessMemoryInfo: рабочий набор (WorkingSetSize) и приватная память (PrivateUsage);
  - процессорное время -- GetProcessTimes (ядро + пользователь);
  - дескрипторы -- NtQueryInformationProcess(ProcessHandleSnapshotInformation = 51): список дескрипторов процесса
    с типом объекта (NtQueryObject, ObjectTypeInformation); для файлов на диске -- путь (DuplicateHandle +
    GetFileType == FILE_TYPE_DISK + GetFinalPathNameByHandleW). Имена каналов и сокетов не запрашиваются: синхронный
    запрос имени у канала может зависнуть; сокеты (\\Device\\Afd) видны как тип File с типом устройства PIPE/UNKNOWN,
    их состояние даёт Get-NetTCPConnection.
Чужие дескрипторы не закрываются: копия (DuplicateHandle) закрывается сразу после запроса.
"""
import argparse
import ctypes
import ctypes.wintypes as wt
import sys
from collections import Counter

if hasattr(sys.stdout, "reconfigure"):
    sys.stdout.reconfigure(encoding="utf-8")

k32 = ctypes.WinDLL("kernel32", use_last_error=True)
ntdll = ctypes.WinDLL("ntdll")
psapi = ctypes.WinDLL("psapi", use_last_error=True)

PROCESS_QUERY_INFORMATION, PROCESS_VM_READ, PROCESS_DUP_HANDLE = 0x0400, 0x0010, 0x0040
DUPLICATE_SAME_ACCESS = 2
TH32CS_SNAPTHREAD = 4
FILE_TYPE_DISK, FILE_TYPE_PIPE, FILE_TYPE_CHAR = 1, 3, 2


class THREADENTRY32(ctypes.Structure):
    _fields_ = [("dwSize", wt.DWORD), ("cntUsage", wt.DWORD), ("th32ThreadID", wt.DWORD),
                ("th32OwnerProcessID", wt.DWORD), ("tpBasePri", wt.LONG), ("tpDeltaPri", wt.LONG), ("dwFlags", wt.DWORD)]


class PROCESS_MEMORY_COUNTERS_EX(ctypes.Structure):
    _fields_ = [("cb", wt.DWORD), ("PageFaultCount", wt.DWORD), ("PeakWorkingSetSize", ctypes.c_size_t),
                ("WorkingSetSize", ctypes.c_size_t), ("QuotaPeakPagedPoolUsage", ctypes.c_size_t),
                ("QuotaPagedPoolUsage", ctypes.c_size_t), ("QuotaPeakNonPagedPoolUsage", ctypes.c_size_t),
                ("QuotaNonPagedPoolUsage", ctypes.c_size_t), ("PagefileUsage", ctypes.c_size_t),
                ("PeakPagefileUsage", ctypes.c_size_t), ("PrivateUsage", ctypes.c_size_t)]


class HANDLE_ENTRY(ctypes.Structure):     # PROCESS_HANDLE_TABLE_ENTRY_INFO
    _fields_ = [("HandleValue", ctypes.c_void_p), ("HandleCount", ctypes.c_size_t), ("PointerCount", ctypes.c_size_t),
                ("GrantedAccess", wt.ULONG), ("ObjectTypeIndex", wt.ULONG), ("HandleAttributes", wt.ULONG), ("Reserved", wt.ULONG)]


class UNICODE_STRING(ctypes.Structure):
    _fields_ = [("Length", wt.USHORT), ("MaximumLength", wt.USHORT), ("Buffer", wt.LPWSTR)]


k32.OpenProcess.restype = wt.HANDLE
k32.OpenProcess.argtypes = [wt.DWORD, wt.BOOL, wt.DWORD]
k32.DuplicateHandle.argtypes = [wt.HANDLE, wt.HANDLE, wt.HANDLE, ctypes.POINTER(wt.HANDLE), wt.DWORD, wt.BOOL, wt.DWORD]
k32.GetCurrentProcess.restype = wt.HANDLE
k32.CloseHandle.argtypes = [wt.HANDLE]
k32.GetFileType.argtypes = [wt.HANDLE]
k32.GetFinalPathNameByHandleW.argtypes = [wt.HANDLE, wt.LPWSTR, wt.DWORD, wt.DWORD]
k32.CreateToolhelp32Snapshot.restype = wt.HANDLE
ntdll.NtQueryInformationProcess.argtypes = [wt.HANDLE, ctypes.c_int, ctypes.c_void_p, wt.ULONG, ctypes.POINTER(wt.ULONG)]
ntdll.NtQueryObject.argtypes = [wt.HANDLE, ctypes.c_int, ctypes.c_void_p, wt.ULONG, ctypes.POINTER(wt.ULONG)]


def threads_of(pid):
    snap = k32.CreateToolhelp32Snapshot(TH32CS_SNAPTHREAD, 0)
    te = THREADENTRY32()
    te.dwSize = ctypes.sizeof(te)
    count = 0
    ok = k32.Thread32First(snap, ctypes.byref(te))
    while ok:
        if te.th32OwnerProcessID == pid:
            count += 1
        ok = k32.Thread32Next(snap, ctypes.byref(te))
    k32.CloseHandle(snap)
    return count


def handle_snapshot(hproc):
    size = 1 << 16
    while True:
        buf = ctypes.create_string_buffer(size)
        ret = wt.ULONG(0)
        status = ntdll.NtQueryInformationProcess(hproc, 51, buf, size, ctypes.byref(ret)) & 0xFFFFFFFF
        if status == 0xC0000004:                       # STATUS_INFO_LENGTH_MISMATCH
            size = max(size * 2, ret.value + 4096)
            continue
        if status != 0:
            raise OSError(f"NtQueryInformationProcess(51): 0x{status:08X}")
        count = ctypes.c_size_t.from_buffer(buf, 0).value
        arr = (HANDLE_ENTRY * count).from_buffer(buf, 2 * ctypes.sizeof(ctypes.c_size_t))
        return [(e.HandleValue or 0, e.ObjectTypeIndex, e.GrantedAccess) for e in arr]


def object_type(h):
    buf = ctypes.create_string_buffer(1024)
    if ntdll.NtQueryObject(h, 2, buf, 1024, None) != 0:   # ObjectTypeInformation
        return "?"
    return UNICODE_STRING.from_buffer(buf).Buffer or "?"


def snapshot(pid, want_files):
    hproc = k32.OpenProcess(PROCESS_QUERY_INFORMATION | PROCESS_VM_READ | PROCESS_DUP_HANDLE, False, pid)
    if not hproc:
        raise OSError(f"OpenProcess({pid}): ошибка {ctypes.get_last_error()}")
    try:
        pmc = PROCESS_MEMORY_COUNTERS_EX()
        pmc.cb = ctypes.sizeof(pmc)
        psapi.GetProcessMemoryInfo(hproc, ctypes.byref(pmc), pmc.cb)
        ft = [wt.FILETIME() for _ in range(4)]
        k32.GetProcessTimes(hproc, *[ctypes.byref(f) for f in ft])
        to_s = lambda f: ((f.dwHighDateTime << 32) | f.dwLowDateTime) / 1e7  # noqa: E731
        entries = handle_snapshot(hproc)
        types, files, cache = Counter(), [], {}
        me = k32.GetCurrentProcess()
        for value, type_index, _ in entries:
            dup = wt.HANDLE()
            if not k32.DuplicateHandle(hproc, wt.HANDLE(value), me, ctypes.byref(dup), 0, False, DUPLICATE_SAME_ACCESS):
                types[cache.get(type_index, f"#{type_index}")] += 1
                continue
            try:
                tname = cache.get(type_index) or object_type(dup)
                cache[type_index] = tname
                if tname == "File":
                    ftype = k32.GetFileType(dup)
                    kind = {FILE_TYPE_DISK: "File(disk)", FILE_TYPE_PIPE: "File(pipe/socket)", FILE_TYPE_CHAR: "File(char)"}.get(ftype, "File(other)")
                    types[kind] += 1
                    if want_files and ftype == FILE_TYPE_DISK:
                        pbuf = ctypes.create_unicode_buffer(1024)
                        n = k32.GetFinalPathNameByHandleW(dup, pbuf, 1024, 0)
                        files.append((value, pbuf.value[4:] if n else "?"))
                else:
                    types[tname] += 1
            finally:
                k32.CloseHandle(dup)
        return {
            "threads": threads_of(pid), "ws": pmc.WorkingSetSize, "private": pmc.PrivateUsage,
            "cpu": to_s(ft[2]) + to_s(ft[3]), "handles": len(entries), "types": types, "files": files,
        }
    finally:
        k32.CloseHandle(hproc)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("pid", type=int)
    ap.add_argument("--files", action="store_true", help="пути открытых файлов на диске")
    ap.add_argument("--filter", default="", help="показывать только файлы, путь которых содержит строку")
    ap.add_argument("--label", default="")
    a = ap.parse_args()
    s = snapshot(a.pid, a.files)
    print(f"[{a.label}] pid={a.pid} потоков={s['threads']} рабочий набор={s['ws'] / 2**20:.1f} МиБ "
          f"приватная={s['private'] / 2**20:.1f} МиБ ЦП={s['cpu']:.2f} с дескрипторов={s['handles']}")
    print("  по типам: " + ", ".join(f"{k} {v}" for k, v in sorted(s["types"].items(), key=lambda x: -x[1])))
    for value, path in s["files"]:
        if a.filter.lower() in path.lower():
            print(f"  0x{value:04X}  {path}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
