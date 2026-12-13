"""Звуки коридоров замка Lvl3 (синтез + щелчки дробовика из проекта): в Assets/Game/Assets/Sounds/Castle/

  python tools/audio/castle_sfx.py

  - lever_pull.wav -- рычаг: трещотка храповика и тяжёлый лязг внизу (0.6 с);
  - gate_chain.wav -- решётка едет вверх: цепь звякает звеньями по барабану, ровный гул (1 с, по кругу).
"""
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
import ak47_sfx as ak  # noqa: E402  (общие lowpass / click / load / save)

OUT = Path(__file__).resolve().parents[2] / "Assets/Game/Assets/Sounds/Castle"
RATE = ak.RATE
rng = np.random.default_rng(12)


def save(name, x, peak=0.85):
    ak.OUT = OUT
    ak.save(name, x, peak)


def lever():
    clack = ak.load("Shotgun/shotgun_shell_insert.wav")
    buf = np.zeros(int(RATE * 0.6))
    for i in range(5):                                       # храповик
        ak.put(buf, 0.02 + i * 0.045, ak.click(0.03, 1500 + i * 120, 0.008, 0.5))
    ak.put(buf, 0.26, ak.resample(ak.trim(clack, 0.28, 0.14), 0.6) * 1.2)   # упёрся вниз
    ak.put(buf, 0.27, ak.click(0.2, 120, 0.08, 0.8))
    save("lever_pull.wav", buf)


def chain():
    n = int(RATE * 1.0)
    t = np.arange(n) / RATE
    hum = ak.lowpass(rng.standard_normal(n), 0.02) * 3 + np.sin(2 * np.pi * 55 * t) * 0.15
    buf = hum * 0.4
    for i in range(14):                                      # звенья: равномерно -- петля без шва
        at = i / 14
        s = ak.click(0.05, rng.uniform(1800, 3200), 0.01, rng.uniform(0.4, 0.7))
        a = int(at * n)
        m = min(len(s), n - a)
        buf[a:a + m] += s[:m]
        buf[:len(s) - m] += s[m:]
    save("gate_chain.wav", buf, 0.6)


if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    lever()
    chain()
    print("saved to", OUT)
