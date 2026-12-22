# Card art for the Carnivorous Queen's Mutations (each a piece of her body, hanging in the Chrysalis's silk) and the
# Toadstool Apothecaries' potions (a bottle on the brewing bench), in the same frame as the relic cards; plus the
# HUD box that shows the Toads' Foraging Bag (like the Purgatory and Cauldron boxes).
#   python3 Tools/RelicCards/queen_and_toads.py
#   (writes Art/RelicCards/mut_*.svg, potion_*.svg and Assets/Resources/RelicCards/mut_*.png, potion_*.png,
#    Assets/Resources/UIToolkit/Textures/foraging_box.png)
import os, re, subprocess, sys, textwrap, random

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
SVG_DIR = os.path.join(ROOT, "Art", "RelicCards")
PNG_DIR = os.path.join(ROOT, "Assets", "Resources", "RelicCards")
TEX_DIR = os.path.join(ROOT, "Assets", "Resources", "UIToolkit", "Textures")
FONT = "Georgia, 'Times New Roman', serif"
os.makedirs(SVG_DIR, exist_ok=True)

src = open(os.path.join(ROOT, "Assets", "Scripts", "Model", "RulebookDatabase.cs"), encoding="utf-8").read()
MUTS = re.findall(r'Id = "(mut_[a-z_]+)", Name = "([^"]+)".*?EffectText = "([^"]+)"', src)
assert len(MUTS) == 6, MUTS   # Fervor, Thoracic Hinges, Membranous Wings, Abdomen, Scaphism, Carapace
toads = open(os.path.join(ROOT, "Assets", "Scripts", "Engine", "CrittersGameEngine.Toads.cs"), encoding="utf-8").read()
def potion_text(k):
    m = re.search(r'case "%s": return "([^"]+)"' % k, toads)
    return m.group(1) if m else re.search(r'default: return "([^"]+)"', toads).group(1)
POTIONS = [("ooze", "Toxic Ooze", 2), ("tonic", "Tonic", 1), ("white_rot", "White Rot", 1)]

DEFS = """<defs>
<radialGradient id="hive" cx="0.5" cy="0.45" r="0.75"><stop offset="0" stop-color="#6b5a24"/><stop offset="0.55" stop-color="#3a3016"/><stop offset="1" stop-color="#17130a"/></radialGradient>
<radialGradient id="hiveglow" cx="0.5" cy="0.5" r="0.5"><stop offset="0" stop-color="#f6e08a" stop-opacity="0.55"/><stop offset="1" stop-color="#f6e08a" stop-opacity="0"/></radialGradient>
<linearGradient id="chitin" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#8fae55"/><stop offset="0.45" stop-color="#4f6b2e"/><stop offset="1" stop-color="#22300f"/></linearGradient>
<linearGradient id="chitin2" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#6e8f3e"/><stop offset="1" stop-color="#2c3c14"/></linearGradient>
<linearGradient id="band" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#f0d860"/><stop offset="1" stop-color="#9c8524"/></linearGradient>
<linearGradient id="bone" x1="0" y1="0" x2="1" y2="0"><stop offset="0" stop-color="#fff8e6"/><stop offset="1" stop-color="#bfb498"/></linearGradient>
<linearGradient id="wing" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#e8f6ff" stop-opacity="0.75"/><stop offset="0.6" stop-color="#b9d8c8" stop-opacity="0.45"/><stop offset="1" stop-color="#8fae55" stop-opacity="0.35"/></linearGradient>
<linearGradient id="honey" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#ffd25a"/><stop offset="1" stop-color="#c47a10"/></linearGradient>
<linearGradient id="silk" x1="0" y1="0" x2="1" y2="0"><stop offset="0" stop-color="#d9d2c0"/><stop offset="0.5" stop-color="#fffaf0"/><stop offset="1" stop-color="#cfc7b3"/></linearGradient>
<linearGradient id="panel" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#e9dcc0"/><stop offset="1" stop-color="#d4c29d"/></linearGradient>
<linearGradient id="bench" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#8a5e34"/><stop offset="1" stop-color="#4e331a"/></linearGradient>
<radialGradient id="den" cx="0.5" cy="0.4" r="0.8"><stop offset="0" stop-color="#3d5a3a"/><stop offset="0.6" stop-color="#22351f"/><stop offset="1" stop-color="#0e170c"/></radialGradient>
<radialGradient id="lamp" cx="0.5" cy="0.5" r="0.5"><stop offset="0" stop-color="#ffe7a0" stop-opacity="0.6"/><stop offset="1" stop-color="#ffe7a0" stop-opacity="0"/></radialGradient>
<linearGradient id="glass" x1="0" y1="0" x2="1" y2="0"><stop offset="0" stop-color="#ffffff" stop-opacity="0.35"/><stop offset="0.3" stop-color="#ffffff" stop-opacity="0.05"/><stop offset="0.85" stop-color="#ffffff" stop-opacity="0.12"/><stop offset="1" stop-color="#ffffff" stop-opacity="0.3"/></linearGradient>
<linearGradient id="cork" x1="0" y1="0" x2="1" y2="0"><stop offset="0" stop-color="#9a6c3c"/><stop offset="0.5" stop-color="#d2a26a"/><stop offset="1" stop-color="#8a5e30"/></linearGradient>
<radialGradient id="vignette" cx="0.5" cy="0.45" r="0.7"><stop offset="0.6" stop-color="#000" stop-opacity="0"/><stop offset="1" stop-color="#000" stop-opacity="0.6"/></radialGradient>
<clipPath id="art"><rect x="40" y="40" width="670" height="520" rx="18"/></clipPath>
</defs>"""

def honeycomb():
    out = []
    r = 34
    for row in range(10):
        for col in range(13):
            cx = 40 + col * r * 1.5
            cy = 40 + row * r * 1.732 + (r * 0.866 if col % 2 else 0)
            pts = " ".join(f"{cx + r * 0.92 * c:.1f},{cy + r * 0.92 * s:.1f}" for c, s in [(1, 0), (0.5, 0.866), (-0.5, 0.866), (-1, 0), (-0.5, -0.866), (0.5, -0.866)])
            out.append(f'<polygon points="{pts}"/>')
    return '<g fill="none" stroke="#c9b23a" stroke-width="2" opacity="0.18">' + "".join(out) + "</g>"

HIVE = f"""<rect x="40" y="40" width="670" height="520" fill="url(#hive)"/>{honeycomb()}
<g stroke="#ede6d6" stroke-width="2" fill="none" opacity="0.45">
<path d="M40 90 Q200 150 375 120 Q560 90 710 160"/><path d="M60 40 Q120 250 70 560"/><path d="M690 40 Q630 260 700 560"/>
<path d="M40 470 Q220 430 375 500 Q540 560 710 480"/><path d="M200 40 Q260 90 240 160"/><path d="M560 40 Q520 100 560 170"/></g>
<ellipse cx="375" cy="300" rx="260" ry="220" fill="url(#hiveglow)"/>
<ellipse cx="375" cy="505" rx="200" ry="22" fill="#0d0a04" opacity="0.55"/>"""

MUT_ART = {
"mut_fervor": """
<g stroke="#ede6d6" stroke-width="3" fill="none" opacity="0.7"><path d="M300 40 Q310 120 330 170"/><path d="M450 40 Q440 120 420 170"/><path d="M540 40 Q545 200 560 250"/></g>
<g transform="translate(375 330)">
<ellipse cx="0" cy="0" rx="118" ry="175" fill="url(#silk)" stroke="#8a8270" stroke-width="6"/>
<g stroke="#b8ae96" stroke-width="3" fill="none" opacity="0.8"><path d="M-110 -60 Q0 -20 110 -70"/><path d="M-116 10 Q0 50 116 0"/><path d="M-100 80 Q0 120 100 75"/><path d="M-70 -130 Q0 -105 70 -135"/></g>
<ellipse cx="0" cy="10" rx="62" ry="96" fill="url(#honey)" opacity="0.85"/>
<g stroke="#ffef9a" stroke-width="5" fill="none" stroke-linecap="round"><path d="M0 -80 Q-20 -30 0 10 Q20 50 0 95"/><path d="M0 -20 Q-40 0 -50 40"/><path d="M0 30 Q40 50 48 80"/></g>
<circle cx="0" cy="10" r="26" fill="#fff4c0" opacity="0.9"/>
<ellipse cx="0" cy="10" rx="140" ry="200" fill="none" stroke="#ffd25a" stroke-width="4" opacity="0.45"/>
<ellipse cx="0" cy="10" rx="165" ry="228" fill="none" stroke="#ffd25a" stroke-width="3" opacity="0.25"/>
</g>
<g transform="translate(560 330) scale(0.45)">
<ellipse cx="0" cy="0" rx="118" ry="175" fill="url(#silk)" stroke="#8a8270" stroke-width="8"/>
<ellipse cx="0" cy="10" rx="62" ry="96" fill="url(#honey)" opacity="0.6"/></g>
<g fill="#5a3a12"><ellipse cx="160" cy="470" rx="30" ry="14"/><ellipse cx="205" cy="485" rx="22" ry="11"/><path d="M150 470 l-12 -24 l20 8Z" fill="#7d8a90"/><path d="M200 484 l8 -22 l10 18Z" fill="#c9a24a"/></g>""",
"_old_serrated_claws": """
<g transform="translate(375 300)">
<path d="M-150 170 Q-170 40 -90 -60 Q-10 -150 120 -170 Q60 -120 30 -60 Q0 0 -40 60 Q-70 110 -60 170Z" fill="url(#chitin)" stroke="#1a240b" stroke-width="7"/>
<path d="M120 -170 Q40 -100 -5 -20" stroke="#bcd690" stroke-width="5" fill="none" opacity="0.6"/>
<g fill="url(#bone)" stroke="#5a5040" stroke-width="3">
<path d="M70 -128 l30 6 l-26 18Z"/><path d="M42 -92 l32 4 l-24 20Z"/><path d="M18 -52 l32 2 l-22 22Z"/><path d="M-4 -12 l32 0 l-20 24Z"/><path d="M-26 28 l30 -2 l-16 26Z"/><path d="M-46 70 l30 -4 l-14 26Z"/></g>
<path d="M-150 170 Q-120 130 -60 170" fill="#2c3c14" stroke="#1a240b" stroke-width="6"/>
<ellipse cx="-104" cy="190" rx="70" ry="22" fill="#4f6b2e" stroke="#1a240b" stroke-width="6"/>
<g fill="#7d1f21" opacity="0.9"><circle cx="96" cy="-150" r="7"/><path d="M96 -143 q4 22 -2 34 q-6 -12 2 -34Z"/></g>
</g>""",
"mut_membranous_wings": """
<g transform="translate(375 300)">
<g transform="rotate(-18)">
<path d="M-10 0 Q-120 -190 -300 -150 Q-310 -60 -10 20Z" fill="url(#wing)" stroke="#e8f6ff" stroke-width="4"/>
<g stroke="#3a4a24" stroke-width="3" fill="none" opacity="0.75"><path d="M-10 5 Q-150 -100 -290 -140"/><path d="M-60 -10 Q-150 -40 -260 -60"/><path d="M-90 -60 Q-140 -110 -200 -165"/><path d="M-160 -60 Q-190 -100 -240 -110"/><path d="M-120 -30 Q-170 -10 -230 -20"/></g></g>
<g transform="rotate(18)">
<path d="M10 0 Q120 -190 300 -150 Q310 -60 10 20Z" fill="url(#wing)" stroke="#e8f6ff" stroke-width="4"/>
<g stroke="#3a4a24" stroke-width="3" fill="none" opacity="0.75"><path d="M10 5 Q150 -100 290 -140"/><path d="M60 -10 Q150 -40 260 -60"/><path d="M90 -60 Q140 -110 200 -165"/><path d="M160 -60 Q190 -100 240 -110"/><path d="M120 -30 Q170 -10 230 -20"/></g></g>
<g transform="rotate(-6)"><path d="M-10 30 Q-110 90 -250 70 Q-200 20 -10 40Z" fill="url(#wing)" stroke="#e8f6ff" stroke-width="3" opacity="0.85"/></g>
<g transform="rotate(6)"><path d="M10 30 Q110 90 250 70 Q200 20 10 40Z" fill="url(#wing)" stroke="#e8f6ff" stroke-width="3" opacity="0.85"/></g>
<ellipse cx="0" cy="20" rx="34" ry="60" fill="url(#chitin)" stroke="#1a240b" stroke-width="6"/>
<g fill="#c9b23a"><rect x="-30" y="30" width="60" height="9" rx="4"/><rect x="-26" y="54" width="52" height="8" rx="4"/></g>
<g fill="#ffffff" opacity="0.7"><circle cx="-180" cy="-120" r="5"/><circle cx="210" cy="-100" r="4"/><circle cx="150" cy="-150" r="3"/></g>
</g>""",
"mut_mandibles": """
<g transform="translate(375 290)">
<ellipse cx="0" cy="-70" rx="120" ry="90" fill="url(#chitin)" stroke="#1a240b" stroke-width="7"/>
<g fill="#7d1f21" stroke="#2a0a0a" stroke-width="3"><ellipse cx="-56" cy="-96" rx="26" ry="20"/><ellipse cx="56" cy="-96" rx="26" ry="20"/></g>
<g fill="#ff8a6a" opacity="0.8"><circle cx="-64" cy="-102" r="7"/><circle cx="48" cy="-102" r="7"/></g>
<path d="M-60 -10 Q-170 40 -150 170 Q-110 120 -70 110 Q-20 100 -10 60 Q-30 30 -60 -10Z" fill="url(#bone)" stroke="#5a5040" stroke-width="6"/>
<path d="M60 -10 Q170 40 150 170 Q110 120 70 110 Q20 100 10 60 Q30 30 60 -10Z" fill="url(#bone)" stroke="#5a5040" stroke-width="6"/>
<g fill="#5a5040"><path d="M-60 96 l14 -16 l6 18Z"/><path d="M-36 84 l14 -14 l4 18Z"/><path d="M60 96 l-14 -16 l-6 18Z"/><path d="M36 84 l-14 -14 l-4 18Z"/></g>
<path d="M-6 70 Q0 110 6 70" fill="#7d1f21"/><path d="M-4 112 q4 30 0 44 q-4 -14 0 -44Z" fill="#9fc0d0" opacity="0.8"/>
</g>""",
"mut_abdomen": """
<g transform="translate(375 300) rotate(-12)">
<ellipse cx="0" cy="0" rx="150" ry="190" fill="url(#chitin2)" stroke="#1a240b" stroke-width="7"/>
<g fill="url(#band)" stroke="#5a4a10" stroke-width="3">
<path d="M-140 -90 Q0 -60 140 -90 Q150 -70 146 -50 Q0 -20 -146 -50 Q-150 -70 -140 -90Z"/>
<path d="M-150 -10 Q0 20 150 -10 Q152 10 148 30 Q0 60 -148 30 Q-152 10 -150 -10Z"/>
<path d="M-130 80 Q0 110 130 80 Q124 100 114 118 Q0 146 -114 118 Q-124 100 -130 80Z"/></g>
<path d="M-30 186 Q0 260 30 186Z" fill="url(#bone)" stroke="#5a5040" stroke-width="4"/>
<path d="M-90 -150 Q-40 -170 0 -165" stroke="#bcd690" stroke-width="6" fill="none" opacity="0.55"/>
<g fill="#f6e08a" opacity="0.85"><circle cx="-60" cy="160" r="10"/><circle cx="50" cy="168" r="8"/><circle cx="-10" cy="182" r="7"/></g>
</g>""",
"mut_thoracic_hinges": """
<g transform="translate(375 300)">
<g stroke="#1a240b" stroke-width="7">
<path d="M-120 -40 L-230 -120 L-260 -40" fill="none" stroke="#2c3c14" stroke-width="18" stroke-linecap="round" stroke-linejoin="round"/>
<path d="M120 -40 L230 -120 L260 -40" fill="none" stroke="#2c3c14" stroke-width="18" stroke-linecap="round" stroke-linejoin="round"/>
<path d="M-120 60 L-240 80 L-250 190" fill="none" stroke="#2c3c14" stroke-width="18" stroke-linecap="round" stroke-linejoin="round"/>
<path d="M120 60 L240 80 L250 190" fill="none" stroke="#2c3c14" stroke-width="18" stroke-linecap="round" stroke-linejoin="round"/>
<rect x="-140" y="-130" width="280" height="90" rx="40" fill="url(#chitin)"/>
<rect x="-150" y="-30" width="300" height="100" rx="44" fill="url(#chitin)"/>
<rect x="-120" y="80" width="240" height="80" rx="36" fill="url(#chitin)"/></g>
<g fill="url(#band)" stroke="#5a4a10" stroke-width="3"><circle cx="-150" cy="-36" r="16"/><circle cx="150" cy="-36" r="16"/><circle cx="-150" cy="76" r="16"/><circle cx="150" cy="76" r="16"/></g>
<g fill="#c9b23a"><circle cx="-230" cy="-120" r="11"/><circle cx="230" cy="-120" r="11"/><circle cx="-240" cy="80" r="11"/><circle cx="240" cy="80" r="11"/></g>
<g stroke="#bcd690" stroke-width="5" fill="none" opacity="0.5"><path d="M-110 -112 Q0 -126 110 -112"/><path d="M-120 -12 Q0 -26 120 -12"/></g>
</g>""",
"mut_scaphism": """
<g transform="translate(375 300)">
<path d="M0 -270 L0 -170" stroke="#ede6d6" stroke-width="5"/>
<path d="M-80 -120 Q-110 0 -70 140 Q0 200 70 140 Q110 0 80 -120 Q0 -200 -80 -120Z" fill="url(#silk)" stroke="#a89f88" stroke-width="5"/>
<g stroke="#b9b09a" stroke-width="3" fill="none"><path d="M-90 -80 Q0 -40 90 -90"/><path d="M-100 -10 Q0 30 100 -20"/><path d="M-96 60 Q0 100 96 50"/><path d="M-70 120 Q0 150 70 116"/></g>
<path d="M-60 -150 Q-20 -175 30 -160 Q60 -150 70 -120 Q40 -100 0 -110 Q-30 -100 -40 -60 Q-60 -40 -70 -80 Q-80 -120 -60 -150Z" fill="url(#honey)" opacity="0.92"/>
<path d="M-40 -60 q6 50 0 90 q-8 -30 0 -90Z" fill="url(#honey)"/><path d="M40 -110 q8 60 0 120 q-10 -40 0 -120Z" fill="url(#honey)"/>
<g fill="url(#honey)"><ellipse cx="-40" cy="44" rx="9" ry="13"/><ellipse cx="40" cy="22" rx="10" ry="14"/><ellipse cx="0" cy="210" rx="60" ry="14" opacity="0.8"/></g>
<g fill="#1a1a1a"><ellipse cx="-160" cy="-80" rx="10" ry="7"/><ellipse cx="150" cy="-40" rx="10" ry="7"/><ellipse cx="130" cy="110" rx="9" ry="6"/><ellipse cx="-140" cy="60" rx="9" ry="6"/><ellipse cx="-110" cy="160" rx="8" ry="6"/></g>
<g fill="#dfe9ef" opacity="0.8"><ellipse cx="-166" cy="-92" rx="9" ry="5" transform="rotate(-30 -166 -92)"/><ellipse cx="-154" cy="-92" rx="9" ry="5" transform="rotate(30 -154 -92)"/>
<ellipse cx="144" cy="-52" rx="9" ry="5" transform="rotate(-30 144 -52)"/><ellipse cx="156" cy="-52" rx="9" ry="5" transform="rotate(30 156 -52)"/>
<ellipse cx="124" cy="99" rx="8" ry="4" transform="rotate(-30 124 99)"/><ellipse cx="136" cy="99" rx="8" ry="4" transform="rotate(30 136 99)"/>
<ellipse cx="-146" cy="49" rx="8" ry="4" transform="rotate(-30 -146 49)"/><ellipse cx="-134" cy="49" rx="8" ry="4" transform="rotate(30 -134 49)"/></g>
<g stroke="#1a1a1a" stroke-width="2" fill="none" opacity="0.5"><path d="M-150 -80 q30 -20 50 10"/><path d="M140 -40 q-20 30 -50 10"/></g>
</g>""",
"mut_carapace": """
<g transform="translate(375 320)">
<path d="M-220 120 Q-230 -170 0 -200 Q230 -170 220 120 Q0 170 -220 120Z" fill="url(#chitin)" stroke="#1a240b" stroke-width="8"/>
<path d="M0 -200 L0 150" stroke="#1a240b" stroke-width="7"/>
<g stroke="#1a240b" stroke-width="5" fill="none"><path d="M-205 -40 Q-100 -70 0 -60 Q100 -70 205 -40"/><path d="M-218 60 Q-100 30 0 40 Q100 30 218 60"/></g>
<g fill="url(#band)" stroke="#5a4a10" stroke-width="3"><circle cx="-110" cy="-110" r="16"/><circle cx="110" cy="-110" r="16"/><circle cx="-130" cy="0" r="14"/><circle cx="130" cy="0" r="14"/><circle cx="-110" cy="96" r="13"/><circle cx="110" cy="96" r="13"/></g>
<path d="M-160 -120 Q-100 -175 -30 -180" stroke="#e6f2c8" stroke-width="12" fill="none" opacity="0.45" stroke-linecap="round"/>
<path d="M-180 -40 Q-160 -100 -120 -130" stroke="#e6f2c8" stroke-width="6" fill="none" opacity="0.35" stroke-linecap="round"/>
<g fill="#7d1f21"><path d="M-60 140 l20 36 l20 -36Z"/><path d="M20 140 l20 36 l20 -36Z"/></g>
</g>""",
}

BENCH = """<rect x="40" y="40" width="670" height="520" fill="url(#den)"/>
<g fill="#2e4a2a" opacity="0.8"><path d="M40 200 Q80 120 140 160 Q170 90 230 130 L230 470 L40 470Z"/><path d="M710 220 Q660 130 600 170 Q570 100 520 140 L520 470 L710 470Z"/></g>
<g fill="#c8b48a" opacity="0.55"><path d="M90 300 q10 -40 40 -40 q-6 30 -40 40Z"/><path d="M640 280 q-10 -40 -40 -40 q6 30 40 40Z"/></g>
<g><rect x="96" y="380" width="14" height="44" fill="#e8dcc0"/><ellipse cx="103" cy="380" rx="36" ry="18" fill="#c2532e"/><g fill="#fff3dd"><circle cx="92" cy="376" r="5"/><circle cx="112" cy="372" r="4"/></g>
<rect x="628" y="392" width="12" height="34" fill="#e8dcc0"/><ellipse cx="634" cy="392" rx="28" ry="14" fill="#c9a24a"/><g fill="#fff3dd"><circle cx="626" cy="389" r="4"/></g></g>
<ellipse cx="375" cy="230" rx="260" ry="200" fill="url(#lamp)"/>
<rect x="40" y="440" width="670" height="120" fill="url(#bench)"/><rect x="40" y="436" width="670" height="12" fill="#a87a48"/>
<ellipse cx="375" cy="452" rx="150" ry="14" fill="#1e120a" opacity="0.6"/>"""

def bottle(liquid, liquid2, shape, extras=""):
    if shape == "round":
        body = '<path d="M-28 -150 L-28 -95 Q-120 -60 -120 40 Q-120 140 0 140 Q120 140 120 40 Q120 -60 28 -95 L28 -150Z"'
        fill = '<path d="M-116 10 Q-120 140 0 140 Q120 140 116 10 Q60 30 0 14 Q-60 -2 -116 10Z"'
    elif shape == "tall":
        body = '<path d="M-24 -170 L-24 -110 Q-70 -90 -70 -40 L-70 120 Q-70 140 -50 140 L50 140 Q70 140 70 120 L70 -40 Q70 -90 24 -110 L24 -170Z"'
        fill = '<path d="M-68 -10 L-68 120 Q-68 138 -50 138 L50 138 Q68 138 68 120 L68 -10 Q30 4 0 -6 Q-30 -16 -68 -10Z"'
    else:  # flask
        body = '<path d="M-26 -160 L-26 -60 L-120 120 Q-130 140 -104 140 L104 140 Q130 140 120 120 L26 -60 L26 -160Z"'
        fill = '<path d="M-72 30 L-120 120 Q-130 140 -104 140 L104 140 Q130 140 120 120 L72 30 Q36 44 0 32 Q-36 20 -72 30Z"'
    return f"""<g transform="translate(375 300)">
<ellipse cx="0" cy="150" rx="130" ry="18" fill="#140c06" opacity="0.6"/>
{fill} fill="{liquid}"/>
{body} fill="url(#glass)" stroke="#d9efe6" stroke-width="6" stroke-linejoin="round"/>
{extras}
<rect x="-34" y="-196" width="68" height="50" rx="10" fill="url(#cork)" stroke="#5a3a18" stroke-width="4"/>
<path d="M-30 -150 Q0 -140 30 -150" stroke="#c9b48a" stroke-width="8" fill="none"/>
<path d="M-90 -20 Q-100 40 -80 100" stroke="#ffffff" stroke-width="10" fill="none" opacity="0.35" stroke-linecap="round"/>
<rect x="-56" y="40" width="112" height="56" rx="6" fill="#efe2c2" stroke="#6b4a2b" stroke-width="3" transform="rotate(-4)"/>
<g fill="{liquid2}" transform="rotate(-4)"><circle cx="0" cy="68" r="14"/></g>
</g>"""

POTION_ART = {
"ooze": bottle("#6fd13a", "#2f6e12", "round", '<g fill="#a6f070" opacity="0.9"><circle cx="-40" cy="60" r="10"/><circle cx="30" cy="90" r="7"/><circle cx="10" cy="40" r="5"/></g><path d="M100 70 q20 30 10 60 q-16 -20 -10 -60Z" fill="#6fd13a"/><path d="M-118 40 q-16 40 -6 70 q12 -30 6 -70Z" fill="#6fd13a"/><g fill="#2a2a2a"><circle cx="-8" cy="64" r="4"/><circle cx="8" cy="64" r="4"/><path d="M-10 74 l20 0 l-4 6 l-12 0Z"/></g>'),
"tonic": bottle("#e2507a", "#8a1f3e", "tall", '<g fill="#ffd0de" opacity="0.8"><circle cx="-30" cy="20" r="6"/><circle cx="24" cy="60" r="5"/></g><path d="M-10 58 q10 -16 20 0 q-10 14 -10 18 q0 -4 -10 -18Z" fill="#fff" transform="rotate(-4)"/>'),
"fungi_rot": bottle("#a07a3a", "#5a3a12", "flask", '<g fill="#5a4426" opacity="0.8"><circle cx="-40" cy="100" r="8"/><circle cx="50" cy="110" r="10"/><circle cx="0" cy="120" r="6"/></g><g transform="translate(70 -10)"><rect x="-4" y="0" width="8" height="26" fill="#e8dcc0"/><ellipse cx="0" cy="0" rx="20" ry="10" fill="#8a5a2a"/></g>'),
"white_rot": bottle("#e9ecef", "#8a929a", "flask", '<g fill="#c5ccd2" opacity="0.9"><path d="M-60 100 q20 -24 40 0 q20 -24 40 0 q20 -24 40 0" stroke="#c5ccd2" stroke-width="5" fill="none"/></g><g stroke="#ffffff" stroke-width="3" fill="none" opacity="0.6"><path d="M-30 -170 q-14 -30 4 -50"/><path d="M20 -175 q16 -30 -4 -52"/></g>'),
}

def esc(t): return t.replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;")

def card(art, name, effect, badge, caption, banner, accent):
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
<g clip-path="url(#art)">{art}<rect x="40" y="40" width="670" height="520" fill="url(#vignette)"/></g>
<rect x="40" y="40" width="670" height="520" rx="18" fill="none" stroke="#c9a85c" stroke-width="4"/>
{badge}
<path d="M50 580 L700 580 L715 620 L700 660 L50 660 L35 620Z" fill="{banner}" stroke="#c9a85c" stroke-width="3"/>
<text x="375" y="633" text-anchor="middle" font-family="{FONT}" font-size="40" font-weight="bold" fill="#f3e6c4" letter-spacing="1">{esc(name)}</text>
<rect x="50" y="680" width="650" height="270" rx="16" fill="url(#panel)" stroke="#8a6a3a" stroke-width="3"/>
<g font-family="{FONT}" fill="#2b1d10"><text x="375" y="725" text-anchor="middle" font-size="30" font-weight="bold">Effect:</text>{body}</g>
<text x="375" y="995" text-anchor="middle" font-family="{FONT}" font-size="18" font-style="italic" fill="{accent}">{esc(caption)}</text>
</svg>
"""

def render(stem, svg_text):
    svg = os.path.join(SVG_DIR, stem + ".svg")
    open(svg, "w", encoding="utf-8").write(svg_text)
    subprocess.run(["rsvg-convert", "-w", "750", "-h", "1050", svg, "-o", os.path.join(PNG_DIR, stem + ".png")], check=True)
    print("wrote", stem)

for mid, name, effect in MUTS:
    badge = '<rect x="560" y="60" width="136" height="34" rx="10" fill="#3b2a1a" opacity="0.9" stroke="#c9a85c" stroke-width="2"/><text x="628" y="84" text-anchor="middle" font-family="' + FONT + '" font-size="18" font-weight="bold" fill="#f3e6c4">Mutation</text>'
    render(mid, card(HIVE + MUT_ART[mid], name, effect, badge, "Mutation, grown in the Chrysalis", "#4f6b2e", "#e6d27a"))

for kind, name, cost in POTIONS:
    badge = (f'<rect x="56" y="56" width="100" height="108" rx="14" fill="#3b2a1a" opacity="0.9" stroke="#c9a85c" stroke-width="3"/>'
             f'<text x="106" y="86" text-anchor="middle" font-family="{FONT}" font-size="22" font-weight="bold" fill="#f3e6c4">COST</text>'
             f'<circle cx="106" cy="118" r="16" fill="#c2532e" stroke="#ffd9b0" stroke-width="2"/><text x="106" y="125" text-anchor="middle" font-family="{FONT}" font-size="20" font-weight="bold" fill="#fff">{cost}</text>'
             f'<text x="106" y="152" text-anchor="middle" font-family="{FONT}" font-size="14" fill="#d9ccaa">Mushroom{"s" if cost > 1 else ""}</text>'
             '<rect x="574" y="60" width="122" height="34" rx="10" fill="#3b2a1a" opacity="0.9" stroke="#c9a85c" stroke-width="2"/><text x="635" y="84" text-anchor="middle" font-family="' + FONT + '" font-size="18" font-weight="bold" fill="#f3e6c4">Potion</text>')
    render("potion_" + kind, card(BENCH + POTION_ART[kind], name, potion_text(kind), badge, "Potion, brewed by the Toad Herbalist", "#3d5a3a", "#b9e0a0"))

# the Rotten Relic: an old Anankian relic (a gilded idol on a stone slab) eaten through by fungus, a fat mushroom
# sprouting from its cracked face, mycelium threads creeping over it and spores drifting up
ROT_BG = """<radialGradient id="rotbg" cx="0.5" cy="0.45" r="0.8"><stop offset="0" stop-color="#4a4a2a"/><stop offset="0.6" stop-color="#2a2a18"/><stop offset="1" stop-color="#11110a"/></radialGradient>
<radialGradient id="rotglow" cx="0.5" cy="0.5" r="0.5"><stop offset="0" stop-color="#c8e07a" stop-opacity="0.45"/><stop offset="1" stop-color="#c8e07a" stop-opacity="0"/></radialGradient>
<linearGradient id="gilt" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#d8b85a"/><stop offset="0.6" stop-color="#8a6a2a"/><stop offset="1" stop-color="#4a3a18"/></linearGradient>
<linearGradient id="slab" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#8a8676"/><stop offset="1" stop-color="#4c4a40"/></linearGradient>
<linearGradient id="cap" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#c25a2e"/><stop offset="1" stop-color="#7a2e18"/></linearGradient>
<linearGradient id="stem" x1="0" y1="0" x2="1" y2="0"><stop offset="0" stop-color="#d8cfb4"/><stop offset="0.5" stop-color="#fff6e0"/><stop offset="1" stop-color="#bfb498"/></linearGradient>"""
random.seed(5)
spores = "".join(f'<circle cx="{random.uniform(80,670):.0f}" cy="{random.uniform(60,420):.0f}" r="{random.uniform(2,6):.1f}" fill="#e6f0b0" opacity="{random.uniform(0.25,0.7):.2f}"/>' for _ in range(40))
threads = "".join(f'<path d="M{x0} {y0} q{random.uniform(-40,40):.0f} {random.uniform(-30,30):.0f} {random.uniform(-70,70):.0f} {random.uniform(-50,50):.0f}" stroke="#efe9d2" stroke-width="{random.uniform(1.5,3):.1f}" fill="none" opacity="0.7"/>'
                  for x0, y0 in [(random.uniform(230, 520), random.uniform(250, 470)) for _ in range(26)])
ROT_ART = f"""<rect x="40" y="40" width="670" height="520" fill="url(#rotbg)"/>
<ellipse cx="375" cy="300" rx="280" ry="220" fill="url(#rotglow)"/>
<path d="M40 470 Q200 430 375 455 Q560 430 710 470 L710 560 L40 560Z" fill="#2c2a18"/>
<g transform="translate(375 300)">
<path d="M-200 170 L-180 30 L180 30 L200 170Z" fill="url(#slab)" stroke="#2a2820" stroke-width="5"/>
<path d="M-180 30 L-150 0 L150 0 L180 30Z" fill="#9c9886" stroke="#2a2820" stroke-width="4"/>
<path d="M-90 20 Q-100 -120 0 -160 Q100 -120 90 20Z" fill="url(#gilt)" stroke="#3a2a10" stroke-width="5"/>
<g fill="#2a1a08"><ellipse cx="-34" cy="-80" rx="12" ry="8"/><ellipse cx="34" cy="-80" rx="12" ry="8"/><path d="M-30 -30 Q0 -14 30 -30" stroke="#2a1a08" stroke-width="5" fill="none"/></g>
<path d="M-20 -160 L10 -100 L-14 -60 L16 -10" stroke="#1a1208" stroke-width="5" fill="none"/>
<g fill="#7c8a3a" opacity="0.9"><ellipse cx="-60" cy="10" rx="40" ry="16"/><ellipse cx="70" cy="-30" rx="30" ry="14"/><ellipse cx="-130" cy="40" rx="50" ry="14"/><ellipse cx="140" cy="60" rx="44" ry="16"/><ellipse cx="-20" cy="120" rx="70" ry="18"/></g>
<g fill="#a6b85a" opacity="0.8"><circle cx="-80" cy="4" r="6"/><circle cx="-40" cy="16" r="5"/><circle cx="80" cy="-34" r="5"/><circle cx="120" cy="64" r="6"/><circle cx="-150" cy="40" r="5"/></g>
</g>
<g transform="translate(-375 -300) translate(375 300)">{threads}</g>
<g transform="translate(415 190) rotate(10)">
<path d="M-18 120 Q-24 40 -14 0 L14 0 Q24 40 18 120Z" fill="url(#stem)" stroke="#8a826c" stroke-width="3"/>
<path d="M-26 60 Q0 74 26 60 L22 74 Q0 86 -22 74Z" fill="#efe6cf" stroke="#8a826c" stroke-width="2"/>
<path d="M-110 10 Q-100 -90 0 -100 Q100 -90 110 10 Q0 30 -110 10Z" fill="url(#cap)" stroke="#4a1a0a" stroke-width="5"/>
<g fill="#fff3dd"><ellipse cx="-50" cy="-50" rx="16" ry="11"/><ellipse cx="14" cy="-72" rx="13" ry="9"/><ellipse cx="62" cy="-36" rx="15" ry="10"/><ellipse cx="-12" cy="-22" rx="10" ry="7"/><ellipse cx="-84" cy="-10" rx="9" ry="6"/></g>
<path d="M-100 8 Q0 26 100 8" stroke="#e8d8b0" stroke-width="4" fill="none" opacity="0.7"/>
</g>
<g transform="translate(250 380) rotate(-14) scale(0.45)">
<path d="M-18 120 Q-24 40 -14 0 L14 0 Q24 40 18 120Z" fill="url(#stem)" stroke="#8a826c" stroke-width="4"/>
<path d="M-100 10 Q-90 -80 0 -90 Q90 -80 100 10 Q0 28 -100 10Z" fill="url(#cap)" stroke="#4a1a0a" stroke-width="6"/>
<g fill="#fff3dd"><ellipse cx="-40" cy="-40" rx="16" ry="11"/><ellipse cx="30" cy="-56" rx="13" ry="9"/></g></g>
{spores}"""
rot_card = card(ROT_ART, "Rotten Relic", "When drawn: a random unit of yours gains 1 poison counter and the Apothecaries gain 1 Authority. It can't be crafted or disassembled and counts toward your 6-card limit.",
                '<rect x="560" y="60" width="136" height="34" rx="10" fill="#3b2a1a" opacity="0.9" stroke="#c9a85c" stroke-width="2"/><text x="628" y="84" text-anchor="middle" font-family="' + FONT + '" font-size="18" font-weight="bold" fill="#f3e6c4">Rotten</text>',
                "Rotted away by the Apothecaries' fungus", "#4a5a24", "#d6e08a")
render("rotten_relic", rot_card.replace("<defs>", "<defs>" + ROT_BG, 1))

# the Foraging Bag box for the HUD (640x160, like the Purgatory and Cauldron boxes): a sack spilling mushrooms on moss
import random
random.seed(11)
specks = "".join(f'<circle cx="{random.uniform(200,630):.0f}" cy="{random.uniform(20,140):.0f}" r="{random.uniform(1.5,4):.1f}" fill="#d8f0a8" opacity="{random.uniform(0.15,0.45):.2f}"/>' for _ in range(40))
shrooms = ""
for (x, y, s, c) in [(290, 128, 1.0, "#c2532e"), (360, 134, 0.8, "#c9a24a"), (450, 126, 1.1, "#c2532e"), (540, 132, 0.85, "#e8dcc0"), (600, 124, 0.7, "#c2532e"), (240, 138, 0.6, "#c9a24a")]:
    shrooms += (f'<g transform="translate({x} {y}) scale({s})"><rect x="-5" y="-18" width="10" height="20" rx="3" fill="#efe6cf"/>'
                f'<path d="M-20 -16 Q0 -40 20 -16Z" fill="{c}"/><g fill="#fff3dd" opacity="0.85"><circle cx="-7" cy="-24" r="3"/><circle cx="6" cy="-28" r="2.5"/></g></g>')
box = f"""<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 640 160" width="640" height="160">
<defs><linearGradient id="bg" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#1d2a14"/><stop offset="1" stop-color="#0f160a"/></linearGradient>
<linearGradient id="moss" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#4f7a2e"/><stop offset="1" stop-color="#2b4419"/></linearGradient>
<linearGradient id="sack" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#d2b07a"/><stop offset="1" stop-color="#7d5a30"/></linearGradient>
<radialGradient id="glow" cx="0.5" cy="0.5" r="0.5"><stop offset="0" stop-color="#f6e08a" stop-opacity="0.35"/><stop offset="1" stop-color="#f6e08a" stop-opacity="0"/></radialGradient></defs>
<rect x="3" y="3" width="634" height="154" rx="12" fill="url(#bg)" stroke="#8fae55" stroke-width="4"/>
<rect x="9" y="9" width="622" height="142" rx="9" fill="none" stroke="#3d5a26" stroke-width="2"/>
{specks}
<path d="M6 120 Q120 100 250 118 Q400 98 520 116 Q590 108 634 120 L634 154 L6 154Z" fill="url(#moss)"/>
<ellipse cx="100" cy="92" rx="110" ry="70" fill="url(#glow)"/>
<path d="M40 140 Q20 90 52 62 Q70 50 90 52 Q66 42 80 30 Q100 40 120 30 Q132 44 110 54 Q132 56 150 70 Q180 100 160 140Z" fill="url(#sack)" stroke="#4a3418" stroke-width="4"/>
<path d="M78 52 Q100 60 122 52" stroke="#5a3a18" stroke-width="5" fill="none"/>
<g transform="translate(150 132)"><rect x="-5" y="-18" width="10" height="20" rx="3" fill="#efe6cf"/><path d="M-22 -16 Q0 -42 22 -16Z" fill="#c2532e"/><g fill="#fff3dd"><circle cx="-8" cy="-25" r="3"/><circle cx="7" cy="-29" r="2.5"/></g></g>
<g transform="translate(176 140) scale(0.7)"><rect x="-5" y="-18" width="10" height="20" rx="3" fill="#efe6cf"/><path d="M-22 -16 Q0 -42 22 -16Z" fill="#c9a24a"/></g>
{shrooms}
<g fill="#ede6a0" opacity="0.8"><circle cx="16" cy="16" r="4"/><circle cx="624" cy="16" r="4"/><circle cx="16" cy="144" r="4"/><circle cx="624" cy="144" r="4"/></g>
</svg>"""
open(os.path.join(SVG_DIR, "foraging_box.svg"), "w").write(box)
subprocess.run(["rsvg-convert", "-w", "640", "-h", "160", os.path.join(SVG_DIR, "foraging_box.svg"), "-o", os.path.join(TEX_DIR, "foraging_box.png")], check=True)
print("wrote foraging_box")
