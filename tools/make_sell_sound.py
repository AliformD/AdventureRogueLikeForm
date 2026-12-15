# Makes the coin "cha-ching" played when you sell an item at the shop.
# Usage: python3 tools/make_sell_sound.py AdventureRogueLike.Core/Data/Audio/UI
# Needs numpy. Swap the .wav for a better sound later; keep the same file name.
import numpy as np, wave, sys, os
SR = 22050
rng = np.random.default_rng(11)
out = sys.argv[1]

def t(d): return np.arange(int(SR*d))/SR

def ping(f, d, decay):
    # A metal coin: a bright main tone plus a few out-of-tune overtones that die faster.
    x = t(d)
    tone = (np.sin(2*np.pi*f*x) * np.exp(-x/decay)
            + 0.55*np.sin(2*np.pi*f*2.76*x) * np.exp(-x/(decay*0.6))
            + 0.30*np.sin(2*np.pi*f*5.40*x) * np.exp(-x/(decay*0.35)))
    click = rng.uniform(-1, 1, len(x)) * np.exp(-x/0.004) * 0.6
    return tone + click

def at(x, sec, total):
    y = np.zeros(int(SR*total)); i = int(SR*sec)
    n = min(len(x), len(y)-i); y[i:i+n] += x[:n]; return y

total = 0.75
# "cha" (a little jingle of coins) then "ching" (two bright rings).
jingle = sum(at(ping(f, 0.12, 0.03)*0.35, s, total)
             for f, s in [(2900, 0.00), (3400, 0.025), (3100, 0.05), (3700, 0.07)])
ching = at(ping(1975, 0.6, 0.18), 0.11, total) + at(ping(2637, 0.55, 0.16)*0.8, 0.13, total)
x = jingle + ching

x = x / (np.max(np.abs(x)) + 1e-9) * 0.8
fade = int(SR*0.02); x[-fade:] *= np.linspace(1, 0, fade)
with wave.open(os.path.join(out, "SellItem.wav"), "wb") as w:
    w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
    w.writeframes((x*32767).astype(np.int16).tobytes())
