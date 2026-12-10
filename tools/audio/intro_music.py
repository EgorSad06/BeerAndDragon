"""Музыка вступительной кат-сцены (IntroCutscene) -- синтез из осцилляторов и шума, свои звуки, только стандартная библиотека.

  python tools/audio/intro_music.py Assets/Game/Resources/Sounds/Music

Кат-сцена ждёт пробела на каждом слайде, поэтому музыка -- куски: у каждого слайда бесшовная петля (играет, пока
игрок читает), а на нажатии -- удар (sting) поверх. Ре минор, все куски одного уровня громкости.
  intro_1_loop  -- «Queen Teto ruled...»     величие: хор Dm / Bb, валторна                        (6 с)
  intro_2_loop  -- «But an evil spirit...»   тайко, тремоло басов, диссонантный хор, низкая медь  (5 с)
  intro_3_loop  -- «...turned her into a pear!» хаос: остинато, тайко, медь                       (6.5 с)
  intro_4_loop  -- «And this is you, drunk...» сверчки и расстроенная пьяная лютня                (7 с)
  intro_5_loop  -- «And you must save her!»  героический подъём Bb C Dm C                         (6 с)
  intro_boom    -- удар на смене слайда (2, 3, 5), intro_scratch -- скрип пластинки (4),
  intro_end     -- финал: удар и ре мажор с долгим хвостом (после последнего пробела)
"""
import math
import os
import random
import struct
import sys

SR = 32000
rnd = random.Random(11)


def midi(m):
    return 440.0 * 2 ** ((m - 69) / 12.0)


def zeros(sec):
    return [0.0] * int(SR * sec)


def add(out, sig, start, gain=1.0):
    i0 = int(SR * start)
    n = min(len(sig), len(out) - i0)
    for i in range(max(0, n)):
        out[i0 + i] += sig[i] * gain


def biquad(x, kind, freq, q=0.707):
    """Фильтр RBJ: lp / hp / bp. freq -- число или функция от доли 0..1."""
    out = [0.0] * len(x)
    x1 = x2 = y1 = y2 = 0.0
    b0 = b1 = b2 = a1 = a2 = 0.0
    n = len(x) or 1
    for i in range(len(x)):
        if i % 32 == 0:
            f = freq(i / n) if callable(freq) else freq
            w = 2 * math.pi * max(20.0, min(f, SR * 0.45)) / SR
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
        v = x[i]
        y = b0 * v + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2
        x2, x1, y2, y1 = x1, v, y1, y
        out[i] = y
    return out


def adsr(n, a, r, hold_level=1.0):
    """Атака a с, держит, в конце спад r с."""
    ai, ri = max(1, int(SR * a)), max(1, int(SR * r))
    e = [hold_level] * n
    for i in range(min(ai, n)):
        e[i] = hold_level * i / ai
    for i in range(min(ri, n)):
        j = n - 1 - i
        e[j] *= i / ri
    return e


def saw_voice(freq, sec, detune_cents=(-9, 0, 9), vib=0.004, vib_hz=5.0):
    n = int(SR * sec)
    out = [0.0] * n
    for c in detune_cents:
        f = freq * 2 ** (c / 1200.0)
        ph = rnd.random()
        vp = rnd.random() * 6.28
        dv = 2 * math.pi * vib_hz / SR
        for i in range(n):
            ph += f * (1 + vib * math.sin(vp + dv * i)) / SR
            ph -= int(ph)
            out[i] += 2 * ph - 1
    k = 1.0 / len(detune_cents)
    return [v * k for v in out]


def choir(notes, sec, attack=0.7, release=0.9, bright=1600):
    """Хор / струнные пластом: пила с расстройкой, мягкая атака, гласная «а» (форманты)."""
    n = int(SR * sec)
    seg = [0.0] * n
    for m in notes:
        v = saw_voice(midi(m), sec)
        for i in range(n):
            seg[i] += v[i]
    soft = biquad(seg, "lp", bright)
    f1 = biquad(seg, "bp", 780, 2.5)
    f2 = biquad(seg, "bp", 1150, 3.5)
    e = adsr(n, attack, release)
    k = 1.0 / len(notes)
    return [(soft[i] * 0.6 + f1[i] * 0.9 + f2[i] * 0.5) * e[i] * k for i in range(n)]


def brass(m, sec, attack=0.06, release=0.4, peak=2400, body=1100):
    """Медь: пила, фильтр раскрывается на атаке."""
    v = saw_voice(midi(m), sec, (-5, 4), vib=0.003)
    n = len(v)
    a = attack * SR / max(1, n)

    def cut(p):
        if p < a:
            return 300 + (peak - 300) * (p / a)
        return body + (peak - body) * math.exp(-(p - a) * sec / 0.25)
    out = biquad(v, "lp", cut, 1.1)
    e = adsr(n, attack, release)
    return [out[i] * e[i] for i in range(n)]


def drum(f0, f1, glide, decay, noise_amt=0.4, noise_lp=400, sec=None):
    """Тайко / удар: синус, падающий по высоте, плюс глухой шум."""
    sec = sec or decay * 5
    n = int(SR * sec)
    out = [0.0] * n
    ph = 0.0
    for i in range(n):
        t = i / SR
        f = f1 + (f0 - f1) * math.exp(-t / glide)
        ph += 2 * math.pi * f / SR
        out[i] = math.sin(ph) * math.exp(-t / decay)
    nz = biquad([rnd.uniform(-1, 1) * math.exp(-i / (SR * decay * 0.35)) for i in range(n)], "lp", noise_lp)
    return [out[i] + nz[i] * noise_amt * 3 for i in range(n)]


def crash(sec=3.0, decay=1.2):
    n = int(SR * sec)
    nz = [rnd.uniform(-1, 1) for _ in range(n)]
    hi = biquad(nz, "hp", 4500)
    sh = biquad(nz, "bp", 7500, 1.5)
    return [(hi[i] * 0.6 + sh[i] * 0.8) * math.exp(-i / (SR * decay)) for i in range(n)]


def boom():
    """Большой удар на смене слайда: низ + тайко + тарелка."""
    sub = drum(75, 30, 0.35, 1.1, noise_amt=0.5, noise_lp=180, sec=4.0)
    t = drum(140, 60, 0.05, 0.45, noise_amt=0.6, noise_lp=600, sec=2.0)
    c = crash(4.0, 1.6)
    out = [0.0] * len(sub)
    for i in range(len(out)):
        out[i] = sub[i] * 0.9 + (t[i] if i < len(t) else 0) * 0.7 + c[i] * 0.25
    return out


def riser(sec, f0=300, f1=5000):
    """Свист шума вверх перед ударом."""
    n = int(SR * sec)
    nz = [rnd.uniform(-1, 1) for _ in range(n)]
    sw = biquad(nz, "bp", lambda p: f0 * (f1 / f0) ** p, 2.0)
    return [sw[i] * (i / n) ** 2 for i in range(n)]


def timp_roll(start, sec, m, gain_from, gain_to):
    """Тремоло литавр с нарастанием."""
    out = []
    t = 0.0
    while t < sec:
        g = gain_from + (gain_to - gain_from) * (t / sec)
        out.append((start + t, drum(midi(m) * 1.02, midi(m), 0.03, 0.35, 0.25, 300, 1.2), g * rnd.uniform(0.8, 1.0)))
        t += 0.065
    return out


def pluck(freq, sec, decay=0.996, bright=2500):
    """Лютня: Карплус -- Стронг."""
    n = int(SR * sec)
    p = max(2, int(SR / freq))
    buf = [rnd.uniform(-1, 1) for _ in range(p)]
    out = [0.0] * n
    for i in range(n):
        j = i % p
        v = buf[j]
        out[i] = v
        buf[j] = decay * 0.5 * (v + buf[(j + 1) % p])
    return biquad(out, "lp", bright)


def scratch():
    """Скрип пластинки: резкий свип шума и тона вниз, обрыв."""
    n = int(SR * 0.32)
    nz = [rnd.uniform(-1, 1) for _ in range(n)]
    sw = biquad(nz, "bp", lambda p: 2600 * (0.12 ** p), 3.0)
    ph = 0.0
    out = [0.0] * n
    for i in range(n):
        p = i / n
        ph += 2 * math.pi * (900 * (0.15 ** p)) / SR
        g = math.sin(math.pi * min(1.0, p * 1.3))
        out[i] = (sw[i] * 2.5 + math.sin(ph) * 0.35 * (1 if math.sin(ph * 0.5) > 0 else -1)) * g
    return out


def crickets(sec):
    n = int(SR * sec)
    out = [0.0] * n
    t = 0.2
    while t < sec - 0.3:
        for k in range(3):
            s = int(SR * (t + k * 0.045))
            for i in range(int(SR * 0.025)):
                if s + i < n:
                    out[s + i] += math.sin(2 * math.pi * 4300 * i / SR) * math.sin(math.pi * i / (SR * 0.025))
        t += rnd.uniform(0.6, 1.1)
    return out


def reverb(x, wet=0.3):
    """Шрёдер: 4 гребенчатых с затуханием верха + 2 всепропускающих -- «зал»."""
    combs = [(1687, 0.86), (1813, 0.85), (1931, 0.84), (2069, 0.83)]
    acc = [0.0] * len(x)
    for d, fb in combs:
        buf = [0.0] * d
        lp = 0.0
        for i in range(len(x)):
            j = i % d
            y = buf[j]
            lp = y * 0.6 + lp * 0.4
            buf[j] = x[i] + lp * fb
            acc[i] += y
    for d, g in [(347, 0.6), (113, 0.6)]:
        buf = [0.0] * d
        for i in range(len(acc)):
            j = i % d
            b = buf[j]
            v = acc[i] + b * g
            buf[j] = v
            acc[i] = b - v * g
    return [x[i] + acc[i] * wet * 0.25 for i in range(len(x))]


def ev(lst, start, smp, gain=1.0):
    lst.append((start, smp, gain))


def render_loop(period, events, reps=3):
    """Бесшовная петля: одни и те же звуки повторены reps раз, после реверба берётся средний период --
    хвосты нот и зала из прошлого круга уже на месте, стык не слышен."""
    out = zeros(period * reps)
    for r in range(reps):
        for st, smp, g in events:
            add(out, smp, st + r * period, g)
    out = biquad(reverb(out, 0.35), "hp", 28)
    p = int(SR * period)
    return out[p:2 * p]


def render_sting(events, sec):
    out = zeros(sec)
    for st, smp, g in events:
        add(out, smp, st, g)
    out = biquad(reverb(out, 0.35), "hp", 28)
    fade = int(SR * 0.5)
    for i in range(fade):
        out[len(out) - 1 - i] *= i / fade
    return out


def loop1():
    """Слайд 1: величие -- хор Dm / Bb, валторна."""
    e = []
    ev(e, 0.0, choir([38, 50, 53, 57], 3.4, attack=0.9, release=0.9), 0.85)
    ev(e, 3.0, choir([34, 50, 53, 58], 3.4, attack=0.8, release=0.9), 0.85)
    for st, m, d in [(0.4, 57, 1.0), (1.3, 62, 1.4), (2.7, 65, 0.9), (3.6, 64, 0.5), (4.1, 62, 1.5)]:
        ev(e, st, brass(m, d + 0.3, attack=0.12, release=0.5, peak=1800, body=900), 0.45)
    ev(e, 0.0, drum(midi(38) * 1.02, midi(38), 0.03, 0.5, 0.25, 300, 2.0), 0.35)
    ev(e, 3.0, drum(midi(34) * 1.02, midi(34), 0.03, 0.5, 0.25, 300, 2.0), 0.3)
    return render_loop(6.0, e)


def loop2():
    """Слайд 2: злой дух -- тайко, тремоло басов, диссонантный хор, низкая медь."""
    e = []
    beat = 0.625
    taiko = drum(120, 55, 0.04, 0.4, 0.6, 500, 2.0)
    for b in [0, 1.5, 2, 3, 4, 5.5, 6, 6.5, 7, 7.5]:
        ev(e, b * beat, taiko, 0.7 if b % 2 == 0 else 0.5)
    trem = choir([26, 38], 5.4, attack=0.3, release=0.4, bright=900)
    for i in range(len(trem)):
        trem[i] *= 0.55 + 0.45 * math.sin(2 * math.pi * 9 * i / SR)
    ev(e, 0.0, trem, 0.9)
    ev(e, 0.0, choir([51, 57, 62, 63], 5.4, attack=1.5, release=0.5, bright=2200), 0.45)
    eb = brass(39, 0.9, attack=0.03, release=0.5, peak=1500, body=500)
    d = brass(38, 0.9, attack=0.03, release=0.5, peak=1500, body=500)
    for st in [0.0, 1.25, 2.5, 3.75]:
        ev(e, st, eb, 0.45)
        ev(e, st + 0.62, d, 0.45)
    return render_loop(8 * beat, e)


def loop3():
    """Слайд 3: груша и хаос -- остинато, тайко, медь, хор по аккордам Dm Bb C A."""
    e = []
    chords = [([38, 50, 53, 57], [62, 65, 69]), ([34, 50, 53, 58], [62, 65, 70]),
              ([36, 48, 52, 55], [60, 64, 67]), ([33, 49, 52, 57], [61, 64, 69])]
    seg = 1.625
    for k, (low, high) in enumerate(chords):
        st = k * seg
        ev(e, st, choir(low, seg + 0.3, attack=0.05, release=0.3, bright=2000), 0.5)
        ev(e, st, choir(high, seg + 0.3, attack=0.15, release=0.3, bright=2600), 0.35)
        for m in high:
            ev(e, st, brass(m - 12, 0.5, attack=0.02, release=0.3), 0.18)
    osti = [50, 50, 53, 50, 52, 50, 48, 50]
    taiko = drum(130, 58, 0.03, 0.3, 0.6, 500, 1.2)
    for k in range(32):
        t = k * 0.203125                      # 32 восьмых ровно на 6.5 с
        root = [0, -4, -2, -5][min(3, int(t / seg))]
        ev(e, t, brass(osti[k % 8] + root, 0.18, attack=0.005, release=0.08, peak=3000, body=1400), 0.22)
        if k % 2 == 0:
            ev(e, t, taiko, 0.6 if k % 4 == 0 else 0.35)
    ev(e, 3.25, crash(2.5, 0.9), 0.12)
    return render_loop(6.5, e)


def loop4():
    """Слайд 4: пьяный рыцарь -- сверчки и расстроенная лютня."""
    e = []
    ev(e, 0.0, crickets(7.0), 0.04)
    melody = [(0.3, 62, 0.6), (0.9, 65, 0.6), (1.5, 69, 0.9), (2.4, 67, 1.0), (3.45, 65, 0.6), (4.1, 64, 0.7),
              (4.9, 62, 1.6)]
    for st, m, d in melody:
        f = midi(m) * 2 ** (rnd.uniform(-28, 28) / 1200.0)          # расстроено -- рыцарь пьян
        ev(e, st + rnd.uniform(-0.04, 0.06), pluck(f, d + 1.2, 0.995), 1.4)
        if st in (0.3, 2.4, 4.9):
            ev(e, st, pluck(midi(m - 24) * 2 ** (rnd.uniform(-15, 15) / 1200.0), 1.5, 0.994, 1200), 0.45)
    return render_loop(7.0, e)


def loop5():
    """Слайд 5: героический подъём -- Bb C Dm C, валторна, барабаны."""
    e = []
    for k, notes in enumerate([[34, 46, 50, 53, 58], [36, 48, 52, 55, 60], [38, 50, 53, 57, 62], [36, 48, 52, 55, 60]]):
        ev(e, k * 1.5, choir(notes, 1.8, attack=0.1, release=0.3), 0.55)
    for st, m, d in [(0.0, 62, 0.55), (0.55, 69, 0.9), (1.5, 67, 0.4), (1.9, 65, 0.4), (2.3, 64, 0.6),
                     (3.0, 62, 0.5), (3.5, 65, 0.5), (4.0, 69, 0.5), (4.5, 67, 1.3)]:
        ev(e, st, brass(m, d + 0.25, attack=0.04, release=0.3), 0.32)
        ev(e, st, brass(m - 12, d + 0.25, attack=0.04, release=0.3), 0.2)
    taiko = drum(125, 56, 0.035, 0.35, 0.6, 500, 1.2)
    for b in range(16):
        ev(e, b * 0.375, taiko, 0.55 if b % 4 == 0 else 0.3)
    return render_loop(6.0, e)


def sting_boom():
    e = []
    ev(e, 0.0, boom(), 0.85)
    return render_sting(e, 4.0)


def sting_scratch():
    e = []
    ev(e, 0.0, scratch(), 0.6)
    return render_sting(e, 1.0)


def sting_end():
    """Финал: удар и ре мажор (пикардийская терция) с долгим хвостом."""
    e = []
    ev(e, 0.0, boom(), 0.9)
    ev(e, 0.0, choir([26, 38, 50, 54, 57, 62, 66], 5.0, attack=0.08, release=3.2, bright=2600), 0.85)
    ev(e, 0.0, brass(74, 3.0, attack=0.05, release=2.0), 0.25)
    ev(e, 0.0, brass(62, 3.5, attack=0.05, release=2.2), 0.3)
    ev(e, 0.0, brass(50, 3.5, attack=0.05, release=2.2), 0.3)
    return render_sting(e, 6.0)


def build():
    parts = {
        "intro_1_loop": loop1(), "intro_2_loop": loop2(), "intro_3_loop": loop3(),
        "intro_4_loop": loop4(), "intro_5_loop": loop5(),
        "intro_boom": sting_boom(), "intro_scratch": sting_scratch(), "intro_end": sting_end(),
    }
    m = max(max(abs(v) for v in x) for x in parts.values()) or 1.0        # общий уровень для всех кусков
    return {k: [math.tanh(v / m * 1.4) / math.tanh(1.4) * 0.92 for v in x] for k, x in parts.items()}


def write_wav(path, data):
    with open(path, "wb") as f:
        pcm = b"".join(struct.pack("<h", int(max(-1.0, min(1.0, v)) * 32767)) for v in data)
        f.write(b"RIFF" + struct.pack("<I", 36 + len(pcm)) + b"WAVEfmt " +
                struct.pack("<IHHIIHH", 16, 1, 1, SR, SR * 2, 2, 16) + b"data" + struct.pack("<I", len(pcm)) + pcm)


if __name__ == "__main__":
    dst = sys.argv[1] if len(sys.argv) > 1 else "."
    os.makedirs(dst, exist_ok=True)
    for name, data in build().items():
        write_wav(os.path.join(dst, name + ".wav"), data)
        print("ok", name, round(len(data) / SR, 2), "s")
