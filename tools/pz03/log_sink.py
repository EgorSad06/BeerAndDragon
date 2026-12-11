#!/usr/bin/env python3
"""Принимающая сторона журналирования в отдельный процесс (МДК.01.04 ПЗ-3, Р2).

Передающая сторона -- игра с аргументом -logSink 127.0.0.1:<порт> (Assets/Game/Scripts/Diagnostics/LogSinkClient.cs).
Контракт обмена -- docs/pz03/protocol.md, раздел 2:
  кадр = 4 байта длины тела (беззнаковое, старший байт первым) + тело UTF-8; предел тела MAX_FRAME байт;
  EOF между кадрами -- штатное завершение (передающая сторона закрыла поток), выход с кодом 0;
  EOF внутри кадра -- обрыв, код 2; длина больше предела -- кадр отвергается ДО выделения памяти, код 3.

  python tools/pz03/log_sink.py --port 5055 [--out принято.log] [--chunk N] [--close-after K] [--once-delay С]

--chunk N        читать не больше N байт за вызов recv (кадр гарантированно приходит частями);
--close-after K  закрыть соединение после K кадров (проверка поведения передающей стороны при закрытии приёмника);
--quiet          не печатать тела кадров, только итог.
"""
import argparse
import os
import socket
import sys
import time

if hasattr(sys.stdout, "reconfigure"):
    sys.stdout.reconfigure(encoding="utf-8")

MAX_FRAME = 64 * 1024


class FrameError(Exception):
    def __init__(self, code, message):
        super().__init__(message)
        self.code = code


def read_exact(recv, n, chunk, stats):
    """Читает ровно n байт. None -- EOF до первого байта; FrameError(2) -- EOF после части данных."""
    buf = bytearray()
    while len(buf) < n:
        part = recv(min(chunk, n - len(buf)))
        stats["reads"] += 1
        if not part:
            if not buf:
                return None
            raise FrameError(2, f"обрыв посреди кадра: получено {len(buf)} из {n} байт")
        buf += part
    return bytes(buf)


def read_frames(recv, chunk=65536, stats=None):
    """Генератор тел кадров из потока байтов (сокет или канал): одно чтение != один кадр."""
    stats = stats if stats is not None else {"reads": 0}
    while True:
        head = read_exact(recv, 4, chunk, stats)
        if head is None:
            return                                   # штатный EOF между кадрами
        length = int.from_bytes(head, "big")
        if length > MAX_FRAME:
            raise FrameError(3, f"длина кадра {length} больше предела {MAX_FRAME} -- кадр отвергнут, память не выделялась")
        body = read_exact(recv, length, chunk, stats) if length else b""
        if body is None:
            raise FrameError(2, f"обрыв после заголовка кадра длиной {length}")
        yield body


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--host", default="127.0.0.1")
    ap.add_argument("--port", type=int, default=5055)
    ap.add_argument("--out", help="файл, куда писать принятые строки")
    ap.add_argument("--chunk", type=int, default=65536)
    ap.add_argument("--close-after", type=int, default=0)
    ap.add_argument("--quiet", action="store_true")
    args = ap.parse_args()

    srv = socket.socket(socket.AF_INET, socket.SOCK_STREAM)
    srv.bind((args.host, args.port))
    srv.listen(1)
    print(f"[sink] pid={os.getpid()} слушает {args.host}:{args.port}, recv по {args.chunk} байт", flush=True)
    conn, peer = srv.accept()
    srv.close()                                      # второй стороны не ждём: конец слушающего сокета не нужен
    print(f"[sink] соединение от {peer[0]}:{peer[1]}", flush=True)
    out = open(args.out, "w", encoding="utf-8") if args.out else None
    stats = {"reads": 0}
    frames, code, started = 0, 0, time.time()
    try:
        for body in read_frames(conn.recv, args.chunk, stats):
            frames += 1
            text = body.decode("utf-8", errors="replace")
            if out:
                out.write(text + "\n")
            if not args.quiet:
                print(f"[sink] кадр {frames} ({len(body)} Б): {text[:150]}", flush=True)
            if args.close_after and frames >= args.close_after:
                print(f"[sink] закрываю соединение после {frames} кадров (--close-after)", flush=True)
                code = 10
                break
        else:
            print(f"[sink] EOF между кадрами: передающая сторона закрыла поток", flush=True)
    except FrameError as e:
        print(f"[sink] ОШИБКА: {e}", flush=True)
        code = e.code
    except ConnectionResetError as e:
        print(f"[sink] ОШИБКА: соединение сброшено передающей стороной ({e})", flush=True)
        code = 2
    finally:
        conn.close()
        if out:
            out.close()
    print(f"[sink] принято кадров {frames}, вызовов recv {stats['reads']}, {time.time() - started:.1f} с, код {code}", flush=True)
    return 0 if code == 10 else code


if __name__ == "__main__":
    sys.exit(main())
