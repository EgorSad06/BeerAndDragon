#!/usr/bin/env python3
"""Быстрый контур конвейера (задание «Repo checks + lint + secrets» из .github/workflows/_checks.yml) локально:
те же команды в том же порядке, кроме gitleaks (скачивается в CI) -- для проверки сдаваемой версии до push.

  python tools/mdk0302/ci_fast_local.py

Печатает каждую команду, её итог и код; код завершения -- 1, если хотя бы один шаг неуспешен.
"""
import os
import subprocess
import sys

if hasattr(sys.stdout, "reconfigure"):
    sys.stdout.reconfigure(encoding="utf-8")

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
STEPS = [
    ("Структура репозитория", [sys.executable, "-X", "utf8", "ci/check_repo.py"]),
    ("Статический анализ C# (lint)", [sys.executable, "-X", "utf8", "ci/lint_cs.py"]),
    ("Статический анализ участка (Roslyn, К2)", [sys.executable, "-X", "utf8", "tools/mdk0302/analyze.py"]),
    ("Засеянные дефекты актуальны", [sys.executable, "-X", "utf8", "ci/apply_mutation.py", "--check-all"]),
    ("Модульная карта соответствует коду", [sys.executable, "-X", "utf8", "ci/check_module_map.py"]),
    ("Документация модуля ObjectPool", ["dotnet", "build", "tools/pz02/PoolDoc", "-nologo", "-v:q"]),
]


def main():
    commit = subprocess.run(["git", "log", "-1", "--format=%h %s"], cwd=ROOT, capture_output=True, text=True, encoding="utf-8").stdout.strip()
    print(f"Версия: {commit} (+ незакоммиченные изменения)" )
    failed = 0
    env = dict(os.environ, PYTHONIOENCODING="utf-8")
    for name, cmd in STEPS:
        r = subprocess.run(cmd, cwd=ROOT, capture_output=True, text=True, encoding="utf-8", errors="replace", env=env)
        out = [l for l in (r.stdout + r.stderr).splitlines() if l.strip()]
        tail = out[-1] if out else ""
        status = "OK  " if r.returncode == 0 else "FAIL"
        if r.returncode:
            failed += 1
        print(f"{status} {name}: > {' '.join(c if c != sys.executable else 'python' for c in cmd)}")
        print(f"     {tail[:150]}  (код {r.returncode})")
    print(f"Итог: шагов {len(STEPS)}, неуспешных {failed}")
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
