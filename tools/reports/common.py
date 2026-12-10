"""Общие функции сборки отчётов: рисунок из текстового вывода команды, чтение CSV серий."""
import csv
import os
import subprocess

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
PS1 = os.path.join(ROOT, "tools", "reports", "term2png.ps1")
TITLE = "Windows PowerShell — C:\\Users\\Huawei\\BeerAndDragon"


def shot(text_or_file, out_png, title=TITLE, highlight="", good="", max_cols=140):
    """Снимок окна терминала с текстом (файл или строка) -> PNG. Возвращает путь."""
    os.makedirs(os.path.dirname(out_png), exist_ok=True)
    src = text_or_file
    if "\n" in str(text_or_file) or not os.path.exists(str(text_or_file)):
        src = out_png + ".txt"
        with open(src, "w", encoding="utf-8") as fh:
            fh.write(text_or_file)
    os.makedirs(os.path.dirname(out_png), exist_ok=True)
    cmd = ["powershell", "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", PS1, "-In", src, "-Out", out_png,
           "-Title", title, "-MaxCols", str(max_cols)]
    if highlight:
        cmd += ["-Highlight", highlight]
    if good:
        cmd += ["-Good", good]
    subprocess.run(cmd, check=True, capture_output=True)
    if src != text_or_file:
        os.remove(src)
    return out_png


def read(path):
    with open(os.path.join(ROOT, path), encoding="utf-8") as fh:
        return fh.read()


def rows(path):
    with open(os.path.join(ROOT, path), encoding="utf-8") as fh:
        return list(csv.DictReader(fh))


def ru(x, digits=1):
    """Число с запятой (оформление текста отчёта)."""
    return f"{float(x):.{digits}f}".replace(".", ",")
