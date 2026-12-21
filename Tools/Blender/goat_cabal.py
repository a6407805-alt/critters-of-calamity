# Scripted Goat Cabal miniatures (Blender 5.x, headless bpy): the Goat cultist, the five demons, the Summoning Circle,
# and the Initiation Rite and Effigy tokens.
#   python3 goat_cabal.py <outdir> <units_preview.png> <pieces_preview.png>
import bpy, math, sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
bpy.ops.wm.read_factory_settings(use_empty=True)
import cc_common as cc
from cc_common import *
from mathutils import Vector

OUT_DIR = sys.argv[1] if len(sys.argv) > 1 else "/tmp"
OUT_UNITS = sys.argv[2] if len(sys.argv) > 2 else "/tmp/goat_units.png"
OUT_PIECES = sys.argv[3] if len(sys.argv) > 3 else "/tmp/goat_pieces.png"

make_materials({
    "Body":    "#7E1F22",  # Goat Cabal primary: cult robes, the Horned Beast's dark red
    "Blanket": "#D2462F",  # secondary: sashes, sigils
    "Cloth":   "#3A1214",  # darker robe lining
    "Fur":     "#D8D0C0",  # goat fur
    "Hell":    "#7E1F22",  # demon hide
    "Ink":     "#2A2320",
    "Bone":    "#E8E0CC",  # horns, teeth
    "Gold":    "#F2B83B",
    "Iron":    "#8E8A84",
    "Wood":    "#8A6440",
    "Rope":    "#D9C58F",  # straw
    "Stone":   "#9A9CA3",
    "Leather": "#5A4130",
    "Flame":   "#F7C948",
    "Ember":   "#E8822E",
})

def smooth(pts, n=5):
    P = [Vector(p) for p in pts]; P = [P[0]] + P + [P[-1]]
    out = []
    for i in range(1, len(P) - 2):
        p0, p1, p2, p3 = P[i - 1], P[i], P[i + 1], P[i + 2]
        for j in range(n):
            t = j / n
            out.append(tuple(0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t ** 3)))
    out.append(tuple(P[-2]))
    return out

def curled_horn(base, s, size, mat="Bone", turns=1.1, up=0.0):
    """A ram's horn curling back and down from base; s = side (-1 left / +1 right)."""
    pts = []
    for i in range(18):
        t = i / 17
        a = t * turns * 2 * math.pi
        r = size * (1 - 0.55 * t)
        pts.append((base[0] + s * (0.02 + size * 0.9 * t), base[1] + r * math.sin(a) * 0.9, base[2] + up * t + r * (1 - math.cos(a)) * 0.6 - size * 0.4 * t))
    tube(pts, size * 0.22, mat)

def straight_horn(base, s, length, mat="Bone", lean=25, back=20):
    tip = (base[0] + s * length * math.sin(math.radians(lean)), base[1] + length * math.sin(math.radians(back)), base[2] + length)
    limb(base, tip, length * 0.16, 0.004, mat)

def flame(c, s=1.0):
    x, y, z = c
    sphere((x, y, z + 0.03 * s), (0.04 * s, 0.04 * s, 0.045 * s), "Ember", subd=0)
    cone((x, y, z + 0.09 * s), 0.035 * s, 0.10 * s, "Ember")
    cone((x, y - 0.01 * s, z + 0.08 * s), 0.022 * s, 0.07 * s, "Flame")

def candle(c, h=0.12, r=0.025):
    cyl((c[0], c[1], c[2] + h / 2), r, h, "Bone", subd=0)
    flame((c[0], c[1], c[2] + h), 0.6)

def goat_head(c, k=1.0, fur="Fur", horns=True, eyes="Blanket"):
    """Long goat head pointing forward (-Y) at c, with beard and horns."""
    x, y, z = c
    sphere((x, y, z), (0.12 * k, 0.15 * k, 0.12 * k), fur)
    cone((x, y - 0.17 * k, z - 0.03 * k), 0.085 * k, 0.20 * k, fur, rot=(100, 0, 0))     # long muzzle
    sphere((x, y - 0.26 * k, z - 0.05 * k), (0.05 * k, 0.04 * k, 0.04 * k), fur)
    sphere((x, y - 0.295 * k, z - 0.04 * k), (0.03 * k, 0.012 * k, 0.018 * k), "Ink", subd=0)   # nose
    cone((x, y - 0.17 * k, z - 0.16 * k), 0.035 * k, 0.12 * k, fur, rot=(180, 0, 0))     # beard
    for s in (-1, 1):
        sphere((x + s * 0.075 * k, y - 0.09 * k, z + 0.04 * k), (0.03 * k, 0.015 * k, 0.018 * k), eyes, subd=0)   # glowing slit eyes
        sphere((x + s * 0.14 * k, y + 0.02 * k, z + 0.01 * k), (0.08 * k, 0.025 * k, 0.03 * k), fur, rot=(0, s * -20, s * -25))   # floppy ears
        if horns:
            curled_horn((x + s * 0.05 * k, y + 0.02 * k, z + 0.10 * k), s, 0.09 * k)

def robed(k=1.0, robe="Body", sash="Blanket", height=0.78):
    """A hooded-robe body (front -Y), returns the hand positions."""
    cyl((0, 0, height * 0.5 * k), 0.30 * k, height * k, robe, taper=0.55, subd=1)
    sphere((0, 0, height * k), (0.20 * k, 0.17 * k, 0.11 * k), robe)
    tube([(-0.15 * k, -0.14 * k, height * 0.62 * k), (0, -0.20 * k, height * 0.55 * k), (0.15 * k, -0.14 * k, height * 0.62 * k)], 0.022 * k, sash)
    hands = {}
    for s in (-1, 1):
        sh = (s * 0.20 * k, -0.02 * k, height * k); hd = (s * 0.23 * k, -0.24 * k, height * 0.72 * k)
        limb(sh, hd, 0.07 * k, 0.09 * k, robe)
        hands[s] = (hd[0], hd[1] - 0.04 * k, hd[2] - 0.01 * k)
    return hands

OUT = {}
def done(name, extra=None, ratio=0.3):
    groups = {name: cc.parts}
    if extra: groups.update(extra)
    ms = export_groups(groups, os.path.join(OUT_DIR, name + ".fbx"), decimate_over=250, ratio=ratio)
    for m in ms: m.location.x = 50 + len(OUT) * 5
    OUT[name] = ms

# ======================= Goat: a robed cultist goat holding a candle =======================
cc.parts = []
h = robed()
shell((0, -0.02, 0.92), (0.19, 0.20, 0.19), "Body", [((0, -0.12, 0), (0, 1, 0)), ((0, 0, 0.80), (0, 0, 1))], thick=0.025)   # hood, the same cloth as the robe
goat_head((0, -0.06, 0.94), 0.95)
for s in (-1, 1): sphere(h[s], (0.045, 0.045, 0.04), "Fur", subd=0)
candle((h[-1][0], h[-1][1] - 0.02, h[-1][2] + 0.02))
for s in (-1, 1): sphere((s * 0.12, -0.25, 0.03), (0.05, 0.07, 0.03), "Ink", subd=0)   # cloven hooves under the hem
done("Goat", ratio=0.22)

# ======================= Faust: the goat scholar who signed the first pact =======================
# A stooped old goat in a high-collared scholar's gown with red facings and a gold sigil chain, wire spectacles on
# his long muzzle and a white beard to his chest. His left hand holds open a glowing Grimoire with a pentagram on its
# page; his right holds up the signed contract, a quill dripping red, while runes drift round him.
cc.parts = []
H = 0.92
cyl((0, 0, H * 0.5), 0.30, H, "Cloth", taper=0.6, subd=1)                           # the gown
for s in (-1, 1):                                                                  # red facings down the front
    cube((s * 0.065, -0.205, 0.42), (0.035, 0.012, 0.40), "Body", rot=(-9, 0, s * -6), bevel=0.006, subd=0)
torus((0, 0, 0.06), 0.285, 0.03, "Body", scale=(1, 1, 0.6))                         # red hem
sphere((0, 0.0, H), (0.22, 0.18, 0.12), "Cloth")                                    # stooped shoulders
shell((0, 0.06, H + 0.02), (0.21, 0.13, 0.11), "Body", [((0, -0.08, 0), (0, 1, 0)), ((0, 0, H), (0, 0, 1))], thick=0.025)   # high collar
tube([(-0.17, -0.12, H - 0.02), (-0.08, -0.20, H - 0.16), (0, -0.21, H - 0.20), (0.08, -0.20, H - 0.16), (0.17, -0.12, H - 0.02)], 0.014, "Gold")   # sigil chain
cyl((0, -0.225, H - 0.22), 0.045, 0.014, "Gold", rot=(90, 0, 0), subd=0)
sphere((0, -0.235, H - 0.22), (0.02, 0.008, 0.02), "Blanket", subd=0)
HC = (0, -0.10, 1.10)
goat_head(HC, 0.95, horns=False, eyes="Flame")
for s in (-1, 1):
    curled_horn((s * 0.05, -0.08, 1.20), s, 0.10, turns=1.25)                      # big ram horns of an old goat
    torus((s * 0.07, -0.18, 1.14), 0.032, 0.006, "Gold", rot=(90, 0, 0))            # spectacles
tube([(-0.04, -0.19, 1.14), (0.04, -0.19, 1.14)], 0.005, "Gold")
cone((0, -0.22, 0.92), 0.075, 0.24, "Bone", rot=(185, 0, 0))                        # long white beard
for s in (-1, 1):                                                                  # sleeves
    sh, el, hd = (s * 0.21, -0.02, H - 0.02), (s * 0.28, -0.14, H - 0.20), (s * 0.22, -0.30, H - 0.14)
    limb(sh, el, 0.07, 0.075, "Cloth"); limb(el, hd, 0.075, 0.095, "Cloth")
    torus(hd, 0.085, 0.015, "Body", rot=(70, 0, s * 20))
    sphere((hd[0], hd[1] - 0.04, hd[2]), (0.04, 0.04, 0.04), "Fur", subd=0)
L, R = (-0.22, -0.34, H - 0.14), (0.22, -0.34, H - 0.14)
book = (L[0] + 0.02, L[1] - 0.06, L[2] + 0.02)                                     # the Grimoire, open on the left hand
for s in (-1, 1):
    cube((book[0] + s * 0.085, book[1], book[2]), (0.085, 0.11, 0.012), "Leather", rot=(-55, s * -14, 0), bevel=0.005, subd=0)
    cube((book[0] + s * 0.08, book[1] - 0.008, book[2] + 0.01), (0.075, 0.10, 0.005), "Bone", rot=(-55, s * -14, 0), bevel=0, subd=0)
for i in range(5):                                                                 # a burning pentagram on the page
    a1, a2 = math.radians(90 + i * 144), math.radians(90 + (i + 1) * 144)
    tube([(book[0] + 0.08 + 0.05 * math.cos(a1), book[1] - 0.025 + 0.025 * math.sin(a1), book[2] + 0.025 + 0.035 * math.sin(a1)),
          (book[0] + 0.08 + 0.05 * math.cos(a2), book[1] - 0.025 + 0.025 * math.sin(a2), book[2] + 0.025 + 0.035 * math.sin(a2))], 0.005, "Blanket")
flame((book[0], book[1] - 0.03, book[2] + 0.06), 0.8)
cube((R[0], R[1] - 0.03, R[2] + 0.12), (0.06, 0.006, 0.12), "Rope", rot=(-10, 0, 8), bevel=0.003, subd=0)   # the contract
for z in (0.16, 0.13, 0.10, 0.07):
    cube((R[0], R[1] - 0.04, R[2] + z), (0.045, 0.002, 0.004), "Ink", rot=(-10, 0, 8), bevel=0, subd=0)
sphere((R[0] + 0.02, R[1] - 0.042, R[2] + 0.03), (0.014, 0.004, 0.014), "Body", subd=0)   # sealed in red
limb((R[0] + 0.07, R[1] - 0.05, R[2] - 0.02), (R[0] + 0.16, R[1] - 0.08, R[2] + 0.22), 0.012, 0.003, "Bone")   # quill
sphere((R[0] + 0.07, R[1] - 0.05, R[2] - 0.04), (0.01, 0.01, 0.016), "Body", subd=0)   # a drop of red ink
for i, (x, y, z) in enumerate(((-0.34, -0.05, 1.18), (0.36, 0.02, 1.05), (-0.30, 0.10, 0.70), (0.33, -0.12, 0.62))):
    torus((x, y, z), 0.035, 0.007, "Flame", rot=(70, 0, i * 40))                    # drifting runes
    cube((x, y, z), (0.022, 0.004, 0.004), "Flame", rot=(70, 0, i * 40 + 45), bevel=0, subd=0)
for s in (-1, 1): sphere((s * 0.12, -0.25, 0.03), (0.05, 0.07, 0.03), "Ink", subd=0)   # hooves under the hem
done("Faust")

# ======================= The Midian: a squat gold-gorged demon on its hoard =======================
# A pot-bellied red demon crouched on a heap of coins: goat legs and black hooves, little bat wings, great gilded ram
# horns and a crown, a gold-toothed grin, gold chains slung over its belly, gilded clawed hands (one biting-tests a
# coin held up to its mouth) and a spade-tipped tail curled round a sack of loot.
cc.parts = []
for i in range(34):                                                               # the hoard: a mound of coins
    a = i * 2.4; r = 0.05 + 0.36 * ((i * 7) % 11) / 11
    z = 0.05 + 0.10 * (1 - r / 0.42) + 0.012 * (i % 3)
    cyl((r * math.cos(a), 0.04 + r * math.sin(a), z), 0.05, 0.016, "Gold", rot=(12 * ((i % 5) - 2), 10 * ((i % 3) - 1), 0), subd=0)
sphere((0, 0.04, 0.02), (0.38, 0.36, 0.07), "Leather", subd=1)                          # the heap under the coins
for x, y in ((0.30, -0.22), (-0.32, -0.18), (0.20, 0.30)):                           # spilled gems
    sphere((x, y, 0.10), (0.03, 0.03, 0.03), "Blanket", subd=0)
for s in (-1, 1):                                                                  # crouched goat legs
    limb((s * 0.15, 0.05, 0.38), (s * 0.24, -0.12, 0.24), 0.10, 0.07, "Hell")
    limb((s * 0.24, -0.12, 0.24), (s * 0.20, -0.05, 0.12), 0.06, 0.045, "Hell")
    sphere((s * 0.20, -0.08, 0.10), (0.06, 0.08, 0.04), "Ink", subd=0)
sphere((0, 0.04, 0.55), (0.30, 0.27, 0.27), "Hell")                                 # the gorged belly
sphere((0, -0.08, 0.50), (0.21, 0.14, 0.19), "Cloth")                              # dark belly
sphere((0, 0.04, 0.80), (0.24, 0.20, 0.16), "Hell")                                 # chest and shoulders
for k, (z, r) in enumerate(((0.62, 0.27), (0.52, 0.29))):                          # gold chains slung over the belly
    torus((0, 0.0, z), r, 0.016, "Gold", rot=(12 - 8 * k, 0, 0), scale=(1, 0.95, 1))
sphere((0, 0.0, 0.94), (0.10, 0.10, 0.06), "Hell")
HC = (0, -0.04, 1.05)
sphere(HC, (0.15, 0.14, 0.13), "Hell")                                               # head
sphere((0, -0.15, 1.01), (0.09, 0.06, 0.06), "Hell")                                 # snout
for s in (-1, 1):
    sphere((s * 0.06, -0.15, 1.10), (0.03, 0.012, 0.018), "Flame", subd=0)          # burning eyes
    cube((s * 0.06, -0.17, 1.135), (0.035, 0.008, 0.008), "Ink", rot=(0, s * -20, 0), bevel=0, subd=0)   # greedy brows
    curled_horn((s * 0.08, 0.0, 1.14), s, 0.11, mat="Gold", turns=1.2)
    cone((s * 0.16, 0.0, 1.07), 0.03, 0.10, "Hell", rot=(0, s * 70, 0))              # pointed ears
tube([(-0.07, -0.20, 0.99), (0, -0.215, 0.975), (0.07, -0.20, 0.99)], 0.012, "Ink")   # wide grin
for x in (-0.04, 0.0, 0.04):
    cone((x, -0.212, 0.988), 0.012, 0.025, "Bone" if x else "Gold", rot=(180, 0, 0))   # teeth, one of gold
torus((0, -0.03, 1.17), 0.10, 0.02, "Gold")                                          # crown
for i in range(5):
    a = i / 5 * 2 * math.pi
    cone((0.10 * math.cos(a), -0.03 + 0.10 * math.sin(a), 1.22), 0.022, 0.08, "Gold")
    sphere((0.10 * math.cos(a), -0.03 + 0.10 * math.sin(a), 1.265), (0.013, 0.013, 0.013), "Blanket", subd=0)
for s in (-1, 1):                                                                  # little bat wings
    root = (s * 0.12, 0.18, 0.86)
    tips = [(s * (0.12 + 0.30 * math.cos(math.radians(a))), 0.28, 0.86 + 0.26 * math.sin(math.radians(a))) for a in (15, 45, 75)]
    for t in tips: limb(root, t, 0.014, 0.005, "Ink")                                   # wing fingers
    for t1, t2 in zip(tips, tips[1:]):                                                 # webbing between them
        mid = tuple((root[i] + t1[i] + t2[i]) / 3 for i in range(3))
        ang = math.degrees(math.atan2(t1[2] + t2[2] - 2 * root[2], abs(t1[0] + t2[0] - 2 * root[0])))
        cube(mid, (0.10, 0.006, 0.05), "Cloth", rot=(0, -s * ang, 0), bevel=0.004, subd=0)
# arms: the left gilded hand rests on the hoard, the right holds a coin up to the grin
limb((-0.22, 0.02, 0.80), (-0.33, -0.10, 0.55), 0.07, 0.06, "Hell")
limb((-0.33, -0.10, 0.55), (-0.32, -0.14, 0.26), 0.06, 0.05, "Gold")
sphere((-0.32, -0.15, 0.22), (0.065, 0.07, 0.05), "Gold", subd=1)
limb((0.22, 0.02, 0.80), (0.30, -0.14, 0.80), 0.07, 0.06, "Hell")
limb((0.30, -0.14, 0.80), (0.14, -0.22, 0.96), 0.06, 0.05, "Gold")
sphere((0.12, -0.23, 0.97), (0.05, 0.05, 0.05), "Gold", subd=1)
for k in (-1, 0, 1):
    cone((0.08, -0.25 + 0.02 * k, 0.99 + 0.02 * k), 0.01, 0.04, "Ink", rot=(0, -90, 0))   # claws
cyl((0.07, -0.25, 1.00), 0.045, 0.012, "Gold", rot=(80, 0, 20), subd=0)             # the coin being tested
tube([(0.0, 0.28, 0.40), (0.20, 0.40, 0.30), (0.38, 0.30, 0.20), (0.40, 0.10, 0.18)], 0.025, "Hell")   # tail
cone((0.40, 0.02, 0.18), 0.05, 0.09, "Hell", rot=(90, 0, 0))                         # spade tip
sphere((0.36, 0.22, 0.20), (0.11, 0.10, 0.12), "Rope")                              # a sack of loot
torus((0.36, 0.22, 0.31), 0.04, 0.012, "Leather")
done("TheMidian")

# ======================= Serpentine Sovereign: a crowned cobra rising from its coils =======================
cc.parts = []
coil = []
for i in range(40):                                                               # coils on the ground
    a = i * 0.42; r = 0.30 - i * 0.004
    coil.append((r * math.cos(a), r * math.sin(a), 0.07 + i * 0.006))
tube(smooth(coil[::2], 4), 0.075, "Hell")
neck = [coil[-1], (0.0, 0.05, 0.45), (0.0, -0.02, 0.70), (0.0, -0.08, 0.92), (0.0, -0.12, 1.02)]
tube(smooth(neck, 6), 0.065, "Hell")
sphere((0, -0.05, 0.84), (0.20, 0.05, 0.22), "Hell", rot=(15, 0, 0))              # cobra hood
sphere((0, -0.075, 0.84), (0.12, 0.02, 0.15), "Blanket", rot=(15, 0, 0))          # hood markings
sphere((0, -0.16, 1.04), (0.09, 0.12, 0.07), "Hell")                               # head
for s in (-1, 1):
    sphere((s * 0.05, -0.24, 1.07), (0.02, 0.012, 0.014), "Flame", subd=0)
    cone((s * 0.03, -0.25, 0.98), 0.008, 0.05, "Bone", rot=(180, 0, 0))            # fangs
tube([(0, -0.27, 1.02), (0, -0.33, 1.00), (0.015, -0.36, 1.02)], 0.006, "Blanket")    # forked tongue
torus((0, -0.15, 1.11), 0.065, 0.014, "Gold")
for i in range(5):
    a = i / 5 * 2 * math.pi
    cone((0.065 * math.cos(a), -0.15 + 0.065 * math.sin(a), 1.15), 0.014, 0.06, "Gold")
done("SerpentineSovereign")

# ======================= Lord of War: a tall robed demon, one great horn sweeping back, a long curved blade in each hand ========
cc.parts = []
def flat_blade(pts, widths, thick, mat):
    """A flat curved blade along pts (all in one X-Z plane), widths[i] wide and thick deep in Y."""
    verts, faces = [], []
    n = len(pts)
    for i, p in enumerate(pts):
        q = pts[min(i + 1, n - 1)]; o = pts[max(i - 1, 0)]
        tx, tz = q[0] - o[0], q[2] - o[2]; L = math.hypot(tx, tz) or 1.0
        nx, nz = -tz / L, tx / L
        w = widths[i] * 0.5
        for sw in (-1, 1):
            for sy in (-1, 1):
                verts.append((p[0] + nx * w * sw, p[1] + sy * thick * 0.5, p[2] + nz * w * sw))
    for i in range(n - 1):
        a0, b0 = 4 * i, 4 * (i + 1)
        # ring order: (-w,-y)=0, (-w,+y)=1, (+w,-y)=2, (+w,+y)=3
        for (u, v) in ((0, 2), (2, 3), (3, 1), (1, 0)):
            faces.append((a0 + u, a0 + v, b0 + v, b0 + u))
    faces.append((0, 1, 3, 2)); e = 4 * (n - 1); faces.append((e, e + 2, e + 3, e + 1))
    me = bpy.data.meshes.new("blade"); me.from_pydata(verts, [], faces); me.update()
    o = bpy.data.objects.new("blade", me); bpy.context.scene.collection.objects.link(o)
    return finish(o, mat, 0, smooth=False)

# long robe flaring to a jagged hem
cyl((0, 0.0, 0.48), 0.30, 0.86, "Hell", taper=0.42, subd=1)
for i in range(9):                                                                 # the jagged hem
    a = i / 9 * 2 * math.pi
    cone((0.31 * math.cos(a), 0.31 * math.sin(a), 0.07), 0.07, 0.14, "Hell", rot=(180, 0, 0))
cyl((0, 0, 0.93), 0.12, 0.05, "Cloth", subd=0)                                     # sash at the waist
sphere((0, -0.01, 1.08), (0.17, 0.11, 0.17), "Hell")                               # narrow chest
for s in (-1, 1): sphere((s * 0.19, -0.01, 1.19), (0.07, 0.07, 0.06), "Cloth")     # rounded shoulders
limb((0, 0, 1.22), (0, -0.02, 1.36), 0.045, 0.035, "Cloth")                        # thin neck
sphere((0, -0.03, 1.46), (0.10, 0.10, 0.13), "Bone", rot=(-8, 0, 0))               # smooth oval mask
sphere((-0.035, -0.12, 1.48), (0.028, 0.01, 0.032), "Ink", subd=0)                # one eye hole...
sphere((-0.035, -0.125, 1.48), (0.012, 0.006, 0.014), "Flame", subd=0)            # ...with a glow inside
horn = [(0.02, 0.02, 1.55), (0.06, 0.05, 1.68), (0.12, 0.09, 1.80), (0.20, 0.13, 1.90), (0.30, 0.16, 1.96)]
for i in range(len(horn) - 1):                                                     # one great horn sweeping up and back
    limb(horn[i], horn[i + 1], 0.06 * (1 - i / 4.0) + 0.01, 0.06 * (1 - (i + 1) / 4.0) + 0.006, "Ink")
for s in (-1, 1):
    sh = (s * 0.21, -0.01, 1.18); el = (s * 0.28, -0.03, 0.92); hd = (s * 0.32, -0.06, 0.66)
    limb(sh, el, 0.035, 0.03, "Hell"); limb(el, hd, 0.03, 0.025, "Hell")          # long thin arms
    sphere(hd, (0.04, 0.04, 0.045), "Cloth", subd=0)
    limb((hd[0], hd[1] - 0.01, hd[2] - 0.05), (hd[0], hd[1] - 0.01, hd[2] + 0.07), 0.02, 0.02, "Leather")   # grip
    pts, ws = [], []
    for j in range(13):                                                            # a long curved blade sweeping down and out
        t = j / 12
        pts.append((s * (0.32 + 0.52 * t + 0.08 * t * t), -0.07, 0.62 - 0.62 * t + 0.14 * t * t))
        ws.append(0.10 * math.sin(math.pi * min(1.0, 0.15 + t * 0.95)) + 0.008)
    flat_blade(pts, ws, 0.014, "Iron")
done("LordOfWar")

# ======================= The Horned Beast: a hulking ram-horned beast on all fours =======================
cc.parts = []
sphere((0, 0.10, 0.62), (0.36, 0.55, 0.36), "Hell")                                 # massive body
sphere((0, -0.25, 0.80), (0.38, 0.30, 0.34), "Cloth")                               # shaggy dark mane over the shoulders
for s in (-1, 1):
    for y in (-0.28, 0.45):
        limb((s * 0.24, y, 0.45), (s * 0.26, y - 0.04, 0.08), 0.12, 0.09, "Hell")
        cube((s * 0.26, y - 0.07, 0.04), (0.08, 0.09, 0.04), "Ink", bevel=0.02, subd=0)   # cloven hooves
goat_head((0, -0.55, 0.88), 1.6, fur="Hell", horns=False, eyes="Flame")
for s in (-1, 1):
    curled_horn((s * 0.08, -0.52, 1.06), s, 0.22, turns=1.25, up=0.05)              # huge ram horns
for i in range(5):
    cone((0, -0.05 + i * 0.14, 0.98 - 0.04 * i), 0.05, 0.16, "Ink", rot=(-25, 0, 0)) # spine ridges
tail = [(0, 0.62, 0.70), (0, 0.78, 0.60), (0.05, 0.86, 0.42)]
tube(smooth(tail), 0.04, "Hell")
cone((0.05, 0.88, 0.36), 0.05, 0.10, "Ink", rot=(160, 0, 0))
torus((0, -0.47, 0.70), 0.12, 0.025, "Iron", rot=(90, 0, 0))                        # a broken shackle collar
done("HornedBeast")

# ======================= Summoning Circle: a rune ring of standing stones and candles =======================
cc.parts = []
cyl((0, 0, 0.02), 0.50, 0.04, "Stone", subd=0)
torus((0, 0, 0.045), 0.40, 0.018, "Blanket")
torus((0, 0, 0.045), 0.25, 0.014, "Blanket")
for i in range(5):                                                                    # a five-pointed rune star
    a1 = math.radians(90 + i * 72); a2 = math.radians(90 + (i + 2) * 72)
    tube([(0.40 * math.cos(a1), 0.40 * math.sin(a1), 0.045), (0.40 * math.cos(a2), 0.40 * math.sin(a2), 0.045)], 0.012, "Blanket")
for i in range(5):                                                                    # standing stones
    a = math.radians(54 + i * 72)
    cube((0.46 * math.cos(a), 0.46 * math.sin(a), 0.17), (0.05, 0.04, 0.15), "Stone", rot=(0, 0, math.degrees(a)), bevel=0.02, subd=0)
for i in range(5):
    a = math.radians(90 + i * 72)
    candle((0.40 * math.cos(a), 0.40 * math.sin(a), 0.04), h=0.10, r=0.022)
cyl((0, 0, 0.08), 0.08, 0.08, "Cloth", subd=0)                                       # central altar stone
sphere((0, 0, 0.14), (0.05, 0.06, 0.05), "Bone")                                     # a goat skull on it
for s in (-1, 1): curled_horn((s * 0.03, 0.0, 0.17), s, 0.035)
done("SummoningCircle")

# ======================= Initiation Rite token: a small altar, a dagger and candles =======================
cc.parts = []
cube((0, 0, 0.10), (0.26, 0.16, 0.10), "Cloth", bevel=0.02, subd=0)
cube((0, 0, 0.205), (0.28, 0.18, 0.012), "Blanket", bevel=0, subd=0)                # altar cloth
for x in (-0.18, 0.18): candle((x, 0.02, 0.21), h=0.16, r=0.03)
limb((0.02, -0.02, 0.22), (0.02, -0.02, 0.42), 0.012, 0.012, "Leather")              # ritual dagger, point down
cube((0.02, -0.02, 0.21), (0.06, 0.012, 0.012), "Gold", bevel=0, subd=0)
cone((0.02, -0.02, 0.17), 0.02, 0.08, "Iron", rot=(180, 0, 0))
sphere((-0.05, 0.0, 0.24), (0.035, 0.035, 0.03), "Hell", subd=0)                    # an offering
done("InitiationRite")

# ======================= Effigy token: a straw goat effigy on a stake =======================
cc.parts = []
cyl((0, 0, 0.02), 0.20, 0.04, "Wood", subd=0)
limb((0, 0, 0.0), (0, 0, 0.75), 0.02, 0.018, "Wood")                                # stake
sphere((0, 0, 0.42), (0.10, 0.08, 0.16), "Rope")                                     # straw body
limb((-0.20, 0, 0.50), (0.20, 0, 0.50), 0.025, 0.025, "Rope")                        # straw arms
goat_head((0, -0.02, 0.66), 0.7, fur="Rope", horns=False, eyes="Ink")
for s in (-1, 1): straight_horn((s * 0.03, 0.0, 0.73), s, 0.10, mat="Wood", lean=35, back=10)
for z in (0.36, 0.48): torus((0, 0, z), 0.09, 0.008, "Blanket", scale=(1, 0.8, 1))   # red binding cords
done("Effigy")

# ======================= previews =======================
units = ["Goat", "Faust", "TheMidian", "SerpentineSovereign", "LordOfWar", "HornedBeast"]
for i, n in enumerate(units):
    for m in OUT[n]: m.location = ((i - 2.5) * 1.25, 0.1 if i % 2 else -0.1, 0)
for n in ("SummoningCircle", "InitiationRite", "Effigy"):
    for m in OUT[n]: m.location.x = 80
render_preview(OUT_UNITS, (0.0, -7.6, 3.0), (0, 0.0, 0.55), size=(1600, 640), lens=40)
for n in units:
    for m in OUT[n]: m.location.x = 80
for i, n in enumerate(("SummoningCircle", "InitiationRite", "Effigy")):
    for m in OUT[n]: m.location = ((i - 1) * 1.4, 0, 0)
bpy.context.scene.camera.location = (0.0, -4.4, 2.6)
bpy.context.scene.camera.rotation_euler = (Vector((0, 0, 0.2)) - Vector((0.0, -4.4, 2.6))).to_track_quat('-Z', 'Y').to_euler()
bpy.context.scene.render.resolution_x, bpy.context.scene.render.resolution_y = (1300, 600)
bpy.context.scene.render.filepath = OUT_PIECES
bpy.ops.render.render(write_still=True)
print("done")
