"""Звуки удара с неба для PlayerSlam -- синтез из шума и синусов (без чужих записей), только стандартная библиотека.

  python tools/audio/slam_sounds.py Assets/Game/Resources/Sounds/Player/Slam

head_crush.wav -- раздавили череп: щелчок трещины, сочный хруст костей (россыпь щелчков), влажный "чавк"
                  с уходящим вниз тоном и низкий удар
slam_land.wav  -- приземление с неба: тяжёлый низкий удар, треск, осыпающиеся обломки и пыльный шорох
"""
import math
import os
import random
import struct
import sys

SR = 44100
rnd = random.Random(7)


def zeros(sec):
    return [0.0] * int(SR * sec)


def noise(n):
    return [rnd.uniform(-1.0, 1.0) for _ in range(n)]


def biquad(x, kind, freq, q=0.707):
    """Фильтр RBJ: kind -- lp / hp / bp. freq -- число или функция от доли 0..1 (для свипа)."""
    out = [0.0] * len(x)
    x1 = x2 = y1 = y2 = 0.0
    b0 = b1 = b2 = a1 = a2 = 0.0
    n = len(x)
    for i in range(n):
        if i % 32 == 0:
            f = freq(i / n) if callable(freq) else freq
            w = 2 * math.pi * min(f, SR * 0.45) / SR
            cw, sw = math.cos(w), math.sin(w)
            alpha = sw / (2 * q)
            if kind == "lp":
                b0, b1, b2 = (1 - cw) / 2, 1 - cw, (1 - cw) / 2
            elif kind == "hp":
                b0, b1, b2 = (1 + cw) / 2, -(1 + cw), (1 + cw) / 2
            else:
                b0, b1, b2 = alpha, 0.0, -alpha
            a0 = 1 + alpha
            b0, b1, b2, a1, a2 = b0 / a0, b1 / a0, b2 / a0, (-2 * cw) / a0, (1 - alpha) / a0
        y = b0 * x[i] + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2
        x2, x1, y2, y1 = x1, x[i], y1, y
        out[i] = y
    return out


def env(n, attack, decay):
    """Атака attack с, потом экспоненциальное затухание с постоянной decay с."""
    a = max(1, int(SR * attack))
    return [(i / a if i < a else math.exp(-(i - a) / (SR * decay))) for i in range(n)]


def scale(x, e):
    return [a * b for a, b in zip(x, e)]


def norm(x, peak):
    m = max(abs(v) for v in x) or 1.0
    return [v / m * peak for v in x]


def add(out, sig, start, gain=1.0):
    i0 = int(SR * start)
    for i, v in enumerate(sig):
        if i0 + i >= len(out):
            break
        out[i0 + i] += v * gain


def sweep_sine(sec, f0, f1, decay):
    n = int(SR * sec)
    out, phase = [], 0.0
    for i in range(n):
        t = i / n
        f = f0 * (f1 / f0) ** t
        phase += 2 * math.pi * f / SR
        out.append(math.sin(phase) * math.exp(-i / (SR * decay)))
    return out


def click(lo, hi, ms):
    n = max(8, int(SR * ms / 1000))
    c = biquad(noise(n), "bp", math.sqrt(lo * hi), q=1.2)
    return scale(c, env(n, 0.0005, ms / 1000 / 3))


def saturate(x, drive):
    return [math.tanh(v * drive) / math.tanh(drive) for v in x]


def head_crush():
    out = zeros(0.75)
    # трещина: резкий щелчок
    crack = biquad(noise(int(SR * 0.012)), "hp", 2500)
    add(out, norm(scale(crack, env(len(crack), 0.0003, 0.004)), 1.0), 0.0)
    # хруст костей: россыпь коротких щелчков, гуще в начале
    t = 0.004
    while t < 0.32:
        add(out, norm(click(rnd.uniform(1200, 3000), rnd.uniform(3500, 7000), rnd.uniform(2, 7)), rnd.uniform(0.35, 0.9) * (1 - t / 0.4)), t)
        t += rnd.uniform(0.004, 0.022) * (1 + t * 6)
    # влажный "чавк": шум сквозь резонанс, тон уходит вниз, неровная громкость
    n = int(SR * 0.42)
    wet = biquad(noise(n), "bp", lambda u: 1100 * (0.25 ** u), q=3.0)
    wob = [0.6 + 0.4 * math.sin(i / SR * 2 * math.pi * 23 + math.sin(i / SR * 9) * 3) for i in range(n)]
    add(out, norm(scale(scale(wet, env(n, 0.008, 0.12)), wob), 0.75), 0.01)
    # низкий удар
    add(out, norm(sweep_sine(0.3, 120, 45, 0.08), 0.8), 0.0)
    return norm(saturate(out, 1.8), 0.95)


def slam_land():
    out = zeros(1.1)
    # тяжёлый удар: низкий свип и глухой шум
    add(out, norm(sweep_sine(0.6, 95, 32, 0.16), 1.0), 0.0)
    n = int(SR * 0.45)
    thud = biquad(noise(n), "lp", lambda u: 380 * (0.4 ** u))
    add(out, norm(scale(thud, env(n, 0.002, 0.08)), 0.9), 0.0)
    # треск о землю
    n = int(SR * 0.02)
    add(out, norm(scale(biquad(noise(n), "bp", 2200, q=0.8), env(n, 0.0005, 0.006)), 0.6), 0.0)
    # обломки: мелкие щелчки, реже и тише к концу
    t = 0.05
    while t < 0.8:
        add(out, norm(click(rnd.uniform(1500, 3000), rnd.uniform(4000, 8000), rnd.uniform(2, 5)), rnd.uniform(0.1, 0.35) * (1 - t)), t)
        t += rnd.uniform(0.015, 0.06) * (1 + t * 3)
    # пыльный шорох
    n = int(SR * 0.9)
    dust = biquad(noise(n), "lp", 900)
    add(out, norm(scale(dust, env(n, 0.03, 0.25)), 0.25), 0.02)
    return norm(saturate(out, 1.5), 0.95)


def save(path, x):
    pcm = b"".join(struct.pack("<h", int(max(-1.0, min(1.0, v)) * 32767)) for v in x)
    hdr = (b"RIFF" + struct.pack("<I", 36 + len(pcm)) + b"WAVEfmt " +
           struct.pack("<IHHIIHH", 16, 1, 1, SR, SR * 2, 2, 16) + b"data" + struct.pack("<I", len(pcm)))
    with open(path, "wb") as f:
        f.write(hdr + pcm)


def main():
    out_dir = sys.argv[1] if len(sys.argv) > 1 else "."
    os.makedirs(out_dir, exist_ok=True)
    save(os.path.join(out_dir, "head_crush.wav"), head_crush())
    save(os.path.join(out_dir, "slam_land.wav"), slam_land())
    print("ok:", out_dir)


if __name__ == "__main__":
    main()
