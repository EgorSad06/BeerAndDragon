#!/usr/bin/env python3
"""Серии замеров по протоколу корректного измерения (МДК.01.04 ПЗ-4, docs/pz04/protocol.md, раздел 2).

  python tools/pz04/series.py <эксперимент> --exe <путь к BeerAndDragon.exe> [--rounds 5] [--warmup 2] [--out каталог]

Эксперименты: cpu, io-cold, io-warm, race-cost, race-freq, decal-base, decal-alt.
Каждый запуск игры -- один вариант: -probeWarmup W прогревочных замеров (в отчёт не идут) и один замер в CSV.
Варианты запускаются поочерёдно по кругам (круг 1: все варианты, круг 2: все варианты...), чтобы дрейф условий
не приписывался одному варианту. Исходные строки -- <out>/raw.csv, обработка (минимум, медиана, максимум,
относительный размах; для cpu -- ускорение S, эффективность E и оценка доли последовательной части f по медианам)
-- <out>/summary.csv и вывод в консоль.
"""
import argparse
import csv
import datetime
import os
import statistics
import subprocess
import sys
import tempfile

if hasattr(sys.stdout, "reconfigure"):
    sys.stdout.reconfigure(encoding="utf-8")

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
IOSET = os.environ.get("BD_IOSET", r"C:\Users\Huawei\bd-runs\ioset")
CFG = os.path.join(ROOT, "tools", "pz04", "configs")


def cpu_variants(shots):
    v = [("seq", ["-cpuProbe", str(shots), "-threads", "0"])]
    for p in (1, 2, 4, 8, 12):
        v.append((f"p{p}", ["-cpuProbe", str(shots), "-threads", str(p)]))
    v.append(("p12x48", ["-cpuProbe", str(shots), "-threads", "12", "-parts", "48"]))
    return v


def io_variants(cache):
    return [(f"{cache}-k{k}", ["-ioProbe", IOSET, "-ioCache", cache, "-ioConcurrency", str(k)]) for k in (1, 2, 4, 8, 16, 32, 64)]


def race_cost_variants(shots):
    return [(v, ["-raceProbe", str(shots), "-threads", "4", "-raceVariant", v]) for v in ("local", "interlocked", "lock")]


def decal_variants(pools, limits, n):
    out = []
    for pool in pools:
        for limit in limits:
            out.append((f"{pool}-{limit}", ["-config", os.path.join(CFG, f"decal-{pool}-{limit}.json"), "-decalProbe", str(n)]))
    return out


EXPERIMENTS = {
    "cpu": (lambda: cpu_variants(400000), "timeMs"),
    "io-cold": (lambda: io_variants("cold"), "timeMs"),
    "io-warm": (lambda: io_variants("warm"), "timeMs"),
    "race-cost": (lambda: race_cost_variants(100000), "timeMs"),
    "decal-base": (lambda: decal_variants(["bounded"], [60, 250, 1000], 20000), "timeMs"),
    "decal-alt": (lambda: decal_variants(["bounded", "linked"], [60, 250, 1000], 20000), "timeMs"),
}


def run_once(exe, args, warmup, workdir, tag):
    out_csv = os.path.join(workdir, tag + ".csv")
    log = os.path.join(workdir, tag + ".log")
    cmd = [exe, "-batchmode", "-nographics", "-logFile", log] + args + \
          ["-probeWarmup", str(warmup), "-probeRepeat", "1", "-probeOut", out_csv, "-probeQuit"]
    code = subprocess.call(cmd, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, timeout=900)
    if code != 0 or not os.path.exists(out_csv):
        raise SystemExit(f"запуск {tag} завершился с кодом {code}; журнал {log}")
    with open(out_csv, encoding="utf-8") as fh:
        rows = list(csv.DictReader(fh))
    return rows[0], cmd


def stats(values):
    med = statistics.median(values)
    return min(values), med, max(values), (max(values) - min(values)) / med if med else 0.0


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("experiment", choices=sorted(EXPERIMENTS))
    ap.add_argument("--exe", required=True)
    ap.add_argument("--rounds", type=int, default=5)
    ap.add_argument("--warmup", type=int, default=2)
    ap.add_argument("--out", default=None)
    a = ap.parse_args()
    variants_fn, metric = EXPERIMENTS[a.experiment]
    variants = variants_fn()
    out = a.out or os.path.join(ROOT, "docs", "pz04", "data", a.experiment)
    os.makedirs(out, exist_ok=True)
    work = tempfile.mkdtemp(prefix="bd-series-")
    started = datetime.datetime.now().strftime("%Y-%m-%d %H:%M")
    print(f"Серия {a.experiment}: {len(variants)} вариантов x {a.rounds} кругов, прогрев {a.warmup}, начало {started}")
    print(f"Исполняемый файл: {a.exe}")
    raw, sample_cmd, values = [], {}, {name: [] for name, _ in variants}
    for r in range(1, a.rounds + 1):
        for name, args in variants:
            row, cmd = run_once(a.exe, args, a.warmup, work, f"{name}-r{r}")
            sample_cmd.setdefault(name, cmd)
            row = {"variant": name, "round": r, **row}
            raw.append(row)
            values[name].append(float(row[metric]))
            print(f"  круг {r} {name:14} {metric}={float(row[metric]):10.3f}" +
                  (f"  checksum={row['checksum']}" if "checksum" in row else "") +
                  (f"  invariant={row['invariant']}" if "invariant" in row else ""), flush=True)

    keys = list(raw[0].keys())
    with open(os.path.join(out, "raw.csv"), "w", encoding="utf-8", newline="") as fh:
        w = csv.DictWriter(fh, fieldnames=keys, lineterminator="\n")
        w.writeheader()
        w.writerows(raw)

    summary = []
    base = statistics.median(values[variants[0][0]])
    print(f"\n{'вариант':14} {'мин':>10} {'медиана':>10} {'макс':>10} {'размах':>7}" + ("     S      E      f" if a.experiment == "cpu" else ""))
    for name, _ in variants:
        mn, med, mx, rr = stats(values[name])
        row = {"variant": name, "n": len(values[name]), "min": f"{mn:.3f}", "median": f"{med:.3f}", "max": f"{mx:.3f}", "range": f"{rr:.3f}"}
        line = f"{name:14} {mn:10.3f} {med:10.3f} {mx:10.3f} {rr * 100:6.1f}%"
        if a.experiment == "cpu" and name != "seq":
            p = int(name[1:].split("x")[0])
            s = base / med
            e = s / p
            f = (1 / s - 1 / p) / (1 - 1 / p) if p > 1 else float("nan")
            row.update({"p": p, "S": f"{s:.3f}", "E": f"{e:.3f}", "f": "" if p == 1 else f"{f:.3f}"})
            line += f"  {s:5.2f}  {e * 100:4.0f}%  " + ("  -  " if p == 1 else f"{f:5.3f}")
        if a.experiment.startswith("io"):
            mib = [float(x["mibPerSec"]) for x in raw if x["variant"] == name]
            row["mibps_median"] = f"{statistics.median(mib):.1f}"
            line += f"  {statistics.median(mib):7.1f} МиБ/с"
        summary.append(row)
        print(line)
    fields = []
    for r in summary:
        for k in r:
            if k not in fields:
                fields.append(k)
    with open(os.path.join(out, "summary.csv"), "w", encoding="utf-8", newline="") as fh:
        w = csv.DictWriter(fh, fieldnames=fields, lineterminator="\n")
        w.writeheader()
        w.writerows(summary)
    with open(os.path.join(out, "commands.txt"), "w", encoding="utf-8") as fh:
        fh.write(f"Серия {a.experiment}, начало {started}, кругов {a.rounds}, прогрев {a.warmup}\n")
        for name, cmd in sample_cmd.items():
            fh.write(name + ": " + " ".join(cmd) + "\n")
    print(f"\nИсходные значения: {out}\\raw.csv; обработка: {out}\\summary.csv")
    return 0


if __name__ == "__main__":
    sys.exit(main())
