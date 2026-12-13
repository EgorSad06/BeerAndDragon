# Весёлая музыка финала (EndingScreen: картинки победы, медаль, лимон): чиптюн в до мажоре, своя мелодия,
# свой синтез -- квадрат-мелодия (скважность 25%) с вибрато, второй квадрат -- арпеджио, треугольный бас «бум-па»,
# шумовые барабаны (бочка, малый, хэт). 150 уд/мин, 16 тактов (~25.6 с), петля без шва.
# Запуск: python -I tools/audio/ending_victory_music.py  ->  Assets/Game/Resources/Music/ending_victory.wav
import os, wave
import numpy as np

SR = 32000
BPM = 150.0
BEAT = 60.0 / BPM
BAR = BEAT * 4
BARS = 16
OUT = os.path.join(os.path.dirname(__file__), '..', '..', 'Assets', 'Game', 'Resources', 'Music', 'ending_victory.wav')

def midi(n): return 440.0 * 2 ** ((n - 69) / 12.0)

# аккорды по тактам (корень, ступени): C G Am F | C F G C -- дважды
PROG = [(48, [0, 4, 7]), (43, [0, 4, 7]), (45, [0, 3, 7]), (41, [0, 4, 7]),
        (48, [0, 4, 7]), (41, [0, 4, 7]), (43, [0, 4, 7]), (48, [0, 4, 7])]
# мелодия: (доля от начала такта в восьмых, длительность в восьмых, нота); по 8 тактов, вторая половина -- выше и с концом
A = [
    [(0, 2, 72), (2, 1, 76), (3, 1, 79), (4, 3, 84), (7, 1, 79)],
    [(0, 2, 83), (2, 2, 79), (4, 2, 74), (6, 2, 79)],
    [(0, 3, 81), (3, 1, 76), (4, 2, 72), (6, 2, 76)],
    [(0, 2, 77), (2, 2, 81), (4, 2, 84), (6, 2, 81)],
    [(0, 2, 79), (2, 1, 76), (3, 1, 79), (4, 3, 84), (7, 1, 86)],
    [(0, 2, 84), (2, 2, 81), (4, 2, 77), (6, 2, 81)],
    [(0, 2, 79), (2, 2, 83), (4, 1, 86), (5, 1, 83), (6, 2, 79)],
    [(0, 3, 84), (3, 1, 79), (4, 4, 72)],
]
B = [bar[:] for bar in A]
B[4] = [(0, 1, 84), (1, 1, 86), (2, 2, 88), (4, 2, 86), (6, 2, 84)]
B[5] = [(0, 2, 81), (2, 2, 84), (4, 2, 89), (6, 2, 88)]
B[6] = [(0, 2, 86), (2, 2, 83), (4, 2, 79), (6, 1, 83), (7, 1, 86)]
B[7] = [(0, 2, 88), (2, 2, 86), (4, 4, 84)]
MEL = A + B

N = int(BARS * BAR * SR)
TAIL = int(1.5 * SR)
mix = np.zeros((N + TAIL, 2))
rng = np.random.default_rng(3)

def square(f, n, duty=0.25, vib=0.0):
    t = np.arange(n) / SR
    ph = f * t + (vib * np.sin(2 * np.pi * 5.5 * t) * np.clip(t - 0.12, 0, None) * 2)
    return np.where((ph % 1.0) < duty, 1.0, -1.0)

def tri(f, n):
    t = np.arange(n) / SR
    return 2 * np.abs(2 * ((f * t) % 1.0) - 1) - 1

def env(n, a=0.004, d=0.08, s=0.7, r=0.03):
    e = np.full(n, s)
    ai, di, ri = int(a * SR), int(d * SR), int(r * SR)
    ai = max(1, min(ai, n)); e[:ai] = np.linspace(0, 1, ai)
    if di > 0 and ai + di < n: e[ai:ai + di] = np.linspace(1, s, di)
    if 0 < ri < n: e[-ri:] *= np.linspace(1, 0, ri)
    return e

def add(start, sig, pan=0.0, vol=1.0):
    i = int(start * SR); j = min(len(mix), i + len(sig))
    if j <= i: return
    l, r = np.cos((pan + 1) * np.pi / 4), np.sin((pan + 1) * np.pi / 4)
    mix[i:j, 0] += sig[:j - i] * l * vol
    mix[i:j, 1] += sig[:j - i] * r * vol

E8 = BEAT / 2
for bar in range(BARS):
    root, steps = PROG[bar % 8]
    t0 = bar * BAR
    # мелодия
    for (at, ln, note) in MEL[bar]:
        n = int(ln * E8 * SR * 0.95)
        s = square(midi(note), n, 0.25, vib=0.004 * midi(note) if ln >= 3 else 0.0) * env(n, d=0.1, s=0.6)
        add(t0 + at * E8, s, pan=-0.15, vol=0.16)
        # эхо на восьмую позже, тише -- «двойная» мелодия
        add(t0 + at * E8 + E8 * 1.5, s * 0.35, pan=0.4, vol=0.16)
    # арпеджио шестнадцатыми: ступени аккорда октавой выше корня (+24)
    notes = [root + 24 + st for st in steps] + [root + 36]
    for k in range(16):
        n = int(E8 / 2 * SR * 0.9)
        s = square(midi(notes[k % 4]), n, 0.125) * env(n, d=0.05, s=0.35, r=0.01)
        add(t0 + k * E8 / 2, s, pan=0.35, vol=0.05)
    # бас: «бум-па» -- корень на сильную, квинта на слабую, восьмыми
    for k in range(8):
        f = midi(root - 12 + (7 if k % 2 else 0))
        n = int(E8 * SR * 0.85)
        add(t0 + k * E8, tri(f, n) * env(n, d=0.12, s=0.5), vol=0.22)
    # барабаны
    for b in range(4):
        tt = t0 + b * BEAT
        n = int(0.16 * SR); x = np.arange(n) / SR
        if b % 2 == 0:                                                     # бочка: синус с падающим тоном
            kick = np.sin(2 * np.pi * (55 + 120 * np.exp(-x * 30)) * x) * np.exp(-x * 18)
            add(tt, kick, vol=0.5)
        else:                                                              # малый: шум + тон
            noise = rng.standard_normal(n) * np.exp(-x * 22)
            add(tt, (noise * 0.7 + np.sin(2 * np.pi * 190 * x) * np.exp(-x * 30)) , vol=0.17)
        for h in range(2):                                                 # хэт восьмыми
            m = int(0.03 * SR)
            hat = np.diff(rng.standard_normal(m + 1)) * np.exp(-np.arange(m) / SR * 120)
            add(tt + h * E8, hat, pan=0.2, vol=0.05 if h else 0.035)
    if bar % 4 == 3:                                                       # сбивка в конце фразы
        for k in range(4):
            n = int(0.08 * SR); x = np.arange(n) / SR
            add(t0 + 3 * BEAT + k * E8 / 2, rng.standard_normal(n) * np.exp(-x * 30), vol=0.08 + 0.02 * k)

loop = mix[:N].copy()
loop[:TAIL] += mix[N:]
loop /= max(1e-6, np.abs(loop).max()) / 0.85
pcm = (loop * 32767).astype(np.int16)
os.makedirs(os.path.dirname(os.path.abspath(OUT)), exist_ok=True)
with wave.open(os.path.abspath(OUT), 'wb') as w:
    w.setnchannels(2); w.setsampwidth(2); w.setframerate(SR)
    w.writeframes(pcm.tobytes())
print(os.path.abspath(OUT), round(N / SR, 1), 's rms', round(float(np.sqrt((loop ** 2).mean())), 3))
