# Scripted buildings and tokens for the Carnivorous Queen and the Glacier Kingdom (Blender 5.x, headless bpy):
# Chrysalis (nest), Igloo, Frozen Harbor, Egg Token, Snowfall Tokens (Levels 1-3) and the Iceberg Wall.
# Buildings sit on a ~1.0 footprint, tokens on a ~0.6 disc; the Iceberg Wall runs along X (the game turns it to the edge).
#   python3 new_pieces.py <outdir> <preview.png>
import bpy, math, sys, os, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
bpy.ops.wm.read_factory_settings(use_empty=True)
import cc_common as cc
from cc_common import *

OUT_DIR = sys.argv[1] if len(sys.argv) > 1 else "/tmp"
OUT_PNG = sys.argv[2] if len(sys.argv) > 2 else "/tmp/new_pieces.png"
random.seed(11)

make_materials({
    "Body":    "#4F6B2E",
    "Blanket": "#C9B23A",
    "Ink":     "#2A2320",
    "Wood":    "#8A6440",
    "Silk":    "#EDE6D6",
    "Ice":     "#BFE3F2",
    "Snow":    "#F6FAFC",
    "Water":   "#68B5D6",
})
placed = []

def keep(name, path, ratio=0.35):
    m = export_groups({name: cc.parts}, os.path.join(OUT_DIR, path), decimate_over=300, ratio=ratio)[0]
    m.location.x = 20 + len(placed) * 3
    placed.append(m)
    return m

# ======================= Chrysalis (building): a silk-shrouded nest of twigs =======================
cc.parts = []
for i in range(9):
    a = i / 9 * 2 * math.pi
    limb((0.34 * math.cos(a), 0.34 * math.sin(a), 0.0), (0.06 * math.cos(a + 0.9), 0.06 * math.sin(a + 0.9), 0.46), 0.03, 0.012, "Wood")
sphere((0, 0, 0.10), (0.27, 0.27, 0.10), "Silk")
sphere((0, 0, 0.28), (0.13, 0.13, 0.16), "Silk")                                     # silk shroud gathered on the twigs
for k in range(5):
    torus((0, 0, 0.08 + k * 0.05), 0.30 - k * 0.04, 0.008, "Silk", rot=(random.uniform(-12, 12), random.uniform(-12, 12), 0))
for s in (-1, 1):
    sphere((s * 0.16, -0.18, 0.12), (0.06, 0.05, 0.05), "Blanket")                    # eggs tucked in the nest
keep("Chrysalis", "Chrysalis.fbx")

# ======================= Igloo: a dome of snow blocks with an entrance tunnel =======================
cc.parts = []
shell((0, 0, 0), (0.36, 0.36, 0.34), "Snow", [((0, 0, 0.0), (0, 0, 1))], thick=0.04)
for row in range(4):                                                                  # block seams
    z = 0.06 + row * 0.075
    rr = 0.36 * math.sqrt(max(0.0, 1 - (z / 0.34) ** 2)) + 0.004
    torus((0, 0, z), rr, 0.006, "Ice")
cyl((0, -0.34, 0.09), 0.11, 0.18, "Snow", rot=(90, 0, 0))                              # entrance tunnel
cyl((0, -0.435, 0.09), 0.075, 0.02, "Ink", rot=(90, 0, 0))                             # doorway
cyl((0, 0, 0.35), 0.03, 0.04, "Body")                                                  # owner's chimney cap
keep("Igloo", "Igloo.fbx")

# ======================= Frozen Harbor: an ice pier with mooring posts, a flag and a moored ice floe =======================
cc.parts = []
cube((0, 0.05, 0.05), (0.34, 0.20, 0.05), "Ice", bevel=0.02)                            # pier deck
for x in (-0.28, 0.0, 0.28):
    for y in (-0.12, 0.22):
        cyl((x, y, 0.02), 0.03, 0.12, "Wood")
cyl((0.30, -0.16, 0.20), 0.012, 0.38, "Wood")                                            # flagpole
cube((0.38, -0.16, 0.33), (0.08, 0.008, 0.05), "Body", bevel=0.005, subd=0)              # flag in the owner's color
cube((-0.10, -0.38, 0.03), (0.20, 0.12, 0.03), "Snow", rot=(0, 0, 12), bevel=0.02)      # moored floe
cyl((-0.10, -0.38, 0.01), 0.24, 0.01, "Water")
tube([(-0.25, -0.12, 0.10), (-0.20, -0.30, 0.06)], 0.006, "Silk")                       # mooring rope
keep("FrozenHarbor", "FrozenHarbor.fbx")

# ======================= Egg Token: a clutch of three eggs on a leaf of silk =======================
cc.parts = []
cyl((0, 0, 0.01), 0.24, 0.02, "Silk")
for i, (x, y, s) in enumerate(((-0.08, 0.02, 1.0), (0.08, 0.03, 0.9), (0.0, -0.08, 1.1))):
    sphere((x, y, 0.09 * s), (0.07 * s, 0.07 * s, 0.10 * s), "Blanket")
    sphere((x + 0.02, y - 0.03, 0.12 * s), (0.015, 0.015, 0.015), "Body", subd=0)        # spots
keep("Egg", "Egg.fbx")

# ======================= Snowfall Tokens: drifts that grow with the level =======================
def drift(level):
    # Level 1 is a low drift; each level stacks one more tier, so Level 2 and 3 stand clearly taller.
    cc.parts = []
    for i in range(5):                                                                # base drift
        a = i * 2.4
        r = 0.08 - i * 0.006
        sphere((0.07 * math.cos(a) * (i > 0), 0.07 * math.sin(a) * (i > 0), r * 0.55), (r * 1.7, r * 1.5, r * 0.9), "Snow")
    z = 0.07
    for t in range(1, level):                                                         # stacked tiers
        r = 0.10 - t * 0.022
        sphere((0, 0, z + r * 0.9), (r * 1.25, r * 1.25, r), "Snow")
        z += r * 1.7
    for k in range(3):                                                                # one snowflake crown on top
        cube((0, 0, z + 0.05), (0.05, 0.007, 0.007), "Ice", rot=(0, 0, k * 60), bevel=0.0, subd=0)
    for i in range(level):                                                            # level studs around the base
        a = i * 2 * math.pi / 3
        sphere((0.15 * math.cos(a), 0.15 * math.sin(a), 0.03), (0.025, 0.025, 0.025), "Ice", subd=1)
    keep(f"Snowfall{level}", f"Snowfall{level}.fbx")
for lv in (1, 2, 3):
    drift(lv)

# ======================= Iceberg Wall: a jagged ice ridge running along X =======================
cc.parts = []
for i in range(7):
    x = -0.45 + i * 0.15
    h = 0.20 + random.uniform(0.0, 0.14) + (0.06 if i in (2, 4) else 0)
    cube((x, 0, h / 2), (0.085, 0.07 + random.uniform(0, 0.02), h / 2), "Ice", rot=(random.uniform(-6, 6), random.uniform(-8, 8), random.uniform(-15, 15)), bevel=0.02)
    cone((x + 0.02, 0, h + 0.04), 0.05, 0.10, "Snow", rot=(random.uniform(-10, 10), 0, 0))
cube((0, 0, 0.02), (0.52, 0.10, 0.02), "Snow", bevel=0.02)
keep("IcebergWall", "IcebergWall.fbx")

# ======================= preview =======================
xs = [-1.6, -0.6, 0.5, 1.5, -1.3, -0.5, 0.3, 1.2]
ys = [0.6, 0.6, 0.6, 0.6, -0.6, -0.6, -0.6, -0.6]
for m, x, y in zip(placed, xs, ys): m.location = (x, y, 0)
render_preview(OUT_PNG, (0.0, -4.6, 2.6), (0, 0.0, 0.2))
print("done")
