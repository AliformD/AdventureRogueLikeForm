# Makes the game icon and launcher wallpaper SVGs (Iron & Blood style) from game-icons.net silhouettes.
# Needs icons.json from npm @iconify-json/game-icons (set GAME_ICONS_JSON). Render with tools/render_svg.js.
import json, os, random
D = json.load(open(os.environ.get('GAME_ICONS_JSON', 'icons.json')))['icons']
OUT = os.environ.get('OUT_DIR', 'launcher/svg'); os.makedirs(OUT, exist_ok=True)

def body(name):
    return D[name]['body'].replace('fill="currentColor"', '')

def place(name, x, y, size, fill, extra='', flip=False):
    s = size / 512
    fx = f' translate({size} 0) scale(-1 1)' if flip else ''
    return f'<g transform="translate({x} {y}){fx} scale({s})" fill="{fill}" {extra}>{body(name)}</g>'

FILTERS = '''
<filter id="rough" x="-5%" y="-5%" width="110%" height="110%"><feTurbulence type="fractalNoise" baseFrequency=".03" numOctaves="2" seed="11" result="n"/><feDisplacementMap in="SourceGraphic" in2="n" scale="7" xChannelSelector="R" yChannelSelector="G"/></filter>
<filter id="glow" x="-40%" y="-40%" width="180%" height="180%"><feGaussianBlur stdDeviation="18"/></filter>
<filter id="glowS" x="-40%" y="-40%" width="180%" height="180%"><feGaussianBlur stdDeviation="6"/></filter>
<filter id="glowL" x="-60%" y="-60%" width="220%" height="220%"><feGaussianBlur stdDeviation="60"/></filter>
<filter id="grit" x="0" y="0" width="100%" height="100%"><feTurbulence type="fractalNoise" baseFrequency=".9" numOctaves="3" seed="7"/><feColorMatrix values="0 0 0 0 0  0 0 0 0 0  0 0 0 0 0  0 0 0 -1.4 1.05"/></filter>
<filter id="fog" x="0" y="0" width="100%" height="100%"><feTurbulence type="fractalNoise" baseFrequency=".004 .012" numOctaves="4" seed="21"/><feColorMatrix values="0 0 0 0 .55  0 0 0 0 .5  0 0 0 0 .45  0 0 0 .9 -.25"/></filter>
'''

def cut(x, y, w, h, c):
    return f'{x+c},{y} {x+w-c},{y} {x+w},{y+c} {x+w},{y+h-c} {x+w-c},{y+h} {x+c},{y+h} {x},{y+h-c} {x},{y+c}'

# ---------------- ICONS (512x512) ----------------
def icon_frame(inner, glow, mid, uid):
    return f'''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 512 512" width="512" height="512">
<defs>{FILTERS}
<radialGradient id="bg" cx="50%" cy="45%" r="60%"><stop offset="0" stop-color="{glow}" stop-opacity=".9"/><stop offset=".5" stop-color="{mid}"/><stop offset="1" stop-color="#070505"/></radialGradient>
<linearGradient id="bronze" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#f3d78e"/><stop offset=".3" stop-color="#b98a3a"/><stop offset=".55" stop-color="#6b5326"/><stop offset=".8" stop-color="#c9a052"/><stop offset="1" stop-color="#5a431c"/></linearGradient>
<linearGradient id="steel" x1="0" y1="0" x2=".7" y2="1"><stop offset="0" stop-color="#e8e2d6"/><stop offset=".45" stop-color="#8f877c"/><stop offset="1" stop-color="#2a2520"/></linearGradient>
<linearGradient id="dark" x1="0" y1="0" x2=".8" y2="1"><stop offset="0" stop-color="#5c4c3e"/><stop offset=".35" stop-color="#2a221c"/><stop offset="1" stop-color="#070505"/></linearGradient>
<clipPath id="in"><polygon points="{cut(30,30,452,452,62)}"/></clipPath>
</defs>
<polygon points="{cut(6,6,500,500,80)}" fill="#0b0908"/>
<polygon points="{cut(12,12,488,488,76)}" fill="url(#bronze)"/>
<polygon points="{cut(24,24,464,464,66)}" fill="#1d1713"/>
<g clip-path="url(#in)">
<rect width="512" height="512" fill="url(#bg)"/>
{inner}
<rect width="512" height="512" filter="url(#grit)" opacity=".18"/>
</g>
<polygon points="{cut(30,30,452,452,62)}" fill="none" stroke="#000" stroke-opacity=".7" stroke-width="5"/>
<polygon points="{cut(16,16,480,480,74)}" fill="none" stroke="#fff3c8" stroke-opacity=".35" stroke-width="2"/>
</svg>'''

def silhouette(name, x, y, s, glow, rim, fillref='url(#dark)', flip=False):
    return f'''<g filter="url(#rough)">
{place(name,x,y,s,glow,'filter="url(#glow)" opacity=".95"',flip)}
{place(name,x-5,y-6,s,rim,'',flip)}
{place(name,x,y,s,fillref,'',flip)}
</g>'''

# A: Crossed blades over a blood glow
iconA = icon_frame(
    place('checked-shield', 96, 100, 320, '#000', 'opacity=".55"') +
    f'<g filter="url(#rough)">{place("crossed-swords",86,86,340,"#ff5a2a",chr(32)+"filter=\"url(#glow)\"")}'
    f'{place("crossed-swords",82,82,340,"#ffd27a")}{place("crossed-swords",86,86,340,"url(#steel)")}</g>',
    '#c0392b', '#3a0d09', 'A')

# B: Mean dragon head, fire-lit (matches the portrait style)
iconB = icon_frame(silhouette('spiked-dragon-head', 70, 82, 372, '#e2571b', '#ffd27a'), '#e2571b', '#4a1a08', 'B')

# C: Beast claws torn across a hero's shield
iconC = icon_frame(
    f'<g filter="url(#rough)">{place("checked-shield",86,80,340,"#5fb8ff",chr(32)+"filter=\"url(#glow)\" opacity=\".55\"")}'
    f'{place("checked-shield",86,80,340,"url(#steel)")}'
    f'{place("checked-shield",120,114,272,"#1d1713")}</g>'
    f'<g filter="url(#rough)">{place("claw-slashes",70,70,372,"#ff2a1a",chr(32)+"filter=\"url(#glowS)\"")}'
    f'{place("claw-slashes",70,70,372,"#8e1b14")}{place("claw-slashes",66,66,372,"#ff6b4a",chr(32)+"opacity=\".55\"")}</g>',
    '#2a5c8a', '#0d1a26', 'C')

# D: Horned skull, shadow-purple (darker, more "rogue-like")
iconD = icon_frame(silhouette('horned-skull', 78, 80, 356, '#7a1fb0', '#e0a8ff'), '#7a1fb0', '#1f0830', 'D')

for k, v in dict(icon_A_crossed_swords=iconA, icon_B_dragon=iconB, icon_C_clawed_shield=iconC, icon_D_horned_skull=iconD).items():
    open(f'{OUT}/{k}.svg', 'w').write(v)

# ---------------- WALLPAPERS (1920x1080) ----------------
W, H = 1920, 1080
random.seed(4)

def ridge(y0, amp, step, seed, color, jag=1.0):
    r = random.Random(seed); pts = [f'0,{H}']; x = 0; y = y0
    while x <= W + step:
        y = y0 + r.uniform(-amp, amp) * (0.6 + 0.4 * jag)
        pts.append(f'{x:.0f},{y:.0f}'); x += r.uniform(step * .5, step * 1.3)
    pts.append(f'{W},{H}')
    return f'<polygon points="{" ".join(pts)}" fill="{color}"/>'

def embers(n, seed, x0, x1, y0, y1, col):
    r = random.Random(seed); out = []
    for _ in range(n):
        out.append(f'<circle cx="{r.uniform(x0,x1):.0f}" cy="{r.uniform(y0,y1):.0f}" r="{r.uniform(1,3.4):.1f}" fill="{col}" opacity="{r.uniform(.3,1):.2f}"/>')
    return ''.join(out)

def title(x, y, anchor='start', size=110):
    return f'''<g font-family="Cinzel" font-weight="700" text-anchor="{anchor}">
<text x="{x}" y="{y}" font-size="{size}" fill="#000" opacity=".8" filter="url(#glowS)">ADVENTURE</text>
<text x="{x}" y="{y}" font-size="{size}" fill="url(#gold)" stroke="#3a2a10" stroke-width="3" paint-order="stroke">ADVENTURE</text>
<text x="{x}" y="{y+size*0.78}" font-size="{size*0.62}" letter-spacing="{size*0.18}" fill="#000" opacity=".8" filter="url(#glowS)">ROGUE-LIKE</text>
<text x="{x}" y="{y+size*0.78}" font-size="{size*0.62}" letter-spacing="{size*0.18}" fill="url(#gold)" stroke="#3a2a10" stroke-width="2.5" paint-order="stroke">ROGUE-LIKE</text>
</g>'''

def wp(inner, with_title, tpos):
    t = title(*tpos) if with_title else ''
    return f'''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {W} {H}" width="{W}" height="{H}">
<defs>{FILTERS}
<linearGradient id="gold" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#fff1c4"/><stop offset=".45" stop-color="#e2c27a"/><stop offset=".55" stop-color="#b98a3a"/><stop offset="1" stop-color="#e2c27a"/></linearGradient>
<linearGradient id="dark" x1="0" y1="0" x2=".6" y2="1"><stop offset="0" stop-color="#3a2f27"/><stop offset=".4" stop-color="#17120e"/><stop offset="1" stop-color="#050404"/></linearGradient>
<radialGradient id="vig" cx="50%" cy="50%" r="75%"><stop offset=".55" stop-color="#000" stop-opacity="0"/><stop offset="1" stop-color="#000" stop-opacity=".85"/></radialGradient>
</defs>
{inner}
<rect width="{W}" height="{H}" filter="url(#grit)" opacity=".12"/>
<rect width="{W}" height="{H}" fill="url(#vig)"/>
{t}
</svg>'''

# 1: Dragon over the burning ridge, lone hero on a cliff
sky1 = f'''<linearGradient id="sky1" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#0b0908"/><stop offset=".45" stop-color="#3a1208"/><stop offset=".72" stop-color="#b8401a"/><stop offset=".8" stop-color="#ffb35a"/></linearGradient>'''
wp1 = f'''<defs>{sky1}</defs><rect width="{W}" height="{H}" fill="url(#sky1)"/>
<rect width="{W}" height="{H}" filter="url(#fog)" opacity=".35"/>
<circle cx="1180" cy="780" r="420" fill="#ff8a3a" opacity=".35" filter="url(#glowL)"/>
{ridge(800, 60, 90, 1, '#5a1e0c', .8)}
<g filter="url(#rough)">
{place('wyvern', 820, 60, 760, '#ff6a1a', 'filter="url(#glow)" opacity=".8"')}
{place('wyvern', 815, 54, 760, '#ffd27a', 'opacity=".9"')}
{place('wyvern', 820, 60, 760, 'url(#dark)')}
</g>
{ridge(880, 45, 70, 2, '#2a0e07')}
{ridge(950, 30, 60, 3, '#120806')}
<polygon points="0,1080 0,860 180,840 330,872 470,900 560,940 620,1080" fill="#070505"/>
<g filter="url(#rough)">{place('swordwoman', 250, 640, 230, '#ffb35a', 'filter="url(#glowS)" opacity=".8"', True)}{place('swordwoman', 250, 640, 230, '#050404', '', True)}</g>
{embers(160, 9, 500, 1920, 300, 1050, '#ffb35a')}'''

# 2: Night camp, beasts watching from the dark woods
r2 = random.Random(5)
trees_back = ''.join(place('pine-tree', x, 470 + r2.uniform(-40, 30), r2.uniform(260, 360), '#141c18') for x in range(-80, 1980, 120))
trees_front = ''.join(place('pine-tree', x, 360 + r2.uniform(-60, 40), r2.uniform(460, 620), '#070908') for x in [-160, 60, 1380, 1560, 1730])
eyes = ''
for (ex, ey, c) in [(330, 720, '#ff3b1a'), (520, 690, '#ff3b1a'), (1250, 700, '#6fbf3a'), (1480, 740, '#ff3b1a'), (1700, 680, '#e0a8ff'), (180, 780, '#6fbf3a')]:
    eyes += f'<g><ellipse cx="{ex}" cy="{ey}" rx="9" ry="4" fill="{c}" filter="url(#glowS)"/><ellipse cx="{ex+30}" cy="{ey}" rx="9" ry="4" fill="{c}" filter="url(#glowS)"/><ellipse cx="{ex}" cy="{ey}" rx="5" ry="2.4" fill="#fff6d8"/><ellipse cx="{ex+30}" cy="{ey}" rx="5" ry="2.4" fill="#fff6d8"/></g>'
wp2 = f'''<defs><linearGradient id="sky2" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#05080c"/><stop offset=".6" stop-color="#14212a"/><stop offset="1" stop-color="#0b0908"/></linearGradient></defs>
<rect width="{W}" height="{H}" fill="url(#sky2)"/>
<circle cx="1500" cy="200" r="90" fill="#e8f6ff" opacity=".85"/><circle cx="1500" cy="200" r="200" fill="#5fb8ff" opacity=".25" filter="url(#glowL)"/>
{embers(90, 3, 0, 1920, 0, 450, '#e8f6ff')}
{ridge(640, 50, 120, 7, '#0e1519')}
{trees_back}
<defs><linearGradient id="fm" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#fff" stop-opacity="0"/><stop offset=".5" stop-color="#fff"/><stop offset="1" stop-color="#fff" stop-opacity="0"/></linearGradient><mask id="fogm"><rect y="520" width="{W}" height="380" fill="url(#fm)"/></mask></defs>
<rect width="{W}" height="{H}" filter="url(#fog)" opacity=".55" mask="url(#fogm)"/>
<ellipse cx="960" cy="930" rx="900" ry="260" fill="#ff8a3a" opacity=".28" filter="url(#glowL)"/>
<rect y="860" width="{W}" height="220" fill="#0b0908"/>
<ellipse cx="960" cy="900" rx="520" ry="80" fill="#3a1a0c" opacity=".8" filter="url(#glow)"/>
{trees_front}
{eyes}
<circle cx="960" cy="830" r="160" fill="#ffb35a" opacity=".45" filter="url(#glowL)"/>
<g filter="url(#rough)">{place('campfire', 880, 755, 170, '#ff6a1a', 'filter="url(#glow)"')}{place('campfire', 880, 755, 170, '#e2571b')}{place('campfire', 892, 775, 146, '#ffd27a', 'opacity=".75"')}</g>
<g filter="url(#rough)">{place('meditation', 1050, 735, 175, '#ff8a3a', 'filter="url(#glowS)" opacity=".7"')}{place('meditation', 1050, 735, 175, '#060404')}</g>
{embers(80, 4, 840, 1080, 420, 800, '#ffb35a')}'''

# 3: Bestiary lineup — the creatures you will face, each in its family glow
lineup = [('orc-head', '#c0392b'), ('troll', '#6fbf3a'), ('wolf-head', '#e2571b'), ('dragon-head', '#ff6a1a'), ('horned-skull', '#7a1fb0'), ('minotaur', '#e2571b'), ('goblin-head', '#c0392b')]
liner = ''
for i, (n, c) in enumerate(lineup):
    big = i == 3
    s = 330 if big else 230 - abs(i - 3) * 8
    cx = 960 + (i - 3) * 262; y = 470 - s * .5 + (0 if big else 40)
    liner += f'<ellipse cx="{cx}" cy="{y+s*.55}" rx="{s*.5}" ry="{s*.5}" fill="{c}" opacity=".35" filter="url(#glowL)"/>'
    liner += f'<g filter="url(#rough)">{place(n, cx-s/2, y, s, c, chr(32)+"filter=\"url(#glow)\" opacity=\".9\"")}{place(n, cx-s/2-4, y-5, s, "#ffd27a", chr(32)+"opacity=\".55\"")}{place(n, cx-s/2, y, s, "url(#dark)")}</g>'
wp3 = f'''<defs><linearGradient id="sky3" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#0b0908"/><stop offset=".6" stop-color="#1d1713"/><stop offset="1" stop-color="#0b0908"/></linearGradient></defs>
<rect width="{W}" height="{H}" fill="url(#sky3)"/>
<rect width="{W}" height="{H}" filter="url(#fog)" opacity=".3"/>
{liner}
<rect y="760" width="{W}" height="320" fill="#0b0908" opacity=".85"/>
<line x1="260" y1="762" x2="1660" y2="762" stroke="#6b5326" stroke-width="3"/>
{embers(120, 11, 0, 1920, 100, 820, '#ffb35a')}'''

for name, inner, tpos in [('wallpaper_1_dragon_ridge', wp1, (90, 200)), ('wallpaper_2_night_camp', wp2, (960, 170, 'middle')), ('wallpaper_3_bestiary', wp3, (960, 900, 'middle', 110))]:
    open(f'{OUT}/{name}.svg', 'w').write(wp(inner, True, tpos))
    open(f'{OUT}/{name}_notext.svg', 'w').write(wp(inner, False, tpos))
print(sorted(os.listdir(OUT)))
