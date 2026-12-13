"""Звуки АК-47 (записанных нет -- синтез, шум с фиксированным seed): в Assets/Game/Assets/Sounds/AK47/

  python tools/audio/ak47_sfx.py

  - ak_fire.wav   -- выстрел: резкий хлопок + низкий удар 120->45 Гц + короткое эхо коридора (0.45 с);
  - ak_reload.wav -- перезарядка за 2 с: защёлка, магазин выходит со скрежетом, новый вщёлкнут (0.95), затвор назад-вперёд (1.45..1.6);
                    щелчки -- записи дробовика из проекта (Sounds/Shotgun), сдвинутые по высоте;
  - ak_empty.wav  -- сухой щелчок курка.
"""
import wave
from pathlib import Path

import numpy as np

OUT = Path(__file__).resolve().parents[2] / "Assets/Game/Assets/Sounds/AK47"
SOUNDS = Path(__file__).resolve().parents[2] / "Assets/Game/Assets/Sounds"
RATE = 44100
rng = np.random.default_rng(47)


def lowpass(x, a):
    y = np.zeros_like(x)
    acc = 0.0
    for i, v in enumerate(x):
        acc += a * (v - acc)
        y[i] = acc
    return y


def env(n, attack, decay):
    t = np.arange(n) / RATE
    return np.minimum(1.0, t / max(attack, 1e-4)) * np.exp(-t / decay)


def save(name, x, peak=0.9):
    x = x / (np.max(np.abs(x)) + 1e-9) * peak
    with wave.open(str(OUT / name), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(RATE)
        w.writeframes((x * 32767).astype(np.int16).tobytes())


def fire():
    n = int(RATE * 0.45)
    t = np.arange(n) / RATE
    crack = rng.standard_normal(n) * env(n, 0.0005, 0.012)
    freq = 45 + 75 * np.exp(-t / 0.03)
    boom = np.sin(2 * np.pi * np.cumsum(freq) / RATE) * env(n, 0.001, 0.07)
    tail = lowpass(rng.standard_normal(n), 0.08) * env(n, 0.004, 0.11) * 2.5
    x = crack * 0.9 + boom * 1.1 + tail
    echo = np.zeros(n)
    d = int(RATE * 0.06)
    echo[d:] = x[:-d] * 0.28
    save("ak_fire.wav", np.tanh((x + echo) * 1.6))


def click(n_sec, f, decay, amp=1.0):
    n = int(RATE * n_sec)
    t = np.arange(n) / RATE
    tone = np.sin(2 * np.pi * f * t) * env(n, 0.0003, decay)
    noise = lowpass(rng.standard_normal(n), 0.5) * env(n, 0.0002, decay * 0.6)
    return (tone * 0.6 + noise) * amp


def put(buf, at, s):
    i = int(at * RATE)
    buf[i:i + len(s)] += s[: max(0, len(buf) - i)]


def load(rel):
    """Записанный звук из проекта (моно, 16 бит) -> float, частота RATE."""
    with wave.open(str(SOUNDS / rel), "rb") as w:
        x = np.frombuffer(w.readframes(w.getnframes()), dtype=np.int16).astype(np.float64) / 32768.0
        if w.getnchannels() == 2:
            x = x.reshape(-1, 2).mean(axis=1)
        rate = w.getframerate()
    return resample(x, rate / RATE)


def resample(x, k):
    """Растянуть / сжать: k > 1 -- выше и короче (как ускоренная плёнка)."""
    n = max(1, int(len(x) / k))
    return np.interp(np.arange(n) * k, np.arange(len(x)), x)


def trim(x, start, length):
    a = int(start * RATE)
    y = x[a:a + int(length * RATE)].copy()
    fade = min(len(y), int(0.004 * RATE))
    y[-fade:] *= np.linspace(1, 0, fade)
    return y


def scrape(sec, f0, f1, amp):
    """Металл по металлу: шум через узкую полосу, частота едет f0 -> f1."""
    n = int(RATE * sec)
    t = np.arange(n) / RATE
    noise = rng.standard_normal(n)
    hi = noise - lowpass(noise, 0.35)
    freq = np.linspace(f0, f1, n)
    ring = np.sin(2 * np.pi * np.cumsum(freq) / RATE)
    e = np.sin(np.pi * np.clip(t / sec, 0, 1)) ** 0.7
    return (hi * 0.5 + ring * 0.25 * hi) * e * amp


def metal(sec, freqs, decay, amp=1.0):
    """Удар по стальной детали: несколько негармоничных тонов, затухающих с разной скоростью, плюс щелчок шума."""
    n = int(RATE * sec)
    t = np.arange(n) / RATE
    x = np.zeros(n)
    for k, f in enumerate(freqs):
        x += np.sin(2 * np.pi * f * t + k) * np.exp(-t / (decay / (1 + 0.6 * k))) / (1 + 0.5 * k)
    hit = (rng.standard_normal(n) - lowpass(rng.standard_normal(n), 0.2)) * env(n, 0.0001, 0.004)
    return (x * env(n, 0.0004, decay * 3) * 0.7 + hit) * amp


def thump(sec, f, decay, amp=1.0):
    """Глухой низ: магазин входит в приёмник, затвор доходит до упора."""
    n = int(RATE * sec)
    t = np.arange(n) / RATE
    freq = f * (1 + 0.6 * np.exp(-t / 0.01))
    return np.sin(2 * np.pi * np.cumsum(freq) / RATE) * env(n, 0.0008, decay) * amp


def reload():
    """Короткая перезарядка АК (0.85 с), без растянутых пауз: щёлк -- магазин вон -- новый «клац» в приёмник --
    затвор «чк-чак». Всё синтезировано: стальные удары (metal) + глухой низ (thump) + короткий скрежет."""
    buf = np.zeros(int(RATE * 0.85))
    put(buf, 0.00, metal(0.08, [3300, 4900, 6900], 0.012, 0.45))     # защёлка магазина
    put(buf, 0.03, scrape(0.07, 2600, 1700, 0.22))                    # магазин выходит
    put(buf, 0.27, scrape(0.05, 1100, 1700, 0.2))                     # новый -- зацепом вперёд
    put(buf, 0.31, thump(0.12, 150, 0.03, 0.9))                       # «клац» в приёмник
    put(buf, 0.31, metal(0.2, [1450, 2280, 3170, 4420], 0.035, 0.9))
    put(buf, 0.35, metal(0.06, [5200, 7300], 0.008, 0.35))            # защёлка встала
    put(buf, 0.55, metal(0.08, [2100, 3400], 0.015, 0.5))             # рукоять затвора назад
    put(buf, 0.56, scrape(0.06, 3000, 2200, 0.3))
    put(buf, 0.65, thump(0.14, 110, 0.04, 1.0))                       # вперёд -- «чак»
    put(buf, 0.65, metal(0.2, [880, 1320, 2650, 4100], 0.045, 1.1))
    save("ak_reload.wav", np.tanh(buf * 1.3), 0.85)


def empty():
    save("ak_empty.wav", click(0.1, 2600, 0.01, 1.0), 0.7)


if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    fire()
    reload()
    empty()
    print("saved to", OUT)
