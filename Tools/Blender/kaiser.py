# Scripted Consul miniatures (Blender 5.x, headless bpy): the Consul (a great rooster of the Republic) and his legions
# of hens and roosters (Legionary, Centurion, Archer, Cavalry, Bombard, Praetor), plus the Fortress, a Roman stone camp
# whose gate towers ("Count_2") and temple with the eagle standard ("Count_3") show its tier.
# The FBX names stay KaiserRolls (the Consul) and Consul (the Praetor) so the unit ids keep working.
#   python3 kaiser.py <models dir> <preview.png>
import bpy, math, sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
bpy.ops.wm.read_factory_settings(use_empty=True)
import cc_common as cc
from cc_common import *

OUT_DIR = sys.argv[1] if len(sys.argv) > 1 else "/tmp"
OUT_PNG = sys.argv[2] if len(sys.argv) > 2 else "/tmp/kaiser.png"

make_materials({
    "Body":    "#8E1B24",  # faction primary: crimson tunics and cloaks
    "Blanket": "#E2B44C",  # faction secondary: gold trim
    "Hen":     "#EDE3CF",  # cream-white plumage
    "Beak":    "#E3B84A",  # yellow beaks and scaly legs
    "Ink":     "#2A2320",  # eyes, glossy dark tail sickles
    "Iron":    "#B9B4A8",  # helmets, blades
    "Leather": "#5A3A22",
    "Wood":    "#8A6440",
    "Gold":    "#F2B83B",
    "Royal":   "#B8402E",  # combs, wattles, helmet crests
    "Robe":    "#F4EFE4",  # togas and marble
    "Leaf":    "#5E9E4B",  # laurels
    "Rope":    "#E5D5B5",  # scrolls, bowstring
    "Mud":     "#7A4E2E",  # the pony
    "Stone":   "#C9C2B2",  # the camp walls
    "Terra":   "#B0583A",  # terracotta roof tiles
})

def comb(c, k=1.0, lobes=5):
    """A rooster's serrated comb: one flat red blade with overlapping rounded lobes along its top (no gaps)."""
    sphere((c[0], c[1], c[2]), (0.022 * k, 0.11 * k, 0.045 * k), "Royal")
    for i in range(lobes):
        t = i / (lobes - 1)
        y = c[1] - 0.10 * k + t * 0.20 * k
        h = (0.05 + 0.03 * math.sin(t * math.pi)) * k
        sphere((c[0], y, c[2] + 0.02 * k + h * 0.5), (0.02 * k, 0.04 * k, h), "Royal", rot=(-10 + t * 20, 0, 0))

def chicken(k=1.0, fat=1.0, arms=True, crest=True):
    """A plump chicken standing upright in a crimson tunic, front faces -Y: scaly yellow legs and three-toed feet, a
    round breast, wings for arms (their primaries act as hands), a short neck, a beak, wattles and a glossy tail.
    Returns anchor points (head centre, top of head, wingtips)."""
    v = lambda x, y, z: (x * k, y * k, z * k)
    for s in (-1, 1):
        limb(v(s * 0.09, 0.03, 0.26), v(s * 0.10, 0.0, 0.03), 0.024 * k, 0.018 * k, "Beak")           # legs
        sphere(v(s * 0.09, 0.03, 0.26), (0.06 * k, 0.06 * k, 0.06 * k), "Hen", subd=0)                   # feathered thighs
        for a in (-32, 0, 32):
            r = math.radians(a)
            limb(v(s * 0.10, 0.0, 0.02), v(s * 0.10 + math.sin(r) * 0.08, -math.cos(r) * 0.10, 0.012), 0.013 * k, 0.010 * k, "Beak")
        limb(v(s * 0.10, 0.0, 0.02), v(s * 0.10, 0.07, 0.012), 0.012 * k, 0.009 * k, "Beak")             # back toe
    sphere(v(0, 0.04, 0.44), (0.25 * k * fat, 0.29 * k * fat, 0.24 * k), "Hen")                           # round body
    # the tunic: a crimson band round the middle with a gold hem, belted
    shell(v(0, 0.04, 0.42), (0.265 * k * fat, 0.305 * k * fat, 0.235 * k), "Body",
          [(v(0, 0, 0.24), (0, 0, 1)), (v(0, 0, 0.58), (0, 0, -1))], thick=0.015)
    torus(v(0, 0.04, 0.27), 0.235 * k * fat, 0.016 * k, "Blanket", scale=(1, 1.12, 0.8))
    torus(v(0, 0.04, 0.42), 0.262 * k * fat, 0.018 * k, "Leather", scale=(1, 1.12, 0.8))
    # tail: a fan of cream feathers with two glossy dark sickles arching over it
    for i, a in enumerate((-40, -20, 0, 20, 40)):
        sphere(v(math.sin(math.radians(a)) * 0.10, 0.34, 0.56), (0.05 * k, 0.03 * k, 0.15 * k), "Hen", rot=(-30, a * 0.6, 0))
    for s in (-1, 1):
        tube([v(s * 0.03, 0.30, 0.55), v(s * 0.05, 0.40, 0.72), v(s * 0.06, 0.50, 0.68), v(s * 0.06, 0.54, 0.56)], 0.018 * k, "Ink")
    sphere(v(0, -0.05, 0.64), (0.14 * k, 0.14 * k, 0.15 * k), "Hen")                                     # neck ruff
    sphere(v(0, -0.08, 0.80), (0.125 * k, 0.13 * k, 0.13 * k), "Hen")                                     # head
    for s in (-1, 1):
        sphere(v(s * 0.075, -0.17, 0.815), (0.026 * k, 0.02 * k, 0.026 * k), "Ink", subd=0)               # eyes
        sphere(v(s * 0.085, -0.175, 0.825), (0.008 * k, 0.005 * k, 0.008 * k), "Robe", subd=0)          # glints
    cone(v(0, -0.25, 0.79), 0.045 * k, 0.11 * k, "Beak", rot=(96, 0, 0))                                   # beak
    for s in (-1, 1):
        sphere(v(s * 0.022, -0.20, 0.70), (0.028 * k, 0.022 * k, 0.055 * k), "Royal")                     # wattles
    if crest: comb(v(0, -0.07, 0.92), k)
    hands = {}
    if arms:
        for s in (-1, 1):
            sh = v(s * 0.22 * fat, 0.0, 0.54)
            hd = v(s * 0.30 * fat, -0.15, 0.38)
            limb(sh, hd, 0.07 * k, 0.045 * k, "Hen")                                                       # wing
            for j in (-1, 0, 1):                                                                           # primaries, like fingers
                cone((hd[0] + s * 0.01 * k, hd[1] - 0.02 * k + j * 0.02 * k, hd[2] - 0.03 * k), 0.022 * k, 0.08 * k, "Hen", rot=(180 + j * 15, 0, 0))
            hands[s] = hd
    return {"top": v(0, -0.08, 0.93), "head": v(0, -0.08, 0.80), "hands": hands}

def galea(a, k=1.0, crest="Royal", transverse=False):
    """A round legion helmet with cheek guards and a crest, sized to a chicken's head (k scales it with the bird)."""
    h = (a["head"][0], a["head"][1], a["head"][2] + 0.03 * k)
    shell(h, (0.15 * k, 0.155 * k, 0.14 * k), "Iron", [((0, 0, h[2] - 0.01 * k), (0, 0, 1))], thick=0.015)
    torus((h[0], h[1], h[2] - 0.005 * k), 0.15 * k, 0.01 * k, "Iron", scale=(1, 1.03, 1))
    for s in (-1, 1):
        cube((h[0] + s * 0.14 * k, h[1] - 0.04 * k, h[2] - 0.06 * k), (0.012 * k, 0.05 * k, 0.06 * k), "Iron", bevel=0.006, subd=0)   # cheek guards
    if transverse:
        cube((h[0], h[1], h[2] + 0.17 * k), (0.15 * k, 0.025 * k, 0.05 * k), crest, bevel=0.015, subd=1)
    else:
        cube((h[0], h[1] + 0.02 * k, h[2] + 0.17 * k), (0.025 * k, 0.13 * k, 0.05 * k), crest, bevel=0.015, subd=1)
    cyl((h[0], h[1] + 0.02 * k, h[2] + 0.13 * k), 0.02 * k, 0.04 * k, "Iron")

def toga_border(c, r):
    """The crimson border of a toga, draped from the left shoulder across the breast to the right hip, lying on the
    outside of the toga (an ellipsoid shell at centre c with radii r)."""
    cx, cy, cz = c; rx, ry, rz = r[0] + 0.028, r[1] + 0.028, r[2] + 0.028
    pts = []
    for i in range(13):
        t = i / 12
        x = rx * (-0.80 + 1.55 * t)
        z = cz + rz * (0.62 - 1.10 * t)
        q = 1 - (x / rx) ** 2 - ((z - cz) / rz) ** 2
        if q <= 0.02: continue
        pts.append((cx + x, cy - ry * math.sqrt(q), z))
    tube(pts, 0.024, "Body")

def export_one(name, preview_at=None):
    obj = export_groups({name: cc.parts}, os.path.join(OUT_DIR, name + ".fbx"), decimate_over=200, ratio=0.35)[0]
    cc.parts = []
    return obj

placed = []
def place(obj, x, y=0.0):
    obj.location = (x, y, 0); placed.append(obj)

# ======================= Legionary: helmet, big curved scutum, short sword =======================
cc.parts = []
a = chicken(crest=False)
galea(a)
L, R = a["hands"][-1], a["hands"][1]
cube((-0.22, -0.33, 0.42), (0.16, 0.035, 0.25), "Body", rot=(0, 0, 25), bevel=0.03, subd=0)         # scutum, held in front
cube((-0.235, -0.365, 0.42), (0.14, 0.01, 0.012), "Blanket", rot=(0, 0, 25), bevel=0, subd=0)
cube((-0.235, -0.365, 0.42), (0.012, 0.01, 0.22), "Blanket", rot=(0, 0, 25), bevel=0, subd=0)
sphere((-0.24, -0.375, 0.42), (0.045, 0.03, 0.045), "Gold", subd=0)                                # boss
cube((R[0] + 0.02, R[1] - 0.05, R[2] + 0.15), (0.02, 0.012, 0.14), "Iron", bevel=0.004, subd=0)    # gladius
cube((R[0] + 0.02, R[1] - 0.05, R[2] + 0.01), (0.05, 0.02, 0.012), "Gold", bevel=0.004, subd=0)
place(export_one("Legionary"), -2.4)

# ======================= Centurion: transverse crest, red cloak, phalerae, vine staff =======================
cc.parts = []
a = chicken(crest=False)
galea(a, transverse=True)
L, R = a["hands"][-1], a["hands"][1]
shell((0, 0.10, 0.50), (0.30, 0.26, 0.36), "Body", [((0, 0.10, 0), (0, 1, 0))], thick=0.02)       # cloak
for s in (-1, 1): sphere((s * 0.12, -0.24, 0.50), (0.04, 0.02, 0.04), "Gold", subd=0)               # phalerae
sphere((0, -0.27, 0.46), (0.04, 0.02, 0.04), "Gold", subd=0)
limb((R[0] + 0.02, R[1] - 0.04, 0.05), (R[0] + 0.03, R[1] - 0.05, 0.82), 0.015, 0.013, "Wood")       # vine staff
place(export_one("Centurion"), -1.6)

# ======================= Archer: leather cap, recurve bow, quiver =======================
cc.parts = []
a = chicken(crest=False)
h = a["head"]
shell((h[0], h[1], h[2] + 0.03), (0.14, 0.145, 0.13), "Leather", [((0, 0, h[2] + 0.01), (0, 0, 1))], thick=0.015)
cone((h[0], h[1] + 0.06, h[2] + 0.17), 0.025, 0.10, "Royal", rot=(-30, 0, 0))                       # a feather
L, R = a["hands"][-1], a["hands"][1]
bow = [(L[0] - 0.02, L[1] - 0.05, 0.10 + t * 0.62) for t in [i / 10 for i in range(11)]]
bow = [(p[0], p[1] - 0.10 * math.sin((p[2] - 0.10) / 0.62 * math.pi), p[2]) for p in bow]
tube(bow, 0.014, "Wood")
tube([bow[0], (L[0] - 0.02, L[1] - 0.02, 0.41), bow[-1]], 0.004, "Rope")
cyl((0.12, 0.24, 0.55), 0.05, 0.30, "Leather", rot=(20, 0, 0))                                   # quiver
for i in range(3): cone((0.10 + i * 0.02, 0.29, 0.73), 0.02, 0.06, "Royal", rot=(20, 0, 0))
place(export_one("Archer"), -0.8)

# ======================= Cavalry: a rooster eques on a stocky pony with a spear =======================
cc.parts = []
sphere((0, 0.05, 0.40), (0.21, 0.36, 0.20), "Mud")                                                     # a stocky pony
for sx in (-1, 1):
    for sy in (-0.20, 0.28):
        limb((sx * 0.11, sy, 0.34), (sx * 0.12, sy, 0.05), 0.075, 0.06, "Mud")
        cyl((sx * 0.12, sy, 0.03), 0.065, 0.06, "Ink")
limb((0, -0.24, 0.48), (0, -0.38, 0.66), 0.12, 0.10, "Mud")                                             # neck
sphere((0, -0.45, 0.68), (0.10, 0.16, 0.10), "Mud", rot=(-25, 0, 0))                                    # head
for s in (-1, 1):
    sphere((s * 0.07, -0.54, 0.73), (0.015, 0.015, 0.015), "Ink", subd=0)
    cone((s * 0.06, -0.38, 0.80), 0.03, 0.08, "Mud")
for i in range(6): cone((0, -0.34 + i * 0.03, 0.76 - i * 0.03), 0.03, 0.09, "Ink", rot=(-40, 0, 0))   # mane
tube([(0, 0.40, 0.52), (0, 0.48, 0.40), (0, 0.50, 0.25)], 0.03, "Ink")                                  # tail
cube((0, 0.04, 0.62), (0.19, 0.16, 0.025), "Body", bevel=0.02, subd=0)                                  # saddle cloth
cube((0, 0.04, 0.635), (0.195, 0.165, 0.012), "Blanket", bevel=0.01, subd=0)
# the rider: a smaller rooster sitting astride, legs down the pony's sides
n0 = len(cc.parts)
r = chicken(0.72, arms=True, crest=False)
for o in cc.parts[n0:]: o.location.z += 0.50; o.location.y += 0.02
galea({"head": (0, 0.02 - 0.08 * 0.72, 0.50 + 0.80 * 0.72)}, 0.72)
limb((0.22, 0.30, 0.80), (0.22, -0.75, 1.05), 0.015, 0.012, "Wood")                                      # spear
cone((0.22, -0.80, 1.065), 0.025, 0.10, "Iron", rot=(-76, 0, 0))
cube((0.22, -0.62, 1.03), (0.004, 0.06, 0.04), "Body", rot=(14, 0, 0), bevel=0, subd=0)                  # pennant
place(export_one("Cavalry"), 0.2)

# ======================= Bombard: a Roman onager (stone thrower), with its gunner =======================
cc.parts = []
for s in (-1, 1):
    cube((s * 0.16, 0.0, 0.08), (0.035, 0.38, 0.035), "Wood", bevel=0.008, subd=0)                     # base rails
    cube((s * 0.16, -0.05, 0.28), (0.03, 0.03, 0.20), "Wood", bevel=0.006, subd=0)                     # uprights
    torus((s * 0.20, -0.25, 0.10), 0.08, 0.022, "Wood", rot=(0, 90, 0))                                 # small wheels
    torus((s * 0.20, 0.25, 0.10), 0.08, 0.022, "Wood", rot=(0, 90, 0))
for y in (-0.30, 0.30): cube((0, y, 0.08), (0.19, 0.03, 0.03), "Wood", bevel=0.006, subd=0)
cube((0, -0.05, 0.46), (0.19, 0.035, 0.03), "Wood", bevel=0.006, subd=0)                              # crossbeam (buffer)
cyl((0, 0.18, 0.12), 0.06, 0.30, "Rope", rot=(0, 90, 0))                                             # twisted-rope torsion skein
limb((0, 0.18, 0.12), (0, -0.04, 0.62), 0.025, 0.02, "Wood")                                           # throwing arm, cocked upright
sphere((0, -0.06, 0.66), (0.07, 0.07, 0.04), "Leather", subd=0)                                       # sling cup
sphere((0, -0.06, 0.69), (0.05, 0.05, 0.05), "Stone", subd=0)                                         # a stone in it
for p in [(0.32, -0.15, 0.05), (0.38, -0.08, 0.05), (0.35, -0.12, 0.11)]:
    sphere(p, (0.05, 0.05, 0.05), "Stone", subd=0)
n0 = len(cc.parts)
a = chicken(0.8, crest=False)
for o in cc.parts[n0:]: o.location.x += -0.44; o.location.y += 0.15
galea({"head": (-0.44, 0.15 - 0.08 * 0.8, 0.80 * 0.8)}, 0.8, crest="Body")
place(export_one("Bombard"), 1.3)

# ======================= Praetor (FBX "Consul"): toga with a crimson border, laurel wreath, a scroll =======================
cc.parts = []
a = chicken(1.0, 1.05)
shell((0, 0.03, 0.44), (0.29, 0.32, 0.27), "Robe", [((0, 0, 0.18), (0, 0, 1)), ((0, 0, 0.60), (0, 0, -1))], thick=0.02)   # toga
toga_border((0, 0.03, 0.44), (0.29, 0.32, 0.27))
torus((0, -0.08, 0.88), 0.12, 0.016, "Leaf")                                                              # laurel wreath
for i in range(12):
    ang = i / 12 * math.tau
    cone((0.12 * math.cos(ang), -0.08 + 0.12 * math.sin(ang), 0.89), 0.02, 0.05, "Leaf", rot=(0, 70, math.degrees(ang)))
R = a["hands"][1]
cyl((R[0], R[1] - 0.05, R[2] + 0.0), 0.035, 0.20, "Rope", rot=(0, 90, 20))                                # scroll
for s in (-1, 1): sphere((R[0] + s * 0.09, R[1] - 0.05 - s * 0.03, R[2]), (0.026, 0.026, 0.04), "Wood", subd=0)
place(export_one("Consul"), 2.2)

# ======================= The Consul (FBX "KaiserRolls"): a great rooster in a toga and crimson cloak, gold laurels, eagle sceptre =======================
cc.parts = []
a = chicken(1.18, 1.15)
k = 1.18
shell((0, 0.03 * k, 0.44 * k), (0.31 * k, 0.35 * k, 0.28 * k), "Robe", [((0, 0, 0.20 * k), (0, 0, 1)), ((0, 0, 0.62 * k), (0, 0, -1))], thick=0.02)   # toga
toga_border((0, 0.03 * k, 0.44 * k), (0.31 * k, 0.35 * k, 0.28 * k))
shell((0, 0.12 * k, 0.56 * k), (0.34 * k, 0.30 * k, 0.40 * k), "Body", [((0, 0.12 * k, 0), (0, 1, 0))], thick=0.025)    # cloak
sphere((0.20 * k, -0.18 * k, 0.60 * k), (0.04, 0.02, 0.04), "Gold", subd=0)                                  # cloak brooch
torus((0, -0.08 * k, 0.88 * k), 0.13 * k, 0.018, "Gold")                                                     # gold laurel crown
for i in range(14):
    ang = i / 14 * math.tau
    if abs(math.sin(ang) + 1) < 0.15: continue                                                               # an open gap at the front
    cone((0.13 * k * math.cos(ang), -0.08 * k + 0.13 * k * math.sin(ang), 0.895 * k), 0.022, 0.06, "Gold", rot=(0, 70, math.degrees(ang)))
R = a["hands"][1]
limb((R[0] + 0.02, R[1] - 0.04, 0.04), (R[0] + 0.03, R[1] - 0.05, 1.20), 0.018, 0.016, "Wood")              # ivory-and-wood sceptre
cyl((R[0] + 0.03, R[1] - 0.05, 1.22), 0.03, 0.04, "Gold")
sphere((R[0] + 0.03, R[1] - 0.05, 1.29), (0.05, 0.03, 0.05), "Gold", subd=0)                                  # the eagle on top
for s in (-1, 1): cone((R[0] + 0.03 + s * 0.06, R[1] - 0.05, 1.31), 0.025, 0.10, "Gold", rot=(0, s * 70, 0))
place(export_one("KaiserRolls"), 3.4)

# ======================= Fortress: a Roman stone camp. Count_2: gate towers with tiled roofs; Count_3: a temple and the eagle standard =======================
cc.parts = []
cube((0, 0, 0.26), (0.44, 0.44, 0.26), "Stone", bevel=0.02, subd=0)                                    # the walls
for sx in (-1, 1):
    for i in range(5):
        cube((sx * 0.42, -0.34 + i * 0.17, 0.57), (0.035, 0.05, 0.05), "Stone", bevel=0.005, subd=0)    # merlons
        cube((-0.34 + i * 0.17, sx * 0.42, 0.57), (0.05, 0.035, 0.05), "Stone", bevel=0.005, subd=0)
for i in range(4):                                                                                    # courses of ashlar
    cube((0, -0.445, 0.08 + i * 0.12), (0.44, 0.004, 0.006), "Leather", bevel=0, subd=0)
cube((0, -0.45, 0.17), (0.12, 0.02, 0.17), "Wood", bevel=0.01, subd=0)                                 # gate
cyl((0, -0.45, 0.34), 0.12, 0.03, "Stone", rot=(90, 0, 0))                                             # the arch over it
cyl((0, -0.46, 0.34), 0.12, 0.02, "Wood", rot=(90, 0, 0))
cube((0, -0.47, 0.49), (0.16, 0.012, 0.05), "Robe", bevel=0, subd=0)                                    # inscribed lintel
cyl((0.32, -0.32, 0.86), 0.012, 0.6, "Wood")
cube((0.32, -0.32, 1.06), (0.10, 0.006, 0.012), "Wood", bevel=0, subd=0)                               # vexillum crossbar
cube((0.32, -0.32, 0.97), (0.09, 0.006, 0.08), "Body", bevel=0, subd=0)                                 # hanging banner
cube((0.32, -0.33, 0.97), (0.06, 0.004, 0.01), "Blanket", bevel=0, subd=0)
base = list(cc.parts)
cc.parts = []
for sx in (-1, 1):                                                                                    # square gate towers, red-tiled
    for sy in (-1, 1):
        cube((sx * 0.44, sy * 0.44, 0.42), (0.13, 0.13, 0.42), "Stone", bevel=0.015, subd=0)
        cube((sx * 0.44, sy * 0.44 - 0.135 * sy, 0.62), (0.03, 0.004, 0.05), "Ink", bevel=0, subd=0)     # arrow slit
        cyl((sx * 0.44, sy * 0.44, 0.95), 0.20, 0.22, "Terra", rot=(0, 0, 45), verts=4, taper=0.0)   # pyramid tile roof
t2 = list(cc.parts)
cc.parts = []
# a small marble temple in the middle: podium, steps, columns and a pediment with a terracotta roof
cube((0, 0.10, 0.60), (0.24, 0.30, 0.06), "Robe", bevel=0.01, subd=0)
for i in range(3): cube((0, -0.22 - i * 0.03, 0.56 - i * 0.03), (0.20, 0.02, 0.012), "Robe", bevel=0, subd=0)
for x in (-0.18, -0.06, 0.06, 0.18):
    cyl((x, -0.14, 0.86), 0.028, 0.46, "Robe", verts=12)
    cyl((x, 0.34, 0.86), 0.028, 0.46, "Robe", verts=12)
for y in (-0.02, 0.10, 0.22):
    for x in (-0.18, 0.18): cyl((x, y, 0.86), 0.028, 0.46, "Robe", verts=12)
cube((0, 0.10, 1.11), (0.24, 0.30, 0.03), "Robe", bevel=0.005, subd=0)                                  # entablature
cube((0, 0.10, 1.20), (0.22, 0.31, 0.09), "Terra", rot=(0, 45, 0), bevel=0.005, subd=0)                 # gabled roof
cube((0, -0.215, 1.18), (0.17, 0.005, 0.05), "Robe", bevel=0, subd=0)                                   # pediment face
cyl((0, 0.10, 1.55), 0.015, 0.50, "Wood")                                                               # the aquila standard
sphere((0, 0.10, 1.82), (0.07, 0.03, 0.05), "Gold", subd=0)
for s in (-1, 1): cone((s * 0.07, 0.10, 1.85), 0.03, 0.12, "Gold", rot=(0, s * 70, 0))
cube((0.10, 0.10, 1.62), (0.09, 0.006, 0.10), "Body", bevel=0, subd=0)
cube((0.10, 0.094, 1.62), (0.06, 0.004, 0.012), "Blanket", bevel=0, subd=0)
t3 = list(cc.parts)
objs = export_groups({"Fortress": base, "Count_2": t2, "Count_3": t3}, os.path.join(OUT_DIR, "Fortress.fbx"), decimate_over=600, ratio=0.5)
for o in objs: o.location.x += 4.8
cc.parts = []
render_preview(OUT_PNG, (1.2, -7.0, 2.8), (1.2, 0.0, 0.5), size=(1400, 600), lens=34)
print("done")
