# Scripted Capybara Trader miniature (Blender 5.x, headless bpy), from the trader concept art:
# a calm capybara in a blue quilted blanket with fleece trim and a leather border, a wooden yoke bar in its teeth,
# pulling a boat-shaped sled of goods (sacks, a brass-bound chest, a lantern, a rolled bundle, a jug, a red rug).
#   python3 capybara_trader.py <out.fbx> <preview.png>
import bpy, math, sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
bpy.ops.wm.read_factory_settings(use_empty=True)
import cc_common as cc
from cc_common import *

OUT_FBX = sys.argv[1] if len(sys.argv) > 1 else "/tmp/CapybaraTrader.fbx"
OUT_PNG = sys.argv[2] if len(sys.argv) > 2 else "/tmp/trader.png"

make_materials({
    "Body":    "#9C6B3B",  # capybara fur (the game keeps the capybaras brown)
    "Belly":   "#B98A5A",
    "Quilted": "#7D9BC4",  # the blue quilted blanket
    "Stitch":  "#EEF1F4",  # its white diamond stitching
    "Fleece":  "#EADFC6",  # cream fleece trim
    "Leather": "#5A3A22",
    "Ink":     "#2A2320",
    "Wood":    "#8A6440",
    "Mud":     "#7A4E2E",  # the clay jug
    "Rope":    "#E5D5B5",  # sacks
    "Royal":   "#B23A2E",  # the hanging rug
    "Blanket": "#5BC0BE",  # the rolled teal bundle (faction secondary)
    "Flame":   "#F7C948",
    "Gold":    "#D9A441",
})
cc.parts = []

# ---------------- the capybara (front faces -Y) ----------------
BC = (0, 0.02, 0.60)
sphere(BC, (0.37, 0.64, 0.36), "Body")                                            # long barrel body
sphere((0, -0.02, 0.48), (0.30, 0.52, 0.24), "Belly")
# the same flat, boxy capybara face as the other capybara miniatures: blunt head, square muzzle, sleepy line eyes
cube((0, -0.74, 0.80), (0.19, 0.24, 0.20), "Body", rot=(-10, 0, 0), bevel=0.075)
cube((0, -0.96, 0.71), (0.16, 0.09, 0.125), "Body", rot=(-10, 0, 0), bevel=0.055)
for s in (-1, 1):
    sphere((s * 0.06, -1.05, 0.74), (0.022, 0.012, 0.016), "Ink", subd=0)                  # nostrils
    cube((s * 0.125, -0.93, 0.88), (0.05, 0.012, 0.01), "Ink", rot=(-10, 0, -8 * s), bevel=0, subd=0)   # sleepy eyes
    sphere((s * 0.14, -0.62, 1.00), (0.055, 0.035, 0.048), "Body")                 # small round ears
# sturdy short legs, each foot with three dark claws
for s in (-1, 1):
    for y in (-0.36, 0.42):
        cyl((s * 0.22, y, 0.22), 0.12, 0.44, "Body", taper=0.85, subd=1)
        sphere((s * 0.22, y - 0.04, 0.04), (0.12, 0.14, 0.05), "Body", subd=1)
        for t in (-1, 0, 1):
            cone((s * 0.22 + t * 0.05, y - 0.17, 0.03), 0.022, 0.09, "Ink", rot=(-95, 0, 0))

# ---------------- the quilted blanket ----------------
# a shell over the back, a leather border under a fleece roll all the way round, white diamond stitching on top
_bl = shell(BC, (0.40, 0.50, 0.385), "Quilted", [((0, 0, BC[2] - 0.20), (0, 0, 1))], thick=0.035)
from mathutils.bvhtree import BVHTree
from mathutils import Vector
_bvh = BVHTree.FromObject(_bl, bpy.context.evaluated_depsgraph_get())   # the stitches sit exactly on the blanket
def edge_ring(rx, ry, z, lift=0.0):
    # follow the ellipsoid's outline at height z
    f = math.sqrt(max(0.0, 1 - ((z - BC[2]) / 0.385) ** 2)); rx *= f; ry *= f
    pts = []
    for i in range(49):
        a = 2 * math.pi * i / 48
        pts.append((rx * math.cos(a), BC[1] + ry * math.sin(a), z + lift))
    return pts
tube(edge_ring(0.455, 0.555, BC[2] - 0.20), 0.045, "Leather")                        # leather border
tube(edge_ring(0.445, 0.545, BC[2] - 0.15), 0.045, "Fleece")                            # fleece trim
RX, RY, RZ = 0.435, 0.535, 0.42
def on_top(x, y):
    hit = _bvh.ray_cast(Vector((x - _bl.location.x, BC[1] + y - _bl.location.y, 3.0 - _bl.location.z)), Vector((0, 0, -1)))
    return hit[0].z + _bl.location.z if hit[0] is not None else None
for d in (-1, 1):
    for k in range(-4, 5):
        pts = []
        for i in range(48):
            u = -1 + 2 * i / 47
            x = u * RX * 0.92
            y = (u * d * 0.75 + k * 0.24) * RY
            z = on_top(x, y)
            if z is not None and z > BC[2] - 0.08 and abs(y) < RY * 0.80:
                pts.append((x, BC[1] + y, z + 0.003))
            elif len(pts) > 2:
                break
        if len(pts) > 2: tube(pts, 0.006, "Stitch")
# breast strap of the harness
tube([(-0.37, -0.30, 0.66), (-0.30, -0.44, 0.52), (0, -0.52, 0.46), (0.30, -0.44, 0.52), (0.37, -0.30, 0.66)], 0.035, "Leather")

# ---------------- yoke bar and shafts ----------------
cyl((0, -1.00, 0.68), 0.035, 0.66, "Wood", rot=(0, 90, 0))                          # bar held in the teeth
for s in (-1, 1):
    cyl((s * 0.33, -1.00, 0.68), 0.045, 0.05, "Gold", rot=(0, 90, 0))              # brass caps
    tube([(s * 0.33, -1.00, 0.68), (s * 0.45, -0.70, 0.64), (s * 0.48, -0.20, 0.60), (s * 0.48, 0.40, 0.56), (s * 0.40, 0.78, 0.52)], 0.022, "Wood")
    cyl((s * 0.40, 0.78, 0.52), 0.035, 0.05, "Gold", rot=(0, 90, 0))

# ---------------- the boat sled ----------------
SY, SL = 1.42, 0.72                                                                  # center and half length
shell((0, SY, 0.52), (0.48, SL, 0.36), "Wood", [((0, SY, 0.52), (0, 0, -1))], thick=0.05)   # hull (bottom half)
tube([(0.48 * math.cos(2 * math.pi * i / 48) * 1.0, SY + SL * math.sin(2 * math.pi * i / 48), 0.52) for i in range(49)], 0.04, "Wood")   # gunwale
for z in (0.40, 0.29):                                                               # plank seams
    f = math.sqrt(max(0, 1 - ((0.52 - z) / 0.36) ** 2))
    tube([(0.48 * f * math.cos(2 * math.pi * i / 48), SY + SL * f * math.sin(2 * math.pi * i / 48), z) for i in range(49)], 0.008, "Leather")
for s in (-1, 1):                                                                    # runners curling up at the front
    tube([(s * 0.26, SY + 0.50, 0.14), (s * 0.26, SY + 0.2, 0.03), (s * 0.26, SY - 0.45, 0.03), (s * 0.26, SY - 0.66, 0.12), (s * 0.26, SY - 0.70, 0.30)], 0.03, "Wood")
    for y in (-0.35, 0.0, 0.35):
        limb((s * 0.26, SY + y, 0.03), (s * 0.24, SY + y, 0.24), 0.022, 0.022, "Wood")      # struts up to the hull
cube((0, SY, 0.50), (0.36, 0.56, 0.02), "Wood", bevel=0.0, subd=0)                     # deck
# cargo
def sack(x, y, k=1.0):
    sphere((x, y, 0.64 * k + 0.0), (0.15 * k, 0.14 * k, 0.17 * k), "Rope")
    cyl((x, y, 0.64 + 0.17 * k), 0.05 * k, 0.05, "Rope", taper=0.7)
    torus((x, y, 0.64 + 0.15 * k), 0.05 * k, 0.012, "Leather")
    sphere((x, y, 0.64 + 0.22 * k), (0.07 * k, 0.07 * k, 0.04 * k), "Rope", subd=1)
sack(-0.24, SY - 0.42)
sack(0.26, SY + 0.48, 0.9)
# brass-bound chest with an arched lid
cube((0.08, SY + 0.10, 0.64), (0.22, 0.15, 0.12), "Wood", bevel=0.015, subd=0)
cube((0.08, SY + 0.10, 0.80), (0.225, 0.155, 0.06), "Wood", bevel=0.05, subd=1)       # rounded lid
for x in (-0.10, 0.26):
    cube((x, SY + 0.10, 0.66), (0.018, 0.155, 0.13), "Gold", bevel=0.0, subd=0)
    cube((x, SY + 0.10, 0.81), (0.02, 0.16, 0.065), "Gold", bevel=0.02, subd=0)
cube((0.08, SY - 0.06, 0.70), (0.04, 0.012, 0.05), "Gold", bevel=0.0, subd=0)      # lock plate
# rolled teal bundle lying across, and a clay jug
cyl((-0.20, SY + 0.30, 0.62), 0.10, 0.40, "Blanket", rot=(90, 0, 0))
for y in (0.14, 0.46):
    torus((-0.20, SY + y, 0.62), 0.10, 0.012, "Gold", rot=(90, 0, 0))
sphere((0.27, SY - 0.42, 0.66), (0.10, 0.10, 0.13), "Mud")
cyl((0.27, SY - 0.42, 0.80), 0.045, 0.08, "Mud")
torus((0.33, SY - 0.42, 0.70), 0.05, 0.012, "Mud", rot=(90, 0, 0))
# lantern on a short post at the front of the load
cyl((-0.02, SY - 0.30, 0.78), 0.018, 0.55, "Wood")
cyl((-0.02, SY - 0.30, 1.10), 0.065, 0.13, "Flame", subd=0)
for z in (1.03, 1.17):
    cyl((-0.02, SY - 0.30, z), 0.08, 0.025, "Gold", subd=0)
cone((-0.02, SY - 0.30, 1.22), 0.07, 0.07, "Gold")
torus((-0.02, SY - 0.30, 1.28), 0.03, 0.008, "Gold", rot=(90, 0, 0))
# red rug draped over the side with a gold fringe
cube((0.47, SY - 0.10, 0.42), (0.012, 0.16, 0.16), "Royal", rot=(0, -8, 0), bevel=0.0, subd=0)
cube((0.495, SY - 0.10, 0.42), (0.004, 0.06, 0.06), "Gold", rot=(45, -8, 0), bevel=0.0, subd=0)   # diamond motif
for i in range(7):
    cyl((0.485, SY - 0.24 + i * 0.047, 0.24), 0.008, 0.05, "Gold", subd=0)

export_groups({"CapybaraTrader": cc.parts}, OUT_FBX, decimate_over=900, ratio=0.4)
render_preview(OUT_PNG, (2.4, -3.2, 1.6), (0.0, 0.3, 0.6))
print("done")
