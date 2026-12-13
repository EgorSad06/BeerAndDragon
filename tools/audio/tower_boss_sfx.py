"""Звуки боя с Вендиго на крыше башни (Lvl3_Tower) -> Assets/Game/Assets/Sounds/TowerBoss:
  wendigo_roar.wav   -- рёв Вендиго: низкий хрип с «гласными» и визгом поверх;
  fireball_cast.wav  -- огненный шар: вдох пламени и гул;
  ice_cast.wav       -- ледяные осколки: хрустальный звон и треск;
  ice_shatter.wav    -- осколок разбился: звонкие стёклышки;
  rotor_loop.wav     -- винт вертолёта: тяжёлые хлопки лопастей + свист турбины (по кругу, 2 с);
  rocket_launch.wav  -- пуск ракеты с вертолёта: хлопок и шипение;
  time_stop.wav      -- время остановилось: обратный «вдох» и глухой удар;
  sword_hit.wav      -- меч по броне вертолёта: лязг;
  javelin_launch.wav -- пуск Джавелина: мягкий хлопок, пауза, рёв двигателя.
Запуск: python tools/audio/tower_boss_sfx.py
"""
import wave
from pathlib import Path

import numpy as np

OUT = Path(__file__).resolve().parents[2] / "Assets/Game/Assets/Sounds/TowerBoss"
RATE = 44100
rng = np.random.default_rng(666)


def save(name, x, peak=0.9):
    OUT.mkdir(parents=True, exist_ok=True)
    x = x / (np.max(np.abs(x)) + 1e-9) * peak
    with wave.open(str(OUT / name), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(RATE)
        w.writeframes((x * 32767).astype(np.int16).tobytes())


def t_of(sec):
    return np.arange(int(RATE * sec)) / RATE


def env(n, attack, decay):
    t = np.arange(n) / RATE
    return np.minimum(1.0, t / max(attack, 1e-4)) * np.exp(-t / decay)


def lowpass(x, cutoff):
    """Срез по частоте через БПФ (мягкий край)."""
    f = np.fft.rfftfreq(len(x), 1 / RATE)
    k = 1 / (1 + (f / cutoff) ** 4)
    return np.fft.irfft(np.fft.rfft(x) * k, len(x))


def bandpass(x, lo, hi):
    f = np.fft.rfftfreq(len(x), 1 / RATE)
    k = (1 / (1 + (lo / np.maximum(f, 1)) ** 4)) * (1 / (1 + (f / hi) ** 4))
    return np.fft.irfft(np.fft.rfft(x) * k, len(x))


def noise(n):
    return rng.standard_normal(n)


def sweep(t, f0, f1):
    f = f0 + (f1 - f0) * t / t[-1]
    return np.sin(2 * np.pi * np.cumsum(f) / RATE)


def roar():
    t = t_of(2.4)
    n = len(t)
    f0 = 70 + 25 * np.sin(2 * np.pi * 0.7 * t) + 18 * np.sin(2 * np.pi * 7.5 * t)
    buzz = np.sign(np.sin(2 * np.pi * np.cumsum(f0) / RATE)) * 0.6
    growl = sum(bandpass(buzz + noise(n) * 0.4, c * 0.8, c * 1.25) * g for c, g in ((420, 1.0), (900, 0.7), (2300, 0.35)))
    shriek = bandpass(noise(n), 2500, 5200) * np.clip((t - 0.5) / 0.4, 0, 1) * np.exp(-np.maximum(t - 1.2, 0) / 0.5) * 0.8
    shape = np.minimum(1, t / 0.15) * np.exp(-np.maximum(t - 1.5, 0) / 0.35)
    return (growl + shriek) * shape


def fireball():
    t = t_of(1.4)
    n = len(t)
    whoosh = bandpass(noise(n), 200, 2500) * np.minimum(1, t / 0.25) * np.exp(-t / 0.6)
    rumble = lowpass(noise(n), 160) * 6 * env(n, 0.05, 0.5)
    crackle = (rng.random(n) > 0.997) * noise(n) * 2 * np.exp(-t / 0.8)
    return whoosh + rumble + crackle


def ice():
    t = t_of(1.3)
    n = len(t)
    x = np.zeros(n)
    for f in (1850, 2470, 3120, 3960, 5230):
        x += np.sin(2 * np.pi * f * t + rng.random() * 6) * np.exp(-t / (0.25 + rng.random() * 0.4)) * 0.3
    crack = bandpass(noise(n), 1500, 9000) * env(n, 0.001, 0.05)
    shimmer = bandpass(noise(n), 4000, 12000) * 0.25 * np.exp(-t / 0.5)
    return x + crack * 1.5 + shimmer


def shatter():
    t = t_of(0.9)
    n = len(t)
    x = bandpass(noise(n), 2000, 11000) * env(n, 0.001, 0.08) * 1.5
    for _ in range(14):
        at = int(rng.random() * 0.35 * RATE)
        f = 2500 + rng.random() * 5000
        m = n - at
        x[at:] += np.sin(2 * np.pi * f * np.arange(m) / RATE) * np.exp(-np.arange(m) / RATE / 0.06) * 0.4
    return x


def rotor():
    sec = 2.0
    t = t_of(sec)
    n = len(t)
    rate = 5.0                                              # хлопков в секунду: целое число на 2 с -- петля без шва
    phase = (t * rate) % 1.0
    slap = np.exp(-phase / 0.06) * (1 + 0.15 * np.sin(2 * np.pi * 0.5 * t))
    body = lowpass(noise(n), 300) * 8 * slap + np.sin(2 * np.pi * 42 * t) * slap * 0.6
    whine = np.sin(2 * np.pi * 1850 * t) * 0.05 + bandpass(noise(n), 2500, 6000) * 0.08
    return body + whine


def rocket():
    t = t_of(1.6)
    n = len(t)
    pop = lowpass(noise(n), 900) * env(n, 0.001, 0.04) * 4
    hiss = bandpass(noise(n), 600, 7000) * np.minimum(1, t / 0.05) * np.exp(-t / 0.9)
    return pop + hiss


def time_stop():
    t = t_of(1.4)
    n = len(t)
    rev = bandpass(noise(n), 300, 6000) * (t / t[-1]) ** 3 * (t < 0.9)
    thud = np.sin(2 * np.pi * np.cumsum(55 + 40 * np.exp(-(t - 0.9).clip(0) / 0.05)) / RATE) * (t >= 0.9) * np.exp(-(t - 0.9).clip(0) / 0.3) * 1.4
    bell = np.sin(2 * np.pi * 880 * t) * (t >= 0.9) * np.exp(-(t - 0.9).clip(0) / 0.5) * 0.25
    return rev + thud + bell


def sword_hit():
    t = t_of(1.0)
    n = len(t)
    x = bandpass(noise(n), 1000, 9000) * env(n, 0.001, 0.03) * 2
    for f, d in ((523, 0.35), (1290, 0.25), (2210, 0.18), (3570, 0.12)):
        x += np.sin(2 * np.pi * f * t) * np.exp(-t / d) * 0.5
    return x + lowpass(noise(n), 200) * 4 * env(n, 0.001, 0.08)


def javelin():
    t = t_of(2.6)
    n = len(t)
    pop = lowpass(noise(n), 700) * env(n, 0.001, 0.05) * 5
    ign = t > 0.45
    roar_ = (bandpass(noise(n), 150, 5000) + lowpass(noise(n), 120) * 4) * ign * np.minimum(1, (t - 0.45).clip(0) / 0.08) * np.exp(-(t - 0.45).clip(0) / 1.3)
    return pop + roar_ * 1.2


if __name__ == "__main__":
    save("wendigo_roar.wav", roar())
    save("fireball_cast.wav", fireball())
    save("ice_cast.wav", ice(), 0.8)
    save("ice_shatter.wav", shatter(), 0.8)
    save("rotor_loop.wav", rotor(), 0.85)
    save("rocket_launch.wav", rocket())
    save("time_stop.wav", time_stop())
    save("sword_hit.wav", sword_hit())
    save("javelin_launch.wav", javelin())
    print("ok", sorted(p.name for p in OUT.glob("*.wav")))
