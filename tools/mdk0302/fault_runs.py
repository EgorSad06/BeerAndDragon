#!/usr/bin/env python3
"""Внесение отказов в собранную игру: отчёт серии -probeOut (МДК.03.02 ПЗ-4, Р2).

  python tools/mdk0302/fault_runs.py --exe <BeerAndDragon.exe> [--only О4,О5,О6]

Ожидаемые реакции выведены ДО запуска из требования FR-DIAG-05 (docs/requirements.md, спецификация 1.2) и печатаются
перед каждым прогоном. Отказы вносятся только в учебном каталоге %TEMP%\\bd-faults-<номер> (изолированная среда):
  О4 -- каталог отчёта не существует (недоступность ресурса);
  О5 -- прежний отчёт защищён от записи атрибутом «только чтение» (запрещённая операция при публикации);
  О6 -- серия прерывается по -probeTimeLimit (прерывание операции).
Наблюдается: код завершения, строки [ERROR]/[WARN] журнала, содержимое каталога (временные файлы), прежний файл отчёта.
Статус PASS -- наблюдение совпало с ожиданием, иначе FAIL (кандидат в дефект).
"""
import argparse
import os
import stat
import subprocess
import sys
import tempfile

if hasattr(sys.stdout, "reconfigure"):
    sys.stdout.reconfigure(encoding="utf-8")

OLD = "rep,old\n0,1\n"


def run(exe, out_dir, extra, log):
    cmd = [exe, "-batchmode", "-nographics", "-logFile", log, "-decalProbe", "200000", "-probeRepeat", "12"] + extra + ["-probeQuit"]
    code = subprocess.call(cmd, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, timeout=300)
    with open(log, encoding="utf-8", errors="replace") as fh:
        lines = [l.strip() for l in fh if l.startswith("[ERROR]") or l.startswith("[WARN][Probe]") or "Завершение: код" in l]
    return code, lines, cmd


def listing(d):
    return sorted(os.listdir(d)) if os.path.isdir(d) else ["(каталога нет)"]


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--exe", required=True)
    ap.add_argument("--only", default="О4,О5,О6")
    a = ap.parse_args()
    base = tempfile.mkdtemp(prefix="bd-faults-")
    results = []

    if "О4" in a.only:
        d = os.path.join(base, "o4")
        os.makedirs(d)
        target = os.path.join(d, "missing", "series.csv")
        print("\n=== О4. Каталог отчёта не существует")
        print("Ожидание (FR-DIAG-05): [ERROR][Probe] с причиной «нет каталога», серия не выполняется, код 3, файлы не созданы")
        code, lines, cmd = run(a.exe, d, ["-probeOut", target], os.path.join(d, "game.log"))
        print("> " + " ".join(cmd[1:]))
        print("\n".join(lines))
        files = [f for f in listing(d) if f != "game.log"]
        print(f"код {code}; каталог: {files}")
        ok = code == 3 and any("нет каталога" in l for l in lines) and not files
        results.append(("О4", ok))

    if "О5" in a.only:
        d = os.path.join(base, "o5")
        os.makedirs(d)
        target = os.path.join(d, "series.csv")
        with open(target, "w", encoding="utf-8", newline="\n") as fh:
            fh.write(OLD)
        os.chmod(target, stat.S_IREAD)
        print("\n=== О5. Прежний отчёт только для чтения (публикация запрещена)")
        print("Ожидание (FR-DIAG-05): серия выполняется, публикация отвергается: [ERROR][Probe] «не удалось опубликовать», код 3; "
              "прежний отчёт не изменён, временный файл удалён")
        code, lines, cmd = run(a.exe, d, ["-probeOut", target], os.path.join(d, "game.log"))
        print("> " + " ".join(cmd[1:]))
        print("\n".join(lines))
        with open(target, encoding="utf-8") as fh:
            same = fh.read() == OLD
        files = listing(d)
        print(f"код {code}; каталог: {files}; прежний отчёт {'не изменён' if same else 'ИЗМЕНЁН'}")
        ok = code == 3 and same and not any(f.endswith(".tmp") for f in files) and any("опубликовать" in l for l in lines)
        os.chmod(target, stat.S_IREAD | stat.S_IWRITE)
        results.append(("О5", ok))

    if "О6" in a.only:
        d = os.path.join(base, "o6")
        os.makedirs(d)
        target = os.path.join(d, "series.csv")
        print("\n=== О6. Прерывание серии: предел времени 0,5 с при серии ≈ 15 с")
        print("Ожидание (FR-DIAG-05): [WARN][Probe] «серия прервана», отчёт не опубликован, временный файл удалён, код 4")
        code, lines, cmd = run(a.exe, d, ["-probeOut", target, "-probeTimeLimit", "0.5",
                                          "-config", os.path.join(os.path.dirname(__file__), "..", "pz04", "configs", "decal-bounded-1000.json")],
                               os.path.join(d, "game.log"))
        print("> " + " ".join(cmd[1:]))
        print("\n".join(lines))
        files = [f for f in listing(d) if f != "game.log"]
        print(f"код {code}; каталог: {files}")
        ok = code == 4 and not files
        results.append(("О6", ok))

    print("\nИтог: " + ", ".join(f"{k} {'PASS' if v else 'FAIL'}" for k, v in results) + f"; учебный каталог {base}")
    return 0 if all(v for _, v in results) else 1


if __name__ == "__main__":
    sys.exit(main())
