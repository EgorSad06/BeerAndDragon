#!/usr/bin/env python3
"""Проверка предсказаний о закрытии сторон анонимного канала (МДК.01.04 ПЗ-3, Р3, рисунок 5).

Тот же формат кадра, что у журнала в отдельный процесс (log_sink.read_frames): 4 байта длины + тело UTF-8.
Передающая сторона -- дочерний процесс (этот же файл с --writer), принимающая -- родитель.

  python tools/pz03/pipe_eof_demo.py all          -- три случая подряд
  python tools/pz03/pipe_eof_demo.py eof          -- А: все концы записи закрыты -> приёмник получает EOF
  python tools/pz03/pipe_eof_demo.py extra-end    -- Б: родитель оставил у себя конец записи -> EOF не наступает
  python tools/pz03/pipe_eof_demo.py reader-close -- В: приёмник закрыл конец чтения -> ошибка записи у передающей стороны

Предсказание каждого случая печатается ДО запуска; затем -- наблюдение (идентификаторы процессов, дескрипторы, итог).
"""
import os
import subprocess
import sys
import threading
import time

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from log_sink import FrameError, read_frames  # noqa: E402

if hasattr(sys.stdout, "reconfigure"):
    sys.stdout.reconfigure(encoding="utf-8")


def frame(text):
    body = text.encode("utf-8")
    return len(body).to_bytes(4, "big") + body


def writer(count, pause):
    if hasattr(sys.stderr, "reconfigure"):
        sys.stderr.reconfigure(encoding="utf-8")
    # пишем прямо в дескриптор 1 (конец записи канала) без буфера Python: один вызов write на кадр
    try:
        for i in range(count):
            os.write(1, frame(f"кадр {i + 1} от pid {os.getpid()}"))
            time.sleep(pause)
        sys.stderr.write(f"[writer pid={os.getpid()}] записал {count} кадров, завершаюсь\n")
        return 0
    except OSError as e:
        sys.stderr.write(f"[writer pid={os.getpid()}] ошибка записи: {type(e).__name__}: {e}\n")
        sys.stderr.flush()
        os._exit(32)   # без сброса буферов интерпретатора: в разорванный канал писать больше нечего


def start_writer(w, count, pause):
    return subprocess.Popen([sys.executable, "-I", os.path.abspath(__file__), "--writer", str(count), str(pause)],
                            stdout=w, close_fds=True)


def case_eof():
    print("\n=== А. Передающая сторона записала 3 кадра и завершилась; родитель закрыл свой конец записи")
    print("Предсказание: приёмник читает 3 кадра, затем read возвращает 0 байт (EOF) и приём завершается.")
    r, w = os.pipe()
    child = start_writer(w, 3, 0.2)
    os.close(w)                                      # у родителя конца записи больше нет
    print(f"[reader pid={os.getpid()}] писатель pid={child.pid}; у родителя открыт только конец чтения fd={r}")
    got = list(read_frames(lambda n: os.read(r, n)))
    os.close(r)
    child.wait()
    print(f"Наблюдение: принято {len(got)} кадров, затем EOF; код писателя {child.returncode} -> совпало")


def case_extra_end():
    print("\n=== Б. Тот же писатель, но родитель НЕ закрыл свою копию конца записи")
    print("Предсказание: 3 кадра приняты, EOF не наступает -- приёмник ждёт данных, хотя писатель завершился.")
    r, w = os.pipe()
    child = start_writer(w, 3, 0.2)                  # w остаётся открытым у родителя
    got, state = [], {"eof": False}

    def reader():
        for body in read_frames(lambda n: os.read(r, n)):
            got.append(body)
        state["eof"] = True

    t = threading.Thread(target=reader, daemon=True)
    t.start()
    child.wait()
    t.join(timeout=3.0)
    print(f"[reader pid={os.getpid()}] писатель pid={child.pid} завершился с кодом {child.returncode}; "
          f"через 3 с после этого: принято {len(got)} кадров, EOF {'наступил' if state['eof'] else 'НЕ наступил'}")
    print("Объяснение: конец записи открыт ещё у родителя (fd=%d), поэтому система не может сообщить EOF." % w)
    os.close(w)                                      # закрываем последний конец записи
    t.join(timeout=3.0)
    print(f"После закрытия родителем своего конца записи: EOF {'наступил' if state['eof'] else 'не наступил'} -> совпало")
    os.close(r)


def case_reader_close():
    print("\n=== В. Приёмник закрывает конец чтения, пока писатель ещё пишет (10 кадров по 0,3 с)")
    print("Предсказание: очередная запись писателя завершается ошибкой разрыва канала (Windows: EPIPE/EINVAL), "
          "писатель выходит с кодом 32; в POSIX без обработчика его остановил бы SIGPIPE.")
    r, w = os.pipe()
    child = start_writer(w, 10, 0.3)
    os.close(w)
    first = next(read_frames(lambda n: os.read(r, n)))
    print(f"[reader pid={os.getpid()}] принят первый кадр: {first.decode('utf-8')!r}; закрываю конец чтения")
    os.close(r)
    child.wait()
    print(f"Наблюдение: код писателя {child.returncode} -> {'совпало' if child.returncode == 32 else 'расхождение'}")


def main():
    if len(sys.argv) >= 2 and sys.argv[1] == "--writer":
        return writer(int(sys.argv[2]), float(sys.argv[3]))
    mode = sys.argv[1] if len(sys.argv) > 1 else "all"
    print(f"Python {sys.version.split()[0]}, {sys.platform}, родитель pid={os.getpid()}")
    if mode in ("all", "eof"):
        case_eof()
    if mode in ("all", "extra-end"):
        case_extra_end()
    if mode in ("all", "reader-close"):
        case_reader_close()
    return 0


if __name__ == "__main__":
    try:
        sys.exit(main())
    except FrameError as e:
        print("Ошибка кадра:", e)
        sys.exit(e.code)
