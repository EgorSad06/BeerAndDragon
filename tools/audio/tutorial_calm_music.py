# Спокойная музыка для сна-обучения (сцена Tutorial): свой синтез, без чужих записей. Медленные септаккорды
# (Fmaj7 - Em7 - Dm7 - Cmaj9, вторая половина -- с другим концом), мягкий пэд с хорусом, тихий бас, «музыкальная
# шкатулка» восьмыми, едва слышный шейкер; простой ревербератор. Луп бесшовный: хвост после конца лупа
# подмешан в начало. 72 уд/мин, 16 тактов (~53 с).
# Запуск: python -I tools/audio/tutorial_calm_music.py  ->  Assets/Game/Resources/Music/tutorial_calm.wav
import os, wave
import numpy as np

SR = 22050
BPM = 72.0
BEAT = 60.0 / BPM
BAR = BEAT * 4
OUT = os.path.join(os.path.dirname(__file__), '..', '..', 'Assets', 'Game', 'Resources', 'Music', 'tutorial_calm.wav')

def midi(n): return 440.0 * 2 ** ((n - 69) / 12.0)

# аккорды: корень (для баса) и ноты пэда / арпеджио
CHORDS = [
    (41, [53, 57, 60, 64]),   # Fmaj7
    (40, [52, 55, 59, 62]),   # Em7
    (38, [50, 53, 57, 60]),   # Dm7
    (36, [48, 52, 55, 59, 62]),  # Cmaj9
    (41, [53, 57, 60, 64]),   # Fmaj7
    (40, [52, 55, 59, 62]),   # Em7
    (38, [50, 53, 57, 60]),   # Dm7
    (43, [50, 55, 59, 62, 64]),  # G6 (к началу)
]
BARS = 16
LOOP = BARS * BAR
TAIL = 4.0
N = int((LOOP + TAIL) * SR)
t_all = np.arange(N) / SR
rng = np.random.default_rng(7)

def env(n, attack, release):
    e = np.ones(n)
    a, r = int(attack * SR), int(release * SR)
    if a > 0: e[:a] = np.linspace(0, 1, a) ** 2
    if r > 0: e[-r:] *= np.linspace(1, 0, r) ** 1.5
    return e

def add(buf, start, sig, pan=0.0):
    i = int(start * SR)
    j = min(buf.shape[0], i + len(sig))
    if j <= i: return
    l, r = np.cos((pan + 1) * np.pi / 4), np.sin((pan + 1) * np.pi / 4)
    buf[i:j, 0] += sig[:j - i] * l
    buf[i:j, 1] += sig[:j - i] * r

mix = np.zeros((N, 2))

for bar in range(BARS):
    root, notes = CHORDS[bar % 8]
    if bar >= 8 and bar % 8 == 7: root, notes = 36, [48, 52, 55, 59, 62]   # вторая половина -- кончается на C
    start = bar * BAR
    # пэд: каждая нота -- два чуть расстроенных синуса + немного второй гармоники, мягко вступает и уходит
    dur = BAR + 1.2
    n = int(dur * SR)
    tt = np.arange(n) / SR
    for k, m in enumerate(notes[:4]):
        f = midi(m)
        s = (np.sin(2 * np.pi * f * 0.998 * tt) + np.sin(2 * np.pi * f * 1.002 * tt + 1.3)
             + 0.25 * np.sin(2 * np.pi * f * 2 * tt)) * 0.5
        s *= env(n, 0.9, 1.4) * 0.045 * (1 + 0.15 * np.sin(2 * np.pi * 0.3 * tt + k))
        add(mix, start, s, pan=(k - 1.5) * 0.35)
    # бас: половинные
    for half in range(2):
        f = midi(root)
        n2 = int(BEAT * 2.2 * SR)
        t2 = np.arange(n2) / SR
        s = (np.sin(2 * np.pi * f * t2) + 0.3 * np.sin(2 * np.pi * f * 2 * t2)) * np.exp(-t2 * 1.1) * env(n2, 0.03, 0.4) * 0.11
        add(mix, start + half * 2 * BEAT, s)
    # шкатулка: восьмые по нотам аккорда (вверх-вниз, октавой выше), иногда пропуск
    pattern = [0, 2, 1, 3, 2, 1, 3, 2] if bar % 2 == 0 else [3, 1, 2, 0, 1, 3, 2, 4]
    for e8, idx in enumerate(pattern):
        if rng.random() < 0.18 and e8 > 0: continue
        m = notes[idx % len(notes)] + 12
        f = midi(m)
        n3 = int(1.6 * SR)
        t3 = np.arange(n3) / SR
        swing = 0.04 * BEAT if e8 % 2 else 0.0
        s = (np.sin(2 * np.pi * f * t3) + 0.18 * np.sin(2 * np.pi * f * 2.76 * t3) * np.exp(-t3 * 6)) * np.exp(-t3 * 2.6)
        s *= env(n3, 0.004, 0.2) * 0.05 * (0.75 + 0.35 * rng.random())
        add(mix, start + e8 * BEAT / 2 + swing, s, pan=0.4 * np.sin(e8 + bar))
    # шейкер: на слабые доли, очень тихо
    for e8 in range(8):
        if e8 % 2 == 0: continue
        n4 = int(0.09 * SR)
        noise = rng.standard_normal(n4)
        noise = np.diff(noise, prepend=0)           # грубый ВЧ-фильтр
        s = noise * np.exp(-np.arange(n4) / SR * 45) * 0.012
        add(mix, start + e8 * BEAT / 2, s, pan=0.3)

# ревербератор: гребенчатые задержки с затуханием, разные для левого и правого
def reverb(x, delays, fb, wet):
    y = np.zeros_like(x)
    for d in delays:
        di = int(d * SR)
        buf = np.zeros_like(x)
        for i in range(0, len(x), di):
            seg = x[i:i + di]
            buf[i:i + len(seg)] += seg
            if i - di >= 0:
                prev = buf[i - di:i - di + len(seg)]
                buf[i:i + len(seg)] += prev * fb
        y += buf
    y /= len(delays)
    # мягкий НЧ-фильтр хвоста
    a = 0.35
    for i in range(1, len(y)):
        y[i] = y[i - 1] + a * (y[i] - y[i - 1])
    return x * (1 - wet) + y * wet

def reverb_fast(x, delays, fb, wet):
    y = np.zeros_like(x)
    for d in delays:
        di = int(d * SR)
        buf = x.copy()
        for i in range(di, len(x), di):
            j = min(len(x), i + di)
            buf[i:j] += buf[i - di:j - di] * fb
        y += buf
    y /= len(delays)
    # однополюсный НЧ через свёртку с экспонентой
    k = np.exp(-np.arange(int(0.004 * SR) + 1) / (0.0015 * SR))
    y = np.convolve(y, k / k.sum(), mode='same')
    return x * (1 - wet) + y * wet

mix[:, 0] = reverb_fast(mix[:, 0], [0.0297, 0.0371, 0.0411, 0.0437], 0.78, 0.32)
mix[:, 1] = reverb_fast(mix[:, 1], [0.0311, 0.0353, 0.0423, 0.0449], 0.78, 0.32)

# бесшовно: хвост после конца лупа -- в начало
L = int(LOOP * SR)
loop = mix[:L].copy()
tail = mix[L:]
loop[:len(tail)] += tail
loop /= max(1e-6, np.abs(loop).max()) / 0.8
pcm = (loop * 32767).astype(np.int16)
os.makedirs(os.path.dirname(os.path.abspath(OUT)), exist_ok=True)
with wave.open(os.path.abspath(OUT), 'wb') as w:
    w.setnchannels(2); w.setsampwidth(2); w.setframerate(SR)
    w.writeframes(pcm.tobytes())
rms = float(np.sqrt((loop ** 2).mean()))
print(os.path.abspath(OUT), round(LOOP, 1), 's', 'rms', round(rms, 4), 'volume', round(0.043 / rms, 3))
