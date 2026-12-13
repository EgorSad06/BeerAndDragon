"""Звуки сцены «Мост» (Lvl3_Bridge) -> Assets/Game/Assets/Sounds/Bridge:
  cannon_fire.wav   -- выстрел полевой пушки: удар, низкий гул, эхо по полю;
  shell_blast.wav   -- разрыв снаряда вдалеке (слышно в записи с дрона): треск и раскатистый гул;
  phone_ring.wav    -- звонок старого телефона: звонок молоточком по двум чашкам (~20 Гц) 2 с + 2 с тишины, по кругу;
  phone_pickup.wav  -- снял трубку: щелчок рычага;
  pencil.wav        -- карандаш по бумаге (ввёл цифру);
  war_horn.wav      -- рог армии скелетов: низкий, с биением;
  shell_load.wav    -- снаряд в казённик и затвор;
  mud_slip.wav      -- поскользнулся в грязи: чавк, шлепок, снаряд звякнул о землю;
  casing_clank.wav  -- стреляная гильза упала с неба: звонкий латунный удар, подскок, перекат.
Запуск: python tools/audio/bridge_sfx.py
"""
from pathlib import Path

import numpy as np

import ak47_sfx as a

OUT = Path(__file__).resolve().parents[2] / "Assets/Game/Assets/Sounds/Bridge"
RATE = a.RATE
rng = np.random.default_rng(1993)


def save(name, x, peak=0.9):
    a.OUT = OUT
    a.save(name, x, peak)


def noise(n):
    return rng.standard_normal(n)


def cannon():
    n = int(RATE * 2.2)
    t = np.arange(n) / RATE
    crack = noise(n) * a.env(n, 0.0004, 0.02)
    f = 38 + 60 * np.exp(-t / 0.05)
    boom = np.sin(2 * np.pi * np.cumsum(f) / RATE) * a.env(n, 0.002, 0.35) * 1.6
    rumble = a.lowpass(noise(n), 0.03) * a.env(n, 0.01, 0.6) * 7
    x = crack + boom + rumble
    for d, k in ((0.21, 0.35), (0.47, 0.2), (0.9, 0.1)):         # эхо от леса вокруг поля
        i = int(d * RATE)
        x[i:] += a.lowpass(x[:-i], 0.2) * k
    save("cannon_fire.wav", np.tanh(x * 1.5))


def blast():
    n = int(RATE * 2.6)
    t = np.arange(n) / RATE
    crack = a.lowpass(noise(n), 0.4) * a.env(n, 0.001, 0.05)
    roar = a.lowpass(noise(n), 0.05) * a.env(n, 0.02, 0.5) * 6
    f = 32 + 40 * np.exp(-t / 0.08)
    low = np.sin(2 * np.pi * np.cumsum(f) / RATE) * a.env(n, 0.005, 0.5)
    debris = np.zeros(n)
    for _ in range(26):                                           # камни и кости сыплются
        at = rng.uniform(0.25, 1.9)
        a.put(debris, at, a.click(0.04, rng.uniform(900, 2600), 0.01, rng.uniform(0.1, 0.35)))
    save("shell_blast.wav", np.tanh((crack + roar + low + debris) * 1.4))


def ring():
    n = int(RATE * 4.0)
    t = np.arange(n) / RATE
    on = (t < 2.0).astype(float)
    hammer = (np.sin(2 * np.pi * 20 * t) > 0).astype(float)     # молоточек бьёт в чашки 20 раз в секунду
    hammer = a.lowpass(hammer, 0.02)
    bell = np.zeros(n)
    for f, k in ((1180, 1.0), (1410, 0.8), (2860, 0.35), (3770, 0.2)):
        bell += np.sin(2 * np.pi * f * t) * k
    x = bell * hammer * on
    fade = np.minimum(1, np.minimum(t / 0.01, np.maximum(0, (2.0 - t)) / 0.05))
    save("phone_ring.wav", x * fade, 0.7)


def pickup():
    buf = np.zeros(int(RATE * 0.35))
    a.put(buf, 0.0, a.click(0.06, 1700, 0.012, 0.8))
    a.put(buf, 0.09, a.click(0.08, 520, 0.03, 0.6))
    save("phone_pickup.wav", buf, 0.7)


def pencil():
    n = int(RATE * 0.22)
    t = np.arange(n) / RATE
    hi = noise(n) - a.lowpass(noise(n), 0.5)
    stroke = np.abs(np.sin(2 * np.pi * 9 * t)) ** 0.6
    save("pencil.wav", hi * stroke * a.env(n, 0.01, 0.12), 0.5)


def horn():
    n = int(RATE * 2.8)
    t = np.arange(n) / RATE
    e = np.minimum(1, t / 0.35) * np.minimum(1, np.maximum(0, 2.8 - t) / 0.6)
    x = np.zeros(n)
    for f0, k in ((98, 1.0), (98.9, 0.8), (196.5, 0.5), (294, 0.25), (392.5, 0.12)):
        vib = 1 + 0.004 * np.sin(2 * np.pi * 5.2 * t)
        x += np.sign(np.sin(2 * np.pi * np.cumsum(f0 * vib) / RATE)) * k
    x = a.lowpass(x, 0.08) * e
    save("war_horn.wav", np.tanh(x * 1.2), 0.8)


def load():
    clack = a.load("Shotgun/shotgun_shell_insert.wav")
    buf = np.zeros(int(RATE * 0.9))
    a.put(buf, 0.0, a.scrape(0.18, 900, 500, 0.5))                # снаряд скользит в ствол
    a.put(buf, 0.2, a.resample(a.trim(clack, 0.28, 0.14), 0.6) * 1.2)
    a.put(buf, 0.55, a.resample(a.trim(clack, 0.0, 0.14), 0.7))   # затвор
    save("shell_load.wav", buf, 0.85)


def slip():
    n = int(RATE * 1.1)
    buf = np.zeros(n)
    m = int(RATE * 0.25)
    t = np.arange(m) / RATE
    squelch = a.lowpass(noise(m), 0.08) * np.sin(2 * np.pi * (180 + 500 * t) * t) * a.env(m, 0.01, 0.08) * 4
    a.put(buf, 0.0, squelch)
    k = int(RATE * 0.4)
    thud = a.lowpass(noise(k), 0.03) * a.env(k, 0.003, 0.09) * 9
    a.put(buf, 0.28, thud)
    clank = a.load("Shotgun/shotgun_shell_insert.wav")
    a.put(buf, 0.36, a.resample(a.trim(clank, 0.0, 0.14), 0.45) * 0.9)
    a.put(buf, 0.62, a.resample(a.trim(clank, 0.0, 0.1), 0.5) * 0.4)
    save("mud_slip.wav", np.tanh(buf * 1.3), 0.8)


def casing():
    n = int(RATE * 1.2)
    buf = np.zeros(n)

    def ping(at, gain, dur):
        m = int(RATE * dur)
        t = np.arange(m) / RATE
        tone = sum(np.sin(2 * np.pi * f * t) * w for f, w in ((1180, 1.0), (2630, 0.55), (4310, 0.3), (6020, 0.15)))
        hit = noise(m) * a.env(m, 0.0003, 0.004) * 0.8
        a.put(buf, at, (tone * a.env(m, 0.0005, dur * 0.35) + hit) * gain)
    ping(0.0, 1.0, 0.7)                                      # удар о землю
    ping(0.19, 0.5, 0.45)                                    # подскок
    ping(0.3, 0.28, 0.3)
    k = int(RATE * 0.5)                                      # перекат по камешкам
    roll = a.lowpass(noise(k), 0.25) * (rng.random(k) < 0.004) * 6 * a.env(k, 0.05, 0.25)
    a.put(buf, 0.38, roll)
    save("casing_clank.wav", np.tanh(buf * 1.2), 0.75)


if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    cannon()
    blast()
    ring()
    pickup()
    pencil()
    horn()
    load()
    slip()
    casing()
    print("saved to", OUT)
