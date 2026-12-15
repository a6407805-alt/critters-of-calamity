# NOTE: the unit models here were superseded by ref_units.py (run it after this script).
# Scripted Toadstool Apothecaries miniatures (Blender 5.x, headless bpy): the Frog (a poison dart frog, with a
# Mushroom Hat that only shows while worn), the Toad Alchemist, the Garden building, and the Seed and Mushroom Tokens.
#   python3 toads.py <models dir> <preview.png>
import bpy, math, sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
bpy.ops.wm.read_factory_settings(use_empty=True)
import cc_common as cc
from cc_common import *

OUT_DIR = sys.argv[1] if len(sys.argv) > 1 else "/tmp"
OUT_PNG = sys.argv[2] if len(sys.argv) > 2 else "/tmp/toads.png"

make_materials({
    "Body":    "#E0702A",  # faction primary: poison-dart orange
    "Blanket": "#3BB0C9",  # secondary: bright blue legs and markings
    "Cloth":   "#5A3418",  # the Toad's robe (game: primary toward ink)
    "Royal":   "#C1272D",  # toadstool caps
    "Bone":    "#F1E9D2",  # cap spots, eye whites
    "Fleece":  "#EADFC8",  # mushroom stems
    "Ink":     "#2A2320",
    "Leather": "#6B4A2E",
    "Gold":    "#D8B04A",
    "Glow":    "#B070FF",  # potion
    "Earth":   "#5B4230",
    "Wood":    "#8A6440",
    "Leaf":    "#5E9E4B",
})

def spots(cx, cy, cz, R, H, n, size, rings=(0.35, 0.65)):
    """White spots sitting on a domed cap (centre cx,cy,cz, radius R, height H)."""
    for i in range(n):
        a = i * 2.39996
        rr = R * rings[i % len(rings)]
        z = cz + H * math.sqrt(max(0.0, 1 - (rr / R) ** 2))
        sphere((cx + rr * math.cos(a), cy + rr * math.sin(a), z + 0.002), (size, size, size * 0.55), "Bone", subd=0)

def toadstool(x, y, z, s, cap="Royal"):
    """A small toadstool: stem, domed cap with white spots."""
    cyl((x, y, z + 0.10 * s), 0.045 * s, 0.20 * s, "Fleece", taper=0.8)
    shell((x, y, z + 0.19 * s), (0.14 * s, 0.14 * s, 0.10 * s), cap, keep=[((x, y, z + 0.19 * s), (0, 0, 1))], thick=0.02 * s)
    spots(x, y, z + 0.19 * s, 0.14 * s, 0.10 * s, 6, 0.024 * s, (0.0, 0.5, 0.55))

# ======================= the Frog (front faces -Y, ~0.6 tall, squat) =======================
cc.parts = []
sphere((0, 0.02, 0.22), (0.22, 0.26, 0.17), "Body", rot=(-12, 0, 0))                 # plump body
sphere((0, -0.16, 0.30), (0.17, 0.13, 0.12), "Body")                                 # head
sphere((0, -0.20, 0.25), (0.15, 0.10, 0.05), "Blanket")                              # pale-blue throat
for s in (-1, 1):
    sphere((s * 0.10, -0.20, 0.40), (0.07, 0.07, 0.07), "Bone")                       # bulging eyes
    sphere((s * 0.115, -0.25, 0.41), (0.04, 0.03, 0.045), "Ink", subd=0)
    # folded back legs, blue
    sphere((s * 0.20, 0.12, 0.14), (0.09, 0.15, 0.09), "Blanket", rot=(0, 0, s * 20))
    limb((s * 0.24, 0.02, 0.06), (s * 0.30, -0.10, 0.03), 0.04, 0.03, "Blanket")
    for a in (-25, 0, 25):
        r = math.radians(a)
        sphere((s * 0.30 + math.sin(r) * 0.07, -0.12 - math.cos(r) * 0.07, 0.02), (0.025, 0.025, 0.015), "Blanket", subd=0)
    # front legs
    limb((s * 0.12, -0.12, 0.18), (s * 0.15, -0.22, 0.03), 0.035, 0.03, "Blanket")
    for a in (-30, 0, 30):
        r = math.radians(a)
        sphere((s * 0.15 + math.sin(r) * 0.05, -0.24 - math.cos(r) * 0.04, 0.015), (0.02, 0.02, 0.012), "Blanket", subd=0)
# black poison markings on the back
for (x, y, z, r) in [(0.0, 0.06, 0.38, 0.05), (0.10, 0.12, 0.33, 0.04), (-0.11, 0.0, 0.34, 0.04), (0.06, -0.06, 0.39, 0.03), (-0.04, 0.18, 0.33, 0.035)]:
    sphere((x, y, z), (r, r, r * 0.4), "Ink", subd=0)
cube((0, -0.28, 0.27), (0.07, 0.01, 0.008), "Ink", bevel=0, subd=0)                   # mouth line
frog = list(cc.parts)
cc.parts = []
# the Mushroom Hat (Gear_mushroom_hat): shown only while the Frog wears one
cyl((0, -0.12, 0.47), 0.04, 0.08, "Fleece")
shell((0, -0.12, 0.50), (0.17, 0.17, 0.11), "Royal", keep=[((0, -0.12, 0.50), (0, 0, 1))], thick=0.02)
spots(0, -0.12, 0.50, 0.17, 0.11, 6, 0.028, (0.0, 0.5, 0.6))
hat = list(cc.parts)
objs = export_groups({"Frog": frog, "Gear_mushroom_hat": hat}, os.path.join(OUT_DIR, "Frog.fbx"), decimate_over=200, ratio=0.4)
for o in objs: o.location.x = -1.4
cc.parts = []

# ======================= the Toad Alchemist (~1.2 tall, sitting upright in a robe) =======================
sphere((0, 0.05, 0.40), (0.34, 0.32, 0.34), "Cloth")                                  # robed body
cyl((0, 0.05, 0.12), 0.36, 0.20, "Cloth", taper=0.9)                                  # robe hem
cube((0, -0.27, 0.40), (0.04, 0.02, 0.20), "Gold", bevel=0.01)                        # robe trim
sphere((0, -0.05, 0.72), (0.30, 0.26, 0.20), "Body")                                  # wide warty head
sphere((0, -0.18, 0.66), (0.26, 0.12, 0.09), "Blanket")                               # throat
for i in range(14):                                                                   # warts
    a = i * 2.2; z = 0.70 + 0.12 * math.sin(i * 1.3)
    sphere((0.27 * math.cos(a) * 0.9, -0.05 + 0.24 * math.sin(a) * 0.9, z), (0.03, 0.03, 0.03), "Leather", subd=0)
for s in (-1, 1):
    sphere((s * 0.15, -0.16, 0.86), (0.08, 0.08, 0.08), "Bone")                       # heavy-lidded eyes
    sphere((s * 0.17, -0.22, 0.86), (0.045, 0.03, 0.03), "Ink", subd=0)
    cube((s * 0.15, -0.20, 0.905), (0.09, 0.04, 0.015), "Body", rot=(15, 0, 0), bevel=0.01)
    # spectacles
    torus((s * 0.15, -0.25, 0.86), 0.06, 0.008, "Gold", rot=(90, 0, 0))
    # sleeves and webbed hands
    limb((s * 0.30, -0.02, 0.52), (s * 0.30, -0.24, 0.40), 0.09, 0.07, "Cloth")
    sphere((s * 0.30, -0.30, 0.40), (0.07, 0.06, 0.05), "Blanket")
    # big feet poking out of the robe
    sphere((s * 0.16, -0.28, 0.04), (0.11, 0.14, 0.04), "Blanket")
cube((0, -0.29, 0.73), (0.14, 0.01, 0.01), "Ink", bevel=0, subd=0)                     # wide mouth
# a potion flask in the right hand, a satchel at the hip
sphere((-0.30, -0.36, 0.50), (0.08, 0.08, 0.09), "Glow")
cyl((-0.30, -0.36, 0.62), 0.025, 0.08, "Bone")
cyl((-0.30, -0.36, 0.67), 0.03, 0.03, "Wood")
cube((0.30, 0.0, 0.26), (0.10, 0.06, 0.10), "Leather", bevel=0.02)
limb((0.20, -0.20, 0.62), (0.32, 0.02, 0.36), 0.012, 0.012, "Leather")
# a broad toadstool hat
cyl((0, -0.04, 0.90), 0.06, 0.06, "Fleece")
shell((0, -0.04, 0.91), (0.34, 0.34, 0.18), "Royal", keep=[((0, -0.04, 0.91), (0, 0, 1))], thick=0.03)
spots(0, -0.04, 0.91, 0.34, 0.18, 9, 0.045, (0.0, 0.45, 0.72))
objs = export_groups({"ToadAlchemist": cc.parts}, os.path.join(OUT_DIR, "ToadAlchemist.fbx"), decimate_over=200, ratio=0.4)
for o in objs: o.location.x = -0.5
cc.parts = []

# ======================= the Garden: a tilled plot with a twig fence and toadstools =======================
cyl((0, 0, 0.04), 0.42, 0.08, "Earth", verts=24)
for i in range(3):                                                                    # furrows
    cube((0, -0.2 + 0.2 * i, 0.09), (0.30, 0.035, 0.025), "Earth", bevel=0.02)
for i in range(16):                                                                   # twig fence
    a = i / 16 * math.tau
    cyl((0.44 * math.cos(a), 0.44 * math.sin(a), 0.12), 0.018, 0.22, "Wood")
torus((0, 0, 0.18), 0.44, 0.012, "Wood")
torus((0, 0, 0.09), 0.44, 0.012, "Wood")
toadstool(-0.18, 0.12, 0.08, 1.1)
toadstool(0.15, -0.10, 0.08, 0.8, "Body")
toadstool(0.20, 0.18, 0.08, 0.6)
for (x, y) in [(-0.05, -0.22), (0.05, 0.05), (-0.25, -0.10)]:
    cone((x, y, 0.13), 0.03, 0.10, "Leaf", rot=(15, 0, 0))
    cone((x + 0.03, y, 0.12), 0.025, 0.08, "Leaf", rot=(-15, 20, 0))
objs = export_groups({"Garden": cc.parts}, os.path.join(OUT_DIR, "Garden.fbx"), decimate_over=150, ratio=0.4)
for o in objs: o.location.x = 0.5
cc.parts = []

# ======================= Seed Token: a seed sprouting from a soil disc =======================
cyl((0, 0, 0.03), 0.20, 0.06, "Earth", verts=20)
sphere((0, 0, 0.09), (0.07, 0.05, 0.05), "Wood", rot=(0, 30, 0))
limb((0.02, 0, 0.12), (0.03, -0.02, 0.22), 0.012, 0.01, "Leaf")
cone((0.06, -0.02, 0.23), 0.03, 0.07, "Leaf", rot=(0, 70, 0))
cone((0.0, -0.02, 0.23), 0.03, 0.07, "Leaf", rot=(0, -70, 0))
objs = export_groups({"Seed": cc.parts}, os.path.join(OUT_DIR, "Seed.fbx"), decimate_over=100, ratio=0.4)
for o in objs: o.location.x = 1.2
cc.parts = []

# ======================= Mushroom Token: a fat toadstool on a soil disc =======================
cyl((0, 0, 0.03), 0.20, 0.06, "Earth", verts=20)
toadstool(0, 0, 0.06, 1.3)
objs = export_groups({"Mushroom": cc.parts}, os.path.join(OUT_DIR, "Mushroom.fbx"), decimate_over=100, ratio=0.4)
for o in objs: o.location.x = 1.7
render_preview(OUT_PNG, (0.1, -4.0, 1.4), (0.1, 0.0, 0.35), size=(1100, 600), lens=40)
print("done")
