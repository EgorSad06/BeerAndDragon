#!/usr/bin/env python3
"""Статический анализ участка «Оружие и попадания» анализаторами Roslyn (МДК.03.02 ПЗ-3).

  python tools/mdk0302/analyze.py            -- быстрый контур: файлы участка без Unity (как задание CI)
  python tools/mdk0302/analyze.py --unity    -- расширенный контур: весь рантайм-код игры с DLL Unity
                                                (нужны Unity 6000.3.0f1 и Library/ScriptAssemblies проекта)
  python tools/mdk0302/analyze.py --unity --script-assemblies <путь к Library/ScriptAssemblies>

Печатает строку запуска, версию .NET SDK, набор правил и находки (путь относительно репозитория, правило,
уровень). Код завершения 1, если есть находки уровня error (блокирующие правила WarningsAsErrors), иначе 0.
Отчёт SARIF -- build/mdk0302/analysis*.sarif.
"""
import argparse
import os
import re
import subprocess
import sys

if hasattr(sys.stdout, "reconfigure"):
    sys.stdout.reconfigure(encoding="utf-8")

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
LINE = re.compile(r"^(?P<file>.+?)\((?P<line>\d+),(?P<col>\d+)\): (?P<level>warning|error) (?P<rule>[A-Z]+\d+): (?P<msg>.*?)(?: \(https?://[^)]*\))?(?: \[[^\]]*\])?$")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--unity", action="store_true", help="расширенный контур (весь рантайм-код, DLL Unity)")
    ap.add_argument("--script-assemblies", help="Library/ScriptAssemblies проекта, открытого в Unity")
    ap.add_argument("--filter", help="показывать находки только в путях, содержащих эту строку (например GunScript)")
    args = ap.parse_args()

    proj = os.path.join("tools", "mdk0302", "analysis", "ZoneAnalysisUnity.csproj" if args.unity else "ZoneAnalysis.csproj")
    cmd = ["dotnet", "build", proj, "-nologo", "-t:Rebuild", "-clp:NoSummary"]
    if args.script_assemblies:
        cmd.append(f"-p:ScriptAssemblies={args.script_assemblies}")
    os.makedirs(os.path.join(ROOT, "build", "mdk0302"), exist_ok=True)
    sdk = subprocess.run(["dotnet", "--version"], capture_output=True, text=True).stdout.strip()
    commit = subprocess.run(["git", "log", "-1", "--format=%h"], cwd=ROOT, capture_output=True, text=True).stdout.strip()
    dirty = subprocess.run(["git", "status", "--porcelain", "--untracked-files=no"], cwd=ROOT, capture_output=True, text=True).stdout.strip()
    print("> " + " ".join(cmd))
    print(f".NET SDK {sdk} (анализаторы Microsoft.CodeAnalysis.NetAnalyzers из SDK), AnalysisLevel=latest-all, "
          f"правила: tools/mdk0302/analysis/zone.globalconfig; версия {commit}{' +изменения' if dirty else ''}")
    out = subprocess.run(cmd, cwd=ROOT, capture_output=True, text=True, encoding="utf-8", errors="replace")

    found, seen, other = [], set(), []
    for raw in out.stdout.splitlines():
        m = LINE.match(raw.strip())
        if not m:
            if " error " in raw and "CA" not in raw:
                other.append(raw.strip())
            continue
        path = os.path.relpath(m["file"], ROOT).replace("\\", "/")
        key = (path, m["line"], m["col"], m["rule"], m["msg"])
        if key in seen:
            continue
        seen.add(key)
        if args.filter and args.filter not in path:
            continue
        found.append((m["level"], m["rule"], path, int(m["line"]), m["msg"]))

    found.sort(key=lambda f: (f[0] != "error", f[2], f[3]))
    for level, rule, path, line, msg in found:
        print(f"{level.upper():7} {rule:7} {path}:{line}  {msg[:150]}")
    errors = sum(1 for f in found if f[0] == "error")
    for o in other[:10]:
        print("BUILD  " + o[:200])
    rules = {}
    for f in found:
        rules[f[1]] = rules.get(f[1], 0) + 1
    print(f"Итог: находок {len(found)} (блокирующих {errors}, предупреждений {len(found) - errors}); по правилам: "
          + ", ".join(f"{r} {n}" for r, n in sorted(rules.items(), key=lambda x: -x[1])))
    if other:
        print("Сборка не выполнена: ошибки компиляции (см. BUILD)")
        return 2
    return 1 if errors else 0


if __name__ == "__main__":
    sys.exit(main())
