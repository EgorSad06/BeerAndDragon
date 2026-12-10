#!/usr/bin/env python3
"""Минимальный трассировщик системных вызовов на ptrace (Linux x86-64) -- замена strace (МДК.01.04 ПЗ-3, Р1/Р3).

  python3 tools/pz03/ptrace_trace.py [-o трасса.txt] [--all] -- <программа> [аргументы...]

Запускает программу под ptrace (PTRACE_TRACEME), следует за потоками и дочерними процессами
(PTRACE_O_TRACECLONE/FORK/VFORK/EXEC), останавливает каждый системный вызов (PTRACE_SYSCALL) и печатает
вызовы работы с файлами, каналами и сокетами: «время [pid/tid] имя(аргументы) = результат». Пути (open/openat/
rename/unlink) читаются из памяти процесса через /proc/<tid>/mem. Без --all вызовы ожидания и памяти (futex, mmap,
nanosleep...) не печатаются. Только процессы своего пользователя, прав root не нужно (если не запрещено yama/ptrace_scope).

Ограничения: замедляет процесс в разы (две остановки на вызов); x86-64 only; печатаются номера, а не имена
сигналов; буфер данных read/write не показывается -- только дескриптор и число байт.
"""
import ctypes
import os
import signal
import sys
import time

PTRACE_TRACEME, PTRACE_CONT, PTRACE_SYSCALL, PTRACE_GETREGS, PTRACE_SETOPTIONS, PTRACE_GETEVENTMSG = 0, 7, 24, 12, 0x4200, 0x4201
O_TRACESYSGOOD, O_TRACEFORK, O_TRACEVFORK, O_TRACECLONE, O_TRACEEXEC, O_EXITKILL = 1, 2, 4, 8, 0x10, 0x100000
WALL = 0x40000000

NAMES = {0: "read", 1: "write", 2: "open", 3: "close", 17: "pread64", 18: "pwrite64", 19: "readv", 20: "writev",
         22: "pipe", 32: "dup", 33: "dup2", 41: "socket", 42: "connect", 43: "accept", 44: "sendto", 45: "recvfrom",
         46: "sendmsg", 47: "recvmsg", 48: "shutdown", 49: "bind", 50: "listen", 56: "clone", 57: "fork", 59: "execve",
         62: "kill", 72: "fcntl", 74: "fsync", 75: "fdatasync", 77: "ftruncate", 82: "rename", 87: "unlink",
         257: "openat", 263: "unlinkat", 264: "renameat", 288: "accept4", 292: "dup3", 293: "pipe2", 316: "renameat2",
         435: "clone3", 231: "exit_group", 60: "exit"}
PATH_ARG = {"open": 0, "openat": 1, "rename": 0, "unlink": 0, "unlinkat": 1, "renameat": 1, "renameat2": 1, "execve": 0}


class Regs(ctypes.Structure):
    _fields_ = [(n, ctypes.c_ulonglong) for n in (
        "r15", "r14", "r13", "r12", "rbp", "rbx", "r11", "r10", "r9", "r8", "rax", "rcx", "rdx", "rsi", "rdi",
        "orig_rax", "rip", "cs", "eflags", "rsp", "ss", "fs_base", "gs_base", "ds", "es", "fs", "gs")]


libc = ctypes.CDLL(None, use_errno=True)
libc.ptrace.restype = ctypes.c_long
libc.ptrace.argtypes = [ctypes.c_long, ctypes.c_long, ctypes.c_void_p, ctypes.c_void_p]


def ptrace(req, pid, addr=0, data=0):
    return libc.ptrace(req, pid, ctypes.c_void_p(addr), ctypes.c_void_p(data))


def read_str(tid, addr, limit=200):
    try:
        with open(f"/proc/{tid}/mem", "rb", 0) as m:
            m.seek(addr)
            data = m.read(limit)
        return data.split(b"\0", 1)[0].decode("utf-8", "replace")
    except (OSError, ValueError, OverflowError):
        return f"0x{addr:x}"


def fmt_args(tid, name, r):
    a = [r.rdi, r.rsi, r.rdx, r.r10]
    sa = lambda v: ctypes.c_longlong(v).value  # noqa: E731
    if name in PATH_ARG:
        i = PATH_ARG[name]
        parts = [str(sa(x)) for x in a[:i]] + [f'"{read_str(tid, a[i])}"']
        if name in ("open", "openat"):
            parts.append(hex(a[i + 1]))
        return ", ".join(parts)
    if name in ("read", "write", "recvfrom", "sendto", "pread64", "pwrite64", "readv", "writev", "recvmsg", "sendmsg"):
        return f"{sa(a[0])}, …, {a[2]}"
    if name in ("close", "dup", "fsync", "fdatasync", "listen", "shutdown", "accept", "accept4", "connect", "bind", "ftruncate"):
        return ", ".join(str(sa(x)) for x in a[:2])
    if name in ("dup2", "dup3", "socket", "fcntl"):
        return ", ".join(str(sa(x)) for x in a[:3])
    if name in ("pipe", "pipe2"):
        return f"0x{a[0]:x}"
    return ", ".join(hex(x) for x in a[:3])


def main():
    argv = sys.argv[1:]
    out, show_all = sys.stdout, False
    while argv and argv[0] != "--":
        if argv[0] == "-o":
            out = open(argv[1], "w", encoding="utf-8")
            argv = argv[2:]
        elif argv[0] == "--all":
            show_all, argv = True, argv[1:]
        else:
            break
    if argv and argv[0] == "--":
        argv = argv[1:]
    if not argv:
        print(__doc__)
        return 2

    child = os.fork()
    if child == 0:
        ptrace(PTRACE_TRACEME, 0)
        os.kill(os.getpid(), signal.SIGSTOP)
        os.execvp(argv[0], argv)
    os.waitpid(child, WALL)
    opts = O_TRACESYSGOOD | O_TRACEFORK | O_TRACEVFORK | O_TRACECLONE | O_TRACEEXEC | O_EXITKILL
    ptrace(PTRACE_SETOPTIONS, child, 0, opts)
    ptrace(PTRACE_SYSCALL, child)
    t0 = time.time()
    in_call, entry, tgid = {}, {}, {child: child}
    alive, code = {child}, 0
    print(f"# ptrace_trace: pid {child}: {' '.join(argv)}", file=out, flush=True)
    while alive:
        try:
            tid, status = os.waitpid(-1, WALL)
        except ChildProcessError:
            break
        if os.WIFEXITED(status) or os.WIFSIGNALED(status):
            alive.discard(tid)
            if tid == child:
                code = os.WEXITSTATUS(status) if os.WIFEXITED(status) else -os.WTERMSIG(status)
            continue
        if not os.WIFSTOPPED(status):
            continue
        sig, event = os.WSTOPSIG(status), status >> 16
        inject = 0
        if sig == (signal.SIGTRAP | 0x80):
            regs = Regs()
            ptrace(PTRACE_GETREGS, tid, 0, ctypes.addressof(regs))
            if not in_call.get(tid):
                in_call[tid] = True
                name = NAMES.get(regs.orig_rax)
                entry[tid] = (name, fmt_args(tid, name, regs) if name else "", regs.orig_rax) if (name or show_all) else None
                if name in ("exit_group", "exit") and entry[tid]:
                    print(f"{time.time() - t0:9.4f} [{tgid.get(tid, tid)}/{tid}] {name}({entry[tid][1]})", file=out, flush=True)
                    entry[tid] = None
            else:
                in_call[tid] = False
                e = entry.pop(tid, None)
                if e:
                    name, args, nr = e
                    ret = ctypes.c_longlong(regs.rax).value
                    shown = f"{ret}" if ret >= 0 else f"-1 (errno {-ret})"
                    print(f"{time.time() - t0:9.4f} [{tgid.get(tid, tid)}/{tid}] {name or f'syscall_{nr}'}({args}) = {shown}", file=out, flush=True)
        elif sig == signal.SIGTRAP and event:
            msg = ctypes.c_ulong()
            ptrace(PTRACE_GETEVENTMSG, tid, 0, ctypes.addressof(msg))
            if event in (1, 2, 3):        # FORK, VFORK, CLONE
                new = msg.value
                alive.add(new)
                tgid[new] = tgid.get(tid, tid) if event == 3 else new
        elif sig == signal.SIGSTOP and tid not in in_call:
            in_call[tid] = False          # первая остановка нового потока/процесса
            alive.add(tid)
        else:
            inject = sig
        ptrace(PTRACE_SYSCALL, tid, 0, inject)
    print(f"# завершён с кодом {code}, {time.time() - t0:.2f} с", file=out, flush=True)
    return code


if __name__ == "__main__":
    sys.exit(main())
