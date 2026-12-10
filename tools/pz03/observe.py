#!/usr/bin/env python3
"""Наблюдение процесса игры и обмена с приёмником журнала в трёх состояниях (МДК.01.04 ПЗ-3, Р1 и Р3, Windows).

  python tools/pz03/observe.py --exe <BeerAndDragon.exe> --out <каталог> [--port 5055]

Сценарий: запускается приёмник журнала (tools/pz03/log_sink.py), затем игра с прогоном модуля-кандидата:
  -decalProbe 200000 -probeRepeat 12 -probeDelay 8 -probeHold 8 -probeOut <out>/obs.csv -logSink 127.0.0.1:<port>
  -config tools/pz04/configs/decal-bounded-1000.json -probeQuit
Снимки (tools/pz03/procsnap.py + Get-NetTCPConnection) делаются:
  1) после запуска -- сцена загружена, серия ещё не началась (идёт -probeDelay);
  2) во время сценария -- после строки журнала «отчёт ... открыт» (дескриптор obs.csv.tmp открыт кодом ProbeReport.Open);
  3) после завершения сценария -- после строки «отчёт ..., строк N» (процесс ещё жив: идёт -probeHold).
Журнал игры пишется в <out>/game.log, вывод приёмника -- в <out>/sink.txt, снимки -- в <out>/snapshots.txt.
"""
import argparse
import os
import subprocess
import sys
import time

if hasattr(sys.stdout, "reconfigure"):
    sys.stdout.reconfigure(encoding="utf-8")

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))


def wait_line(path, needle, timeout):
    end = time.time() + timeout
    while time.time() < end:
        if os.path.exists(path):
            with open(path, encoding="utf-8", errors="replace") as fh:
                for line in fh:
                    if needle in line:
                        return line.strip()
        time.sleep(0.2)
    raise SystemExit(f"не дождался строки «{needle}» в {path}")


def tcp(pids):
    ps = ("Get-NetTCPConnection -OwningProcess " + ",".join(str(p) for p in pids) +
          " -ErrorAction SilentlyContinue | Sort-Object OwningProcess | Format-Table OwningProcess,LocalAddress,LocalPort,"
          "RemoteAddress,RemotePort,State -AutoSize | Out-String -Width 160")
    return subprocess.run(["powershell", "-NoProfile", "-Command", ps], capture_output=True, text=True,
                          encoding="cp866", errors="replace").stdout.strip()


def snap(pid, label, flt):
    return subprocess.run([sys.executable, "-I", os.path.join(HERE, "procsnap.py"), str(pid), "--files", "--filter", flt,
                           "--label", label], capture_output=True, text=True, encoding="utf-8").stdout.rstrip()


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--exe", required=True)
    ap.add_argument("--out", required=True)
    ap.add_argument("--port", type=int, default=5055)
    a = ap.parse_args()
    os.makedirs(a.out, exist_ok=True)
    log = os.path.join(a.out, "game.log")
    for f in ("game.log", "obs.csv", "sink.txt", "snapshots.txt"):
        if os.path.exists(os.path.join(a.out, f)):
            os.remove(os.path.join(a.out, f))

    sink_out = open(os.path.join(a.out, "sink.txt"), "w", encoding="utf-8")
    sink = subprocess.Popen([sys.executable, "-I", os.path.join(HERE, "log_sink.py"), "--port", str(a.port), "--quiet",
                             "--out", os.path.join(a.out, "sink-frames.log")], stdout=sink_out, stderr=subprocess.STDOUT)
    time.sleep(1.0)
    cmd = [a.exe, "-batchmode", "-nographics", "-logFile", log,
           "-config", os.path.join(ROOT, "tools", "pz04", "configs", "decal-bounded-1000.json"),
           "-decalProbe", "200000", "-probeRepeat", "12", "-probeDelay", "8", "-probeHold", "8",
           "-probeOut", os.path.join(a.out, "obs.csv"), "-logSink", f"127.0.0.1:{a.port}", "-probeQuit"]
    game = subprocess.Popen(cmd, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    lines = [f"> {' '.join(cmd)}", f"игра pid={game.pid}, приёмник журнала pid={sink.pid}", ""]
    flt = os.path.basename(a.out) if False else ""

    wait_line(log, "Загружена сцена 'SampleScene'", 60)
    time.sleep(2.0)
    lines += [snap(game.pid, "1. после запуска: сцена загружена, серия не началась", flt), tcp([game.pid, sink.pid]), ""]

    opened = wait_line(log, "отчёт", 60)
    time.sleep(2.0)
    lines += [f"журнал: {opened}", snap(game.pid, "2. во время сценария: серия идёт, отчёт открыт", flt),
              tcp([game.pid, sink.pid]), ""]

    done = wait_line(log, "строк 12", 300)
    time.sleep(1.5)
    lines += [f"журнал: {done}", snap(game.pid, "3. после сценария: отчёт опубликован, идёт -probeHold", flt),
              tcp([game.pid, sink.pid]), ""]

    game.wait(timeout=120)
    sink.wait(timeout=30)
    sink_out.close()
    lines.append(f"код завершения игры {game.returncode}, приёмника {sink.returncode}")
    text = "\n".join(lines)
    with open(os.path.join(a.out, "snapshots.txt"), "w", encoding="utf-8") as fh:
        fh.write(text + "\n")
    print(text)
    return 0


if __name__ == "__main__":
    sys.exit(main())
