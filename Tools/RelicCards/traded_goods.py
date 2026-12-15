# Card art for the Capybara Caravan's Traded Goods: the same frame, banner and text panel as the relic cards
# (Art/RelicCards), but each good lies on a riverbed, dredged up from the bottom of the stream.
#   python3 Tools/RelicCards/traded_goods.py   (writes Art/RelicCards/22-29_*.svg and Assets/Resources/RelicCards/tg_*.png)
import os, re, subprocess, sys, textwrap

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
sys.path.insert(0, ROOT)
SVG_DIR = os.path.join(ROOT, "Art", "RelicCards")
PNG_DIR = os.path.join(ROOT, "Assets", "Resources", "RelicCards")
FONT = "Georgia, 'Times New Roman', serif"

# the 8 goods (id, title, cost, effect), in the same words as RulebookDatabase.BuildCapybaraTradedGoodsDeck8
src = open(os.path.join(ROOT, "Assets", "Scripts", "Model", "RulebookDatabase.cs"), encoding="utf-8").read()
GOODS = []
for m in re.finditer(r'Id = "(tg_[a-z_]+)", DeckName = "Traded Goods", Title = "([^"]+)".*?any: (\d)\).*?EffectText = "([^"]+)"', src):
    GOODS.append(m.groups())
assert len(GOODS) == 8, GOODS

DEFS = """<defs>
<linearGradient id="sky" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#d9ecd0"/><stop offset="1" stop-color="#8fb98a"/></linearGradient>
<linearGradient id="surface" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#a8dcd6"/><stop offset="1" stop-color="#5fa6ab"/></linearGradient>
<linearGradient id="deep" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#3f8f97"/><stop offset="0.55" stop-color="#2c6b73"/><stop offset="1" stop-color="#1d4a50"/></linearGradient>
<linearGradient id="bed" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#8a7350"/><stop offset="1" stop-color="#5a4630"/></linearGradient>
<linearGradient id="ray" x1="0" y1="0" x2="0.3" y2="1"><stop offset="0" stop-color="#e8fff8" stop-opacity="0.45"/><stop offset="1" stop-color="#e8fff8" stop-opacity="0"/></linearGradient>
<linearGradient id="wood" x1="0" y1="0" x2="1" y2="0"><stop offset="0" stop-color="#7a4c25"/><stop offset="0.5" stop-color="#b07a43"/><stop offset="1" stop-color="#6e4421"/></linearGradient>
<linearGradient id="rust" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#c97b3c"/><stop offset="0.5" stop-color="#8f4a22"/><stop offset="1" stop-color="#5c2e16"/></linearGradient>
<linearGradient id="iron" x1="0" y1="0" x2="1" y2="0"><stop offset="0" stop-color="#4e5459"/><stop offset="0.5" stop-color="#9aa2a8"/><stop offset="1" stop-color="#4a4f54"/></linearGradient>
<linearGradient id="silver" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#f4f6f8"/><stop offset="0.45" stop-color="#b9c2c9"/><stop offset="1" stop-color="#6f7a82"/></linearGradient>
<linearGradient id="copper" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#f0a878"/><stop offset="0.5" stop-color="#b8653a"/><stop offset="1" stop-color="#6e3a1e"/></linearGradient>
<linearGradient id="verdigris" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#7fc4a6"/><stop offset="1" stop-color="#3f8a6c"/></linearGradient>
<linearGradient id="clay" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#d79a6a"/><stop offset="0.5" stop-color="#b2703f"/><stop offset="1" stop-color="#7d4a25"/></linearGradient>
<linearGradient id="gold" x1="0" y1="0" x2="1" y2="0"><stop offset="0" stop-color="#b8862a"/><stop offset="0.45" stop-color="#f5d36a"/><stop offset="1" stop-color="#a5741f"/></linearGradient>
<linearGradient id="panel" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#e9dcc0"/><stop offset="1" stop-color="#d4c29d"/></linearGradient>
<radialGradient id="glow" cx="0.5" cy="0.5" r="0.5"><stop offset="0" stop-color="#d8fff4" stop-opacity="0.55"/><stop offset="1" stop-color="#d8fff4" stop-opacity="0"/></radialGradient>
<radialGradient id="vignette" cx="0.5" cy="0.45" r="0.7"><stop offset="0.6" stop-color="#000" stop-opacity="0"/><stop offset="1" stop-color="#0a1c1e" stop-opacity="0.55"/></radialGradient>
<clipPath id="art"><rect x="40" y="40" width="670" height="520" rx="18"/></clipPath>
<g id="leaf"><path d="M0 0 Q6 -9 14 0 Q6 9 0 0Z"/></g>
</defs>"""

# the stream: a far bank and sky at the top, the water line, then the murky water down to a pebbly riverbed
RIVER = """
<rect x="40" y="40" width="670" height="520" fill="url(#deep)"/>
<rect x="40" y="40" width="670" height="110" fill="url(#sky)"/>
<g fill="#4f7446"><ellipse cx="110" cy="120" rx="120" ry="60"/><ellipse cx="330" cy="128" rx="140" ry="44"/><ellipse cx="610" cy="112" rx="150" ry="64"/></g>
<g fill="#3a5b36"><ellipse cx="40" cy="96" rx="80" ry="70"/><ellipse cx="720" cy="86" rx="90" ry="80"/></g>
<path d="M40 140 Q200 128 375 138 Q560 128 710 142 L710 162 L40 162Z" fill="#6b5236"/>
<rect x="40" y="152" width="670" height="40" fill="url(#surface)"/>
<g stroke="#e6fbf6" stroke-width="3" fill="none" opacity="0.8"><path d="M70 160 Q100 154 130 160"/><path d="M250 166 Q290 158 330 166"/><path d="M470 158 Q510 152 550 158"/><path d="M600 170 Q630 164 660 170"/></g>
<polygon points="200,190 260,190 380,560 250,560" fill="url(#ray)"/>
<polygon points="430,190 470,190 600,560 520,560" fill="url(#ray)" opacity="0.7"/>
<polygon points="90,190 115,190 170,560 120,560" fill="url(#ray)" opacity="0.5"/>
<g stroke="#5c8a3a" stroke-width="5" fill="none" stroke-linecap="round" opacity="0.9">
<path d="M70 520 Q60 420 85 330 Q95 280 80 230"/><path d="M100 525 Q110 440 95 360"/><path d="M650 520 Q665 430 640 340 Q630 290 650 240"/><path d="M620 525 Q610 450 628 380"/></g>
<g fill="#6aa046" opacity="0.9"><use href="#leaf" transform="translate(84,300) rotate(-80) scale(2)"/><use href="#leaf" transform="translate(95,380) rotate(-110) scale(1.8)"/><use href="#leaf" transform="translate(642,310) rotate(-100) scale(2)"/><use href="#leaf" transform="translate(628,400) rotate(-70) scale(1.8)"/></g>
<g fill="#2e5a5e" opacity="0.6"><path d="M560 300 q22 -10 44 0 q-22 10 -44 0Z"/><path d="M590 296 l14 -8 l0 16Z"/><path d="M150 250 q16 -7 32 0 q-16 7 -32 0Z"/><path d="M172 247 l10 -6 l0 12Z"/></g>
<path d="M40 470 Q160 440 300 458 Q440 438 560 452 Q650 446 710 462 L710 560 L40 560Z" fill="url(#bed)"/>
<g fill="#a08a66"><ellipse cx="120" cy="500" rx="26" ry="12"/><ellipse cx="210" cy="530" rx="18" ry="9"/><ellipse cx="560" cy="505" rx="30" ry="13"/><ellipse cx="640" cy="535" rx="20" ry="9"/><ellipse cx="470" cy="540" rx="14" ry="7"/></g>
<g fill="#7c6a4c"><ellipse cx="160" cy="485" rx="14" ry="7"/><ellipse cx="610" cy="480" rx="16" ry="8"/><ellipse cx="330" cy="545" rx="22" ry="8"/></g>
<ellipse cx="375" cy="330" rx="230" ry="200" fill="url(#glow)"/>
<ellipse cx="375" cy="478" rx="190" ry="20" fill="#3a2c1c" opacity="0.55"/>
"""
BUBBLES = """<g fill="none" stroke="#e6fbf6" stroke-width="2.5" opacity="0.85"><circle cx="300" cy="250" r="7"/><circle cx="318" cy="222" r="5"/><circle cx="306" cy="200" r="4"/>
<circle cx="470" cy="270" r="6"/><circle cx="460" cy="240" r="4"/><circle cx="480" cy="215" r="3"/><circle cx="395" cy="230" r="3"/></g>
<g fill="#e6fbf6" opacity="0.5"><circle cx="298" cy="248" r="2"/><circle cx="468" cy="268" r="2"/></g>
<path d="M260 470 Q300 455 330 470" stroke="#bfa47a" stroke-width="4" fill="none" opacity="0.8"/><path d="M430 474 Q470 458 505 474" stroke="#bfa47a" stroke-width="4" fill="none" opacity="0.8"/>"""

ITEMS = {
"tg_rusty_shovel": """
<g transform="rotate(-28 375 360)">
<rect x="362" y="170" width="26" height="250" rx="10" fill="url(#wood)"/>
<rect x="340" y="160" width="70" height="22" rx="10" fill="url(#wood)"/>
<rect x="358" y="410" width="34" height="26" rx="4" fill="url(#iron)"/>
<path d="M310 430 L440 430 Q446 520 375 560 Q304 520 310 430Z" fill="url(#rust)" stroke="#4a2410" stroke-width="5"/>
<g fill="#5c2e16" opacity="0.8"><circle cx="350" cy="470" r="9"/><circle cx="400" cy="500" r="7"/><circle cx="380" cy="450" r="5"/><circle cx="415" cy="460" r="4"/></g>
<path d="M330 445 Q340 500 370 535" stroke="#e0a066" stroke-width="4" fill="none" opacity="0.6"/>
</g>""",
"tg_clay_edict": """
<path d="M250 230 L500 215 L515 455 L265 470Z" fill="url(#clay)" stroke="#5a3218" stroke-width="6"/>
<path d="M262 242 L490 228 L502 442 L276 456Z" fill="none" stroke="#e8b48a" stroke-width="3" opacity="0.6"/>
<g stroke="#6e3e1c" stroke-width="5" stroke-linecap="round">
<path d="M290 280 L460 270"/><path d="M292 312 L430 304"/><path d="M294 344 L470 334"/><path d="M296 376 L410 370"/><path d="M298 408 L450 398"/></g>
<g fill="#6e3e1c"><path d="M440 300 l10 -10 l10 10 l-10 10Z"/><path d="M425 368 l8 -8 l8 8 l-8 8Z"/></g>
<path d="M455 445 L490 448 L495 475 L470 470Z" fill="#5a3218"/>
<circle cx="300" cy="440" r="30" fill="#9b2f24" stroke="#6b1d16" stroke-width="5"/>
<path d="M286 440 Q300 422 314 440 Q300 458 286 440Z" fill="#c9503e"/>
<g stroke="#5c8a3a" stroke-width="4" fill="none"><path d="M500 250 Q530 270 520 310"/></g>""",
"tg_prayer_beads": """
<g fill="none" stroke="#5a3a1e" stroke-width="3"><ellipse cx="375" cy="330" rx="120" ry="100"/></g>
""" + "".join(
    f'<circle cx="{375 + 120 * __import__("math").cos(a * 0.2618):.1f}" cy="{330 + 100 * __import__("math").sin(a * 0.2618):.1f}" r="15" fill="{"url(#gold)" if a % 6 == 3 else "url(#wood)"}" stroke="#4a2c14" stroke-width="2"/>'
    for a in range(24)) + """
<g fill="#f6e7c0" opacity="0.7">""" + "".join(
    f'<circle cx="{371 + 120 * __import__("math").cos(a * 0.2618):.1f}" cy="{325 + 100 * __import__("math").sin(a * 0.2618):.1f}" r="4"/>' for a in range(24)) + """</g>
<path d="M375 430 L375 470" stroke="#5a3a1e" stroke-width="4"/>
<circle cx="375" cy="470" r="18" fill="url(#gold)" stroke="#7a5416" stroke-width="3"/>
<path d="M360 486 L352 540 M368 488 L366 545 M375 488 L375 548 M382 488 L384 545 M390 486 L398 540" stroke="#9b2f24" stroke-width="5" stroke-linecap="round"/>""",
"tg_silver_spoon": """
<g transform="rotate(-35 375 340)">
<ellipse cx="375" cy="230" rx="62" ry="90" fill="url(#silver)" stroke="#525c63" stroke-width="5"/>
<ellipse cx="370" cy="222" rx="40" ry="62" fill="#8d979e" opacity="0.6"/>
<ellipse cx="352" cy="196" rx="12" ry="26" fill="#ffffff" opacity="0.8"/>
<path d="M362 315 Q358 400 352 470 Q350 500 375 505 Q400 500 398 470 Q392 400 388 315Z" fill="url(#silver)" stroke="#525c63" stroke-width="5"/>
<ellipse cx="375" cy="480" rx="20" ry="14" fill="url(#gold)" stroke="#7a5416" stroke-width="3"/>
<path d="M372 340 L370 440" stroke="#ffffff" stroke-width="4" opacity="0.7"/>
</g>""",
"tg_copper_figurine": """
<rect x="300" y="430" width="150" height="40" rx="6" fill="url(#copper)" stroke="#4a2410" stroke-width="5"/>
<rect x="318" y="412" width="114" height="24" rx="6" fill="url(#copper)" stroke="#4a2410" stroke-width="4"/>
<ellipse cx="380" cy="350" rx="95" ry="62" fill="url(#copper)" stroke="#4a2410" stroke-width="5"/>
<rect x="272" y="268" width="84" height="80" rx="22" fill="url(#copper)" stroke="#4a2410" stroke-width="5"/>
<rect x="254" y="300" width="50" height="40" rx="14" fill="url(#copper)" stroke="#4a2410" stroke-width="5"/>
<g fill="#4a2410"><rect x="290" y="292" width="20" height="5" rx="2"/><circle cx="264" cy="318" r="4"/></g>
<circle cx="326" cy="264" r="12" fill="url(#copper)" stroke="#4a2410" stroke-width="4"/>
<g fill="url(#copper)" stroke="#4a2410" stroke-width="4"><rect x="318" y="392" width="26" height="26" rx="6"/><rect x="420" y="392" width="26" height="26" rx="6"/></g>
<g fill="url(#verdigris)" opacity="0.85"><path d="M420 320 q20 -6 30 12 q-14 16 -30 4Z"/><path d="M290 330 q10 -4 16 8 q-8 8 -16 2Z"/><path d="M330 440 q24 -6 40 8 q-20 12 -40 2Z"/></g>
<path d="M330 312 Q370 300 420 312" stroke="#f6c39a" stroke-width="5" fill="none" opacity="0.7"/>""",
"tg_broken_pickaxe": """
<g transform="rotate(20 375 360)">
<rect x="362" y="240" width="26" height="270" rx="10" fill="url(#wood)"/>
<path d="M375 250 L360 285 L392 300" stroke="#4a2c14" stroke-width="3" fill="none"/>
<path d="M240 238 Q310 200 375 218 L375 262 Q320 252 262 268Z" fill="url(#iron)" stroke="#2e3236" stroke-width="5"/>
<path d="M375 218 L420 222 L436 210 L428 240 L444 250 L375 262Z" fill="url(#iron)" stroke="#2e3236" stroke-width="5"/>
<path d="M240 238 L232 270 L262 268" fill="#7c858b" stroke="#2e3236" stroke-width="4"/>
</g>
<path d="M470 462 L500 442 L520 470 L492 478Z" fill="url(#iron)" stroke="#2e3236" stroke-width="4"/>
<path d="M528 480 L548 468 L556 486Z" fill="#7c858b" stroke="#2e3236" stroke-width="3"/>
<g fill="#8f4a22" opacity="0.7"><circle cx="300" cy="240" r="6"/><circle cx="330" cy="226" r="4"/></g>""",
"tg_horse_hair_brush": """
<g transform="rotate(-12 375 340)">
<path d="M250 250 Q375 210 500 250 L500 320 Q375 300 250 320Z" fill="url(#wood)" stroke="#4a2c14" stroke-width="5"/>
<path d="M270 262 Q375 230 480 262" stroke="#d09a5e" stroke-width="4" fill="none" opacity="0.7"/>
<rect x="300" y="270" width="150" height="18" rx="6" fill="url(#gold)" stroke="#7a5416" stroke-width="3"/>
<g stroke="#2a1d14" stroke-width="5" stroke-linecap="round">""" + "".join(
    f'<path d="M{262 + i * 12} 322 Q{258 + i * 12 + (i % 3 - 1) * 4} 380 {255 + i * 12 + (i % 5 - 2) * 3} 430"/>' for i in range(20)) + """</g>
<g stroke="#5a4232" stroke-width="3" stroke-linecap="round" opacity="0.9">""" + "".join(
    f'<path d="M{268 + i * 12} 322 Q{266 + i * 12} 380 {264 + i * 12 + (i % 3 - 1) * 4} 424"/>' for i in range(19)) + """</g>
</g>""",
"tg_salve": """
<path d="M290 300 Q285 460 330 475 L420 475 Q465 460 460 300Z" fill="url(#clay)" stroke="#5a3218" stroke-width="6"/>
<path d="M300 340 Q375 360 450 340" stroke="#6e3e1c" stroke-width="5" fill="none"/>
<path d="M305 400 Q375 420 446 400" stroke="#e8b48a" stroke-width="4" fill="none" opacity="0.7"/>
<rect x="282" y="276" width="186" height="34" rx="12" fill="#8a5a32" stroke="#5a3218" stroke-width="5"/>
<path d="M300 280 Q340 250 375 262 Q410 240 450 280Z" fill="#6fbf6a" stroke="#3a7a36" stroke-width="4"/>
<g fill="#a6e09a"><circle cx="350" cy="266" r="6"/><circle cx="405" cy="262" r="5"/></g>
<g transform="translate(470,240) rotate(30)"><ellipse cx="0" cy="0" rx="70" ry="22" fill="#8a5a32" stroke="#5a3218" stroke-width="5"/><ellipse cx="0" cy="-5" rx="54" ry="12" fill="#a87448"/></g>
<g fill="#5d9a34"><use href="#leaf" transform="translate(330,380) rotate(-20) scale(2.4)"/><use href="#leaf" transform="translate(372,386) rotate(200) scale(2.2)"/></g>""",
}

def esc(t): return t.replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;")

def card(gid, title, cost, effect):
    effect = re.sub(r"^Cost: [^.]*\.\s*", "", effect)
    equip = title.startswith("Equipment - ")
    name = title.replace("Equipment - ", "")
    lines = textwrap.wrap(effect, 40)
    size = 26 if len(lines) <= 5 else 23
    lh = 34 if size == 26 else 30
    y0 = 790 - (len(lines) - 4) * lh // 2 if len(lines) > 4 else 790
    body = "".join(f'<text x="375" y="{y0 + i * lh}" text-anchor="middle" font-size="{size}">{esc(l)}</text>' for i, l in enumerate(lines))
    return f"""<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 750 1050" width="750" height="1050">
{DEFS}
<rect width="750" height="1050" rx="36" fill="#3b2a1a"/>
<rect x="14" y="14" width="722" height="1022" rx="28" fill="#6b4a2b"/>
<rect x="24" y="24" width="702" height="1002" rx="24" fill="none" stroke="#c9a85c" stroke-width="3"/>
<g clip-path="url(#art)">{RIVER}{ITEMS[gid]}{BUBBLES}<rect x="40" y="40" width="670" height="520" fill="url(#vignette)"/></g>
<rect x="40" y="40" width="670" height="520" rx="18" fill="none" stroke="#c9a85c" stroke-width="4"/>
<rect x="56" y="56" width="100" height="108" rx="14" fill="#3b2a1a" opacity="0.9" stroke="#c9a85c" stroke-width="3"/><text x="106" y="86" text-anchor="middle" font-family="{FONT}" font-size="22" font-weight="bold" fill="#f3e6c4">COST</text><circle cx="106" cy="118" r="16" fill="#3f8f97" stroke="#a8dcd6" stroke-width="2"/><text x="106" y="125" text-anchor="middle" font-family="{FONT}" font-size="20" font-weight="bold" fill="#fff">{cost}</text><text x="106" y="152" text-anchor="middle" font-family="{FONT}" font-size="14" fill="#d9ccaa">Any</text>
{('<rect x="560" y="60" width="136" height="34" rx="10" fill="#3b2a1a" opacity="0.9" stroke="#c9a85c" stroke-width="2"/><text x="628" y="84" text-anchor="middle" font-family="' + FONT + '" font-size="18" font-weight="bold" fill="#f3e6c4">Equipment</text>') if equip else ''}
<path d="M50 580 L700 580 L715 620 L700 660 L50 660 L35 620Z" fill="#2f5357" stroke="#c9a85c" stroke-width="3"/>
<text x="375" y="633" text-anchor="middle" font-family="{FONT}" font-size="40" font-weight="bold" fill="#f3e6c4" letter-spacing="1">{esc(name)}</text>
<rect x="50" y="680" width="650" height="270" rx="16" fill="url(#panel)" stroke="#8a6a3a" stroke-width="3"/>
<g font-family="{FONT}" fill="#2b1d10"><text x="375" y="725" text-anchor="middle" font-size="30" font-weight="bold">Effect:</text>{body}</g>
<text x="375" y="995" text-anchor="middle" font-family="{FONT}" font-size="18" font-style="italic" fill="#a8dcd6">Traded Good, dredged from the river</text>
</svg>
"""

for n, (gid, title, cost, effect) in enumerate(GOODS):
    svg = os.path.join(SVG_DIR, f"{22 + n}_{gid}.svg")
    open(svg, "w", encoding="utf-8").write(card(gid, title, cost, effect))
    subprocess.run(["rsvg-convert", "-w", "750", "-h", "1050", svg, "-o", os.path.join(PNG_DIR, gid + ".png")], check=True)
    print("wrote", gid)
