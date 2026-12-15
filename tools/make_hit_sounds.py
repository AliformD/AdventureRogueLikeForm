# Makes the hit sounds in AdventureRogueLike.Core/Data/Audio/Combat/Hits (Work Notes 6).
# Usage: python3 tools/make_hit_sounds.py AdventureRogueLike.Core/Data/Audio/Combat/Hits
# Needs numpy. Swap any .wav for a better sound later; keep the same file name.
# Synthesises short hit sounds for each school / weapon (Work Notes 6).
import numpy as np, wave, sys, os
SR = 22050
rng = np.random.default_rng(7)
out = sys.argv[1]

def t(d): return np.arange(int(SR*d))/SR
def env(n, a=0.005, d=0.3, curve=4.0):
    x = np.arange(n)/SR
    att = np.clip(x/a, 0, 1)
    dec = np.exp(-curve*np.clip(x-a,0,None)/d)
    return att*dec
def noise(d): return rng.uniform(-1,1,int(SR*d))
def lp(x, fc):
    a = np.exp(-2*np.pi*fc/SR); y = np.zeros_like(x); s = 0.0
    for i,v in enumerate(x): s = (1-a)*v + a*s; y[i]=s
    return y
def hp(x, fc): return x - lp(x, fc)
def bp(x, lo, hi): return lp(hp(x, lo), hi)
def sweep(f0, f1, d, wave_=np.sin):
    f = np.linspace(f0, f1, int(SR*d)); ph = 2*np.pi*np.cumsum(f)/SR; return wave_(ph)
def tone(f, d): return np.sin(2*np.pi*f*t(d))
def pad(x, n): return np.pad(x, (0, max(0, n-len(x))))[:n]
def mix(*parts):
    n = max(len(p) for p in parts); return sum(pad(p, n) for p in parts)
def at(x, sec, total):
    y = np.zeros(int(SR*total)); i = int(SR*sec); y[i:i+len(x)] = x[:len(y)-i]; return y
def save(name, x, gain=0.8):
    x = x/ (np.max(np.abs(x))+1e-9) * gain
    rms = np.sqrt(np.mean(x**2)); target = 10**(-20/20)
    if rms > target: x = x * target / rms   # same loudness for every sound
    fade = min(len(x), int(SR*0.01)); x[-fade:] *= np.linspace(1,0,fade)
    with wave.open(os.path.join(out, name+".wav"), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes((x*32767).astype(np.int16).tobytes())

# Fire: rushing whoosh with crackles
d=0.6; n=noise(d); w = lp(n, 1200)*env(len(n), a=0.08, d=0.35, curve=3)
crack = np.zeros(len(n)); idx = rng.integers(0, len(n)-200, 25)
for i in idx: crack[i:i+60] += rng.uniform(-1,1,60)*np.exp(-np.arange(60)/10)
save("Fire", w + 0.6*hp(crack, 2000)*env(len(n), a=0.02, d=0.5, curve=2))

# Frost: icy chime and crack
d=0.7; x = t(d)
ch = sum(np.sin(2*np.pi*f*x)*np.exp(-x*k) for f,k in [(1850,6),(2780,8),(3720,10),(5100,14)])
save("Frost", mix(ch*0.6, hp(noise(0.05),3000)*env(int(SR*0.05),d=0.02)*1.5))

# Water: splash and bubbles
d=0.6; s = bp(noise(d), 400, 3000)*env(int(SR*d), a=0.005, d=0.15, curve=3)
bub = sum(at(sweep(f, f*2.2, 0.06)*env(int(SR*0.06), d=0.04), st, d) for f,st in [(350,0.08),(500,0.16),(420,0.25),(600,0.33)])
save("Water", s + 0.5*bub)

# Nature: rustling leaves and a soft thump
d=0.55; r = bp(noise(d), 1500, 5000)*(0.6+0.4*np.sin(2*np.pi*22*t(d)))*env(int(SR*d), a=0.05, d=0.3, curve=3)
save("Nature", r + 0.6*tone(90, d)*env(int(SR*d), d=0.08))

# Poison: bubbling hiss
d=0.6; hiss = hp(noise(d), 4000)*env(int(SR*d), a=0.05, d=0.4, curve=3)*0.4
bl = sum(at(sweep(f, f*1.6, 0.05)*env(int(SR*0.05), d=0.03), st, d) for f,st in zip(rng.uniform(180,420,9), np.linspace(0.02,0.45,9)))
save("Poison", hiss + bl)

# Lightning: harsh crackle and rumble
d=0.7; n = noise(d); gate = (rng.uniform(0,1,int(SR*d)//200) > 0.45).repeat(200)[:int(SR*d)]
z = hp(n,1500)*pad(gate.astype(float), int(SR*d))*env(int(SR*d), a=0.002, d=0.2, curve=3)
save("Lightning", z + 0.7*lp(noise(d), 150)*env(int(SR*d), a=0.05, d=0.4, curve=2)*3)

# Shadow: dark falling whoosh
d=0.6; save("Shadow", lp(noise(d), 500)*env(int(SR*d), a=0.1, d=0.3, curve=3)*2 + 0.6*sweep(160, 55, d)*env(int(SR*d), a=0.05, d=0.4, curve=3))

# Curse: detuned wobble and whisper
d=0.7; x=t(d); saw = lambda f: 2*((x*f)%1)-1
c = lp(saw(110)+saw(116.5), 900)*(0.6+0.4*np.sin(2*np.pi*7*x))*env(len(x), a=0.05, d=0.45, curve=3)
save("Curse", c + 0.3*bp(noise(d), 2000, 6000)*env(len(x), a=0.1, d=0.3, curve=3))

# Holy: bright bell chord with shimmer
d=0.9; x=t(d)
b = sum(np.sin(2*np.pi*f*x)*np.exp(-x*3) for f in (523.25, 659.25, 783.99, 1046.5))
save("Holy", b*(1+0.15*np.sin(2*np.pi*9*x)) + 0.2*hp(noise(d),6000)*np.exp(-x*5))

# Arcane: sparkling FM sweep
d=0.6; x=t(d); f = np.linspace(500, 1400, len(x)); ph = 2*np.pi*np.cumsum(f)/SR
save("Arcane", np.sin(ph + 3*np.sin(2*np.pi*35*x))*env(len(x), a=0.01, d=0.35, curve=3))

# Sword: metallic shing
d=0.6; x=t(d)
m = sum(np.sin(2*np.pi*f*x)*np.exp(-x*k) for f,k in [(2300,7),(3170,9),(4100,12),(5550,15)])
save("Sword", mix(0.6*m, hp(noise(0.12),2500)*env(int(SR*0.12), a=0.003, d=0.05)*1.5))

# Dagger: quick swish and a light tick
d=0.3; sw = bp(noise(d), 2500, 7000)*env(int(SR*d), a=0.04, d=0.06, curve=3)
save("Dagger", sw + at(np.sin(2*np.pi*3400*t(0.04))*env(int(SR*0.04), d=0.01), 0.06, d))

# Blunt: heavy thud
d=0.45; save("Blunt", sweep(110, 45, d)*env(int(SR*d), a=0.002, d=0.15, curve=3)*1.2 + lp(noise(d), 600)*env(int(SR*d), a=0.001, d=0.04)*2)

# Axe: heavy chop with a metal edge
d=0.5; x=t(d)
save("Axe", sweep(140, 60, d)*env(len(x), a=0.002, d=0.12, curve=3) + 0.4*sum(np.sin(2*np.pi*f*x)*np.exp(-x*18) for f in (1250,1870,2600)) + lp(noise(d),1500)*env(len(x), d=0.03)*1.5)

# Arrow: thwip then thunk
d=0.4; thw = bp(noise(0.12), 1500, 6000)*np.linspace(0,1,int(SR*0.12))**2
save("Arrow", at(thw, 0, d) + at(sweep(220,90,0.12)*env(int(SR*0.12), d=0.04)*1.3 + lp(noise(0.12),900)*env(int(SR*0.12), d=0.02), 0.12, d))

# Unarmed: punch
d=0.3; save("Unarmed", sweep(160, 70, d)*env(int(SR*d), a=0.001, d=0.07, curve=3) + bp(noise(d), 300, 2500)*env(int(SR*d), a=0.001, d=0.02)*1.5)

# Claw: three quick scratches
d=0.45; sc = hp(noise(0.07), 2500)*env(int(SR*0.07), a=0.01, d=0.03)
save("Claw", sum(at(sc, s, d) for s in (0.0, 0.08, 0.16)))

# Bleed: wet slash and drips
d=0.55; sl = bp(noise(0.12), 800, 5000)*env(int(SR*0.12), a=0.01, d=0.05)
drip = lambda: sweep(900, 1500, 0.04)*env(int(SR*0.04), d=0.02)
save("Bleed", at(sl,0,d) + 0.5*lp(noise(d),400)*env(int(SR*d), a=0.02, d=0.12)*2 + 0.4*at(drip(),0.25,d) + 0.3*at(drip(),0.4,d))
print("ok")
