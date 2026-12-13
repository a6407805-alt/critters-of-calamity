# Scripted Necro-mouser miniatures (Blender 5.x, headless bpy): Skeleton, the Necromouser, the Bloat, the Vanguard and
# the Brute. Equipment is exported as "Gear_<equipment id>" meshes that the game shows only while equipped.
#   python3 necro.py <outdir> <preview.png>
import bpy, math, sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
bpy.ops.wm.read_factory_settings(use_empty=True)
import cc_common as cc
from cc_common import *

OUT_DIR = sys.argv[1] if len(sys.argv) > 1 else "/tmp"
OUT_PNG = sys.argv[2] if len(sys.argv) > 2 else "/tmp/necro.png"

make_materials({
    "Body":    "#7B46B8",  # Necro-mouser primary: robes, rags
    "Blanket": "#D6C9E8",  # secondary: glowing eyes, trims
    "Rot":     "#9DA88C",  # undead hide
    "Bone":    "#E8E0CC",
    "Ink":     "#2A2320",
    "Iron":    "#B8B2A6",
    "Leather": "#5A4130",
    "Wood":    "#8A6440",
    "Gold":    "#F2B83B",
    "Nose":    "#D98A8A",
    "Pale":    "#BFAFB8",  # the new designs' pale, dusky-pink undead skin
    "Glow":    "#B072FF",  # purple soul-fire
    "Slate":   "#57545E",  # dark iron
    "Rope":    "#D8CBA8",  # bandages
})

def mouse_head(c, k, skin, hollow=False):
    """Mouse head centered at c (front -Y), big round ears. hollow = skull with dark sockets and glowing eyes."""
    x, y, z = c
    sphere((x, y, z), (0.15 * k, 0.17 * k, 0.14 * k), skin)
    cone((x, y - 0.20 * k, z - 0.02 * k), 0.09 * k, 0.18 * k, skin, rot=(95, 0, 0))                 # pointed snout
    sphere((x, y - 0.29 * k, z - 0.03 * k), (0.025 * k, 0.02 * k, 0.02 * k), "Ink" if hollow else "Nose", subd=0)
    for s in (-1, 1):
        cyl((x + s * 0.13 * k, y + 0.02 * k, z + 0.12 * k), 0.10 * k, 0.02 * k, skin, rot=(80, 0, s * 20), subd=0)   # round ears
        if hollow:
            sphere((x + s * 0.065 * k, y - 0.12 * k, z + 0.03 * k), (0.04 * k, 0.03 * k, 0.04 * k), "Ink", subd=0)
            sphere((x + s * 0.065 * k, y - 0.14 * k, z + 0.03 * k), (0.016 * k, 0.01 * k, 0.016 * k), "Blanket", subd=0)
        else:
            sphere((x + s * 0.065 * k, y - 0.13 * k, z + 0.03 * k), (0.025 * k, 0.015 * k, 0.025 * k), "Blanket", subd=0)

def tail(start, k, mat):
    pts = [start]
    for i in range(1, 12):
        t = i / 11
        pts.append((start[0] + 0.12 * k * math.sin(t * 3), start[1] + 0.30 * k * t, start[2] - 0.12 * k * t + 0.08 * k * math.sin(t * 5)))
    tube(pts, 0.012 * k, mat)

# ======================= Skeleton: a risen mouse =======================
cc.parts = []
k = 1.0
for i in range(5):                                                               # spine and ribs
    z = 0.40 + i * 0.07
    sphere((0, 0.04, z), (0.035, 0.035, 0.03), "Bone", subd=0)
    if 0 < i < 4:
        torus((0, -0.02, z), 0.12 - abs(i - 2) * 0.02, 0.012, "Bone", scale=(1, 0.75, 0.5))
sphere((0, 0.02, 0.35), (0.12, 0.09, 0.05), "Bone")                              # pelvis
for s in (-1, 1):
    limb((s * 0.08, 0.02, 0.34), (s * 0.10, -0.02, 0.05), 0.022, 0.018, "Bone")  # legs
    sphere((s * 0.10, -0.08, 0.02), (0.05, 0.09, 0.02), "Bone", subd=0)
    limb((s * 0.13, 0.0, 0.66), (s * 0.20, -0.14, 0.42), 0.018, 0.015, "Bone")  # arms
    sphere((s * 0.20, -0.16, 0.40), (0.03, 0.03, 0.03), "Bone", subd=0)
sphere((0, 0.0, 0.68), (0.14, 0.08, 0.04), "Bone", subd=0)                       # shoulders
mouse_head((0, -0.04, 0.84), 0.9, "Bone", hollow=True)
tail((0, 0.08, 0.36), 1.0, "Bone")
tube([(-0.15, -0.02, 0.70), (0, -0.12, 0.64), (0.15, -0.02, 0.70)], 0.02, "Body")   # tattered purple rag
for o in cc.parts:                                                               # a shorter skeleton: 80% height, feet on the ground
    o.location = o.location * 0.8
    o.scale = o.scale * 0.8
SK = export_groups({"Skeleton": cc.parts}, os.path.join(OUT_DIR, "Skeleton.fbx"), decimate_over=250, ratio=0.3)[0]
SK.location.x = 10

# ======================= The Necromouser: black tattered robe, mouse-skull mask, bone staff, soul-fire in hand =======================
cc.parts = []
cyl((0, 0.0, 0.40), 0.30, 0.74, "Ink", taper=0.50, subd=1)                       # long black robe
for i in range(9):                                                               # jagged, tattered hem
    a = i / 9 * 2 * math.pi
    cone((0.28 * math.cos(a), 0.28 * math.sin(a), 0.05), 0.07, 0.14, "Ink", rot=(180, 0, 0))
sphere((0, 0.0, 0.76), (0.18, 0.15, 0.11), "Ink")                                # shoulders
torus((0, 0.0, 0.50), 0.205, 0.022, "Slate", scale=(1, 0.95, 1))                 # belt
cube((0, -0.205, 0.50), (0.05, 0.02, 0.04), "Bone", bevel=0.006, subd=0)         # buckle
tube([(0, -0.16, 0.74), (0, -0.21, 0.58)], 0.016, "Bone")                        # spine down the chest
for i, z in enumerate((0.70, 0.65, 0.60)):                                        # ribs
    w = 0.08 - i * 0.015
    tube([(-w, -0.16, z + 0.02), (0, -0.20, z), (w, -0.16, z + 0.02)], 0.011, "Bone")
for i in range(9):                                                               # bone-bead necklace
    a = math.radians(200 + i * 17.5)
    sphere((0.13 * math.cos(a), -0.02 + 0.13 * math.sin(a) * 0.9, 0.80 - 0.05 * math.sin(math.radians(i * 20))), (0.022, 0.022, 0.022), "Bone", subd=0)
mouse_head((0, -0.08, 0.92), 1.0, "Pale", hollow=True)                          # pale mask with hollow eyes
for s in (-1, 1):                                                                # big round ears with holes
    cyl((s * 0.16, 0.0, 1.10), 0.12, 0.025, "Pale", rot=(80, 0, s * 18), subd=0)
    for (dx, dz) in ((0.03, 0.03), (-0.02, -0.04)):
        cyl((s * (0.16 + dx), -0.02, 1.10 + dz), 0.022, 0.03, "Ink", rot=(80, 0, s * 18), subd=0)
shell((0, -0.04, 0.96), (0.20, 0.21, 0.20), "Ink", [((0, -0.10, 0), (0, 1, 0)), ((0, 0, 0.80), (0, 0, 1))], thick=0.025)   # hood
# left arm raised, a soul-fire skull in the open paw
limb((-0.17, -0.02, 0.76), (-0.30, -0.12, 0.88), 0.07, 0.08, "Ink")
sphere((-0.33, -0.15, 0.90), (0.04, 0.04, 0.035), "Pale")
for i, (dx, dz, r) in enumerate(((0, 0.07, 0.07), (0.03, 0.14, 0.05), (-0.03, 0.19, 0.035))):
    sphere((-0.34 + dx, -0.16, 0.90 + dz), (r, r, r * 1.3), "Glow")                # purple flame
mouse_head((-0.34, -0.20, 1.00), 0.32, "Glow", hollow=True)
# right paw holds the bone staff topped with a mouse skull
limb((0.17, -0.02, 0.74), (0.26, -0.20, 0.56), 0.07, 0.085, "Ink")
sphere((0.27, -0.24, 0.55), (0.04, 0.04, 0.04), "Pale")
R = (0.27, -0.25, 0.55)
limb((R[0], R[1], 0.02), (R[0], R[1], 1.30), 0.02, 0.018, "Bone")                # bone staff
for z in (0.35, 0.80, 1.18):
    sphere((R[0], R[1], z), (0.03, 0.03, 0.03), "Bone", subd=0)                  # knuckle joints
mouse_head((R[0], R[1] - 0.02, 1.40), 0.55, "Bone", hollow=True)                # mouse-skull topper
tube([(R[0] + 0.03, R[1] - 0.01, 1.28), (R[0] + 0.06, R[1] - 0.03, 1.16)], 0.012, "Glow")   # a wisp trailing from it
tail((0, 0.25, 0.08), 1.2, "Pale")
NM = export_groups({"Necromouser": cc.parts}, os.path.join(OUT_DIR, "Necromouser.fbx"), decimate_over=250, ratio=0.3)[0]
NM.location.x = 20

# ======================= The Bloat: a huge, pear-shaped, stitched mouse leaking soul-fire =======================
cc.parts = []
sphere((0, 0.04, 0.36), (0.38, 0.36, 0.36), "Pale")                              # heavy bottom
sphere((0, 0.00, 0.62), (0.30, 0.28, 0.26), "Pale")                              # upper body
sphere((0, -0.10, 0.84), (0.21, 0.19, 0.17), "Pale")                             # head, tucked into the shoulders
cone((0, -0.30, 0.80), 0.10, 0.16, "Pale", rot=(100, 0, 0))                      # blunt snout
sphere((0, -0.38, 0.79), (0.035, 0.025, 0.028), "Nose", subd=0)
for s in (-1, 1):
    sphere((s * 0.09, -0.26, 0.89), (0.05, 0.03, 0.045), "Ink", subd=0)          # sunken eyes
    sphere((s * 0.09, -0.285, 0.89), (0.028, 0.012, 0.026), "Glow", subd=0)      # glowing pupils
    cyl((s * 0.17, -0.04, 1.02), 0.12, 0.03, "Pale", rot=(80, 0, s * 20), subd=0)  # round ears
    cyl((s * 0.17, -0.055, 1.02), 0.075, 0.02, "Nose", rot=(80, 0, s * 20), subd=0)
# a wide stitched grin running across the face to both cheeks
tube([(-0.17, -0.20, 0.76), (-0.08, -0.31, 0.72), (0.08, -0.31, 0.72), (0.17, -0.20, 0.76)], 0.011, "Ink")
for i in range(5):
    x = -0.12 + i * 0.06
    cube((x, -0.305, 0.725), (0.005, 0.01, 0.03), "Ink", bevel=0, subd=0)
# two rotten holes glowing from inside (a dark rim with soul-fire in it)
for (x, y, z, r, rz) in ((0.24, -0.25, 0.36, 0.09, 30), (-0.20, -0.22, 0.52, 0.07, -25)):
    sphere((x, y, z), (r, r * 0.35, r * 1.2), "Ink", rot=(0, 0, rz), subd=1)
    sphere((x * 1.02, y - 0.012, z), (r * 0.65, r * 0.3, r * 0.8), "Glow", rot=(0, 0, rz), subd=1)
for s in (-1, 1):
    sphere((s * 0.22, -0.10, 0.05), (0.10, 0.13, 0.05), "Pale")                 # stubby feet
    sphere((s * 0.24, -0.08, 0.66), (0.08, 0.08, 0.08), "Pale")                  # shoulder, sunk into the body
    limb((s * 0.24, -0.08, 0.66), (s * 0.36, -0.22, 0.44), 0.065, 0.055, "Pale")  # short arms resting on the belly
    sphere((s * 0.37, -0.24, 0.42), (0.065, 0.065, 0.055), "Pale")
for i in range(9):                                                               # long segmented tail curling up behind
    t = i / 8
    p = (0.20 * math.sin(t * 2.4), 0.36 + 0.36 * t, 0.16 + 0.50 * t * t)
    r = 0.065 * (1 - 0.55 * t)
    sphere(p, (r, r, r * 0.8), "Pale", subd=0)
    if i % 2 == 1: torus(p, r * 0.95, 0.008, "Ink", rot=(70, 0, 0))
BL = {"TheBloat": cc.parts}
cc.parts = []
torus((0.37, -0.26, 0.42), 0.05, 0.014, "Gold", rot=(0, 90, 0))                 # Ring of Favor on the right paw
sphere((0.37, -0.31, 0.46), (0.022, 0.022, 0.022), "Body", subd=0)
BL["Gear_ring_of_favor"] = cc.parts
cc.parts = []
tube([(-0.17, -0.22, 0.68), (0, -0.31, 0.60), (0.17, -0.22, 0.68)], 0.008, "Gold")   # Locket of Memory, under the chin
cyl((0, -0.32, 0.56), 0.05, 0.02, "Gold", rot=(90, 0, 0), subd=0)
BL["Gear_locket_of_memory"] = cc.parts
BLx = export_groups(BL, os.path.join(OUT_DIR, "TheBloat.fbx"), decimate_over=250, ratio=0.3)
for o in BLx: o.location.x = 30

# ======================= The Vanguard: a squat mouse knight, closed helm, skull shield =======================
cc.parts = []
sphere((0, 0.02, 0.38), (0.22, 0.18, 0.24), "Slate")                            # armored body
for s in (-1, 1):
    limb((s * 0.10, 0.0, 0.24), (s * 0.12, -0.04, 0.05), 0.06, 0.05, "Slate")   # legs
    sphere((s * 0.12, -0.10, 0.04), (0.07, 0.10, 0.04), "Pale")                  # feet
    sphere((s * 0.21, -0.02, 0.56), (0.08, 0.08, 0.06), "Slate")                 # pauldrons
# arms: the left one brings the shield across the front, the right one hangs ready with an iron gauntlet
limb((-0.21, -0.03, 0.54), (-0.10, -0.24, 0.40), 0.055, 0.05, "Slate")
sphere((-0.08, -0.26, 0.40), (0.055, 0.05, 0.05), "Slate")
limb((0.21, -0.03, 0.54), (0.27, -0.12, 0.34), 0.055, 0.05, "Slate")
sphere((0.28, -0.14, 0.32), (0.06, 0.055, 0.055), "Slate")
sphere((0, -0.02, 0.74), (0.19, 0.19, 0.19), "Slate")                            # closed great helm
cube((0, -0.20, 0.74), (0.12, 0.03, 0.07), "Ink", bevel=0.01, subd=0)            # visor
for x in (-0.05, 0, 0.05):
    cube((x, -0.225, 0.74), (0.008, 0.01, 0.05), "Glow", bevel=0, subd=0)        # glowing slits
for s in (-1, 1):
    cyl((s * 0.17, 0.0, 0.92), 0.11, 0.025, "Pale", rot=(80, 0, s * 18), subd=0)   # round ears through the helm
    cyl((s * 0.17, -0.012, 0.92), 0.07, 0.02, "Nose", rot=(80, 0, s * 18), subd=0)
shield = (0.06, -0.30, 0.38)
cyl(shield, 0.30, 0.04, "Slate", rot=(90, 0, 0), verts=3, subd=0)                # big triangular shield, point down
mouse_head((shield[0], shield[1] - 0.04, shield[2] + 0.04), 0.45, "Bone", hollow=True)   # skull emblem
tail((0, 0.18, 0.24), 1.0, "Pale")
VG = {"TheVanguard": cc.parts}
cc.parts = []
torus((0, -0.02, 0.70), 0.19, 0.02, "Gold")                                      # Anankian Helmet: gold band and crest
cube((0, -0.02, 0.95), (0.015, 0.14, 0.06), "Gold", bevel=0.005, subd=0)
VG["Gear_anankian_helmet"] = cc.parts
cc.parts = []
for i in range(3):                                                               # Anankian Shield: gold rim on the shield
    a0 = math.radians(90 + i * 120); a1 = math.radians(90 + (i + 1) * 120)
    tube([(shield[0] + 0.30 * math.cos(a0), shield[1] - 0.03, shield[2] + 0.30 * math.sin(a0)),
          (shield[0] + 0.30 * math.cos(a1), shield[1] - 0.03, shield[2] + 0.30 * math.sin(a1))], 0.016, "Gold")
VG["Gear_anankian_shield"] = cc.parts
VGx = export_groups(VG, os.path.join(OUT_DIR, "TheVanguard.fbx"), decimate_over=250, ratio=0.3)
for o in VGx: o.location.x = 40

# ======================= The Brute: a hunched, stitched hulk with a spiked pauldron and a cleaver =======================
cc.parts = []
sphere((0, 0.04, 0.60), (0.32, 0.26, 0.30), "Pale", rot=(-15, 0, 0))             # massive torso
sphere((0, 0.10, 0.82), (0.34, 0.22, 0.17), "Pale", rot=(-20, 0, 0))             # hunched shoulders
cyl((0, 0.02, 0.40), 0.27, 0.16, "Ink", taper=1.1, subd=0)                       # ragged loincloth
for i in range(6):
    a = math.radians(200 + i * 28)
    cone((0.27 * math.cos(a), 0.02 + 0.27 * math.sin(a), 0.28), 0.05, 0.10, "Ink", rot=(180, 0, 0))
tube([(0.30, 0.0, 0.80), (0.0, -0.24, 0.60), (-0.26, 0.04, 0.42)], 0.025, "Leather")   # cross strap
for s in (-1, 1):
    limb((s * 0.15, 0.04, 0.38), (s * 0.18, 0.0, 0.10), 0.10, 0.07, "Pale")      # legs
    sphere((s * 0.18, -0.06, 0.04), (0.08, 0.12, 0.04), "Pale")                  # bare feet
    limb((s * 0.34, 0.02, 0.82), (s * 0.42, -0.16, 0.38), 0.09, 0.075, "Pale")   # long bandaged arms
    for z in (0.70, 0.58, 0.47):
        torus((s * (0.38 + (0.70 - z) * 0.1), -0.08 - (0.70 - z) * 0.3, z), 0.085, 0.014, "Rope", rot=(15, 0, 0))
    sphere((s * 0.42, -0.20, 0.36), (0.08, 0.08, 0.07), "Pale")                  # fists
sphere((-0.34, 0.06, 0.88), (0.15, 0.14, 0.10), "Slate")                         # spiked pauldron on the left shoulder
for (dx, dz) in ((-0.05, 0.08), (0.04, 0.10), (-0.12, 0.03)):
    cone((-0.34 + dx, 0.06, 0.88 + dz), 0.03, 0.10, "Slate")
# stitched sack head: one glowing eye, an X stitched over the other, a stitched mouth
sphere((0, -0.26, 0.98), (0.17, 0.16, 0.15), "Pale")
cone((0, -0.42, 0.95), 0.08, 0.14, "Pale", rot=(95, 0, 0))
for s in (-1, 1):
    cyl((s * 0.16, -0.20, 1.12), 0.11, 0.025, "Pale", rot=(80, 0, s * 18), subd=0)
sphere((-0.07, -0.40, 1.02), (0.035, 0.02, 0.035), "Ink", subd=0)
sphere((-0.07, -0.415, 1.02), (0.02, 0.01, 0.02), "Glow", subd=0)
for r in (45, -45):
    cube((0.07, -0.40, 1.02), (0.045, 0.008, 0.008), "Ink", rot=(0, r, 0), bevel=0, subd=0)
cube((0.0, -0.44, 0.92), (0.06, 0.008, 0.008), "Ink", bevel=0, subd=0)
for x in (-0.04, 0, 0.04):
    cube((x, -0.445, 0.92), (0.005, 0.008, 0.025), "Ink", bevel=0, subd=0)
# the cleaver in the right fist
C = (0.42, -0.26, 0.36)
limb((C[0], C[1], C[2] - 0.06), (C[0], C[1], C[2] + 0.10), 0.02, 0.02, "Leather")
cube((C[0], C[1] - 0.06, C[2] + 0.30), (0.012, 0.11, 0.20), "Slate", bevel=0.006, subd=0)
tail((0, 0.28, 0.42), 1.5, "Pale")
BR = {"TheBrute": cc.parts}
cc.parts = []
R = (-0.42, -0.24, 0.36)                                                          # Anankian Sword (greatsword) in the left fist
limb((R[0], R[1], R[2] - 0.08), (R[0], R[1] - 0.02, R[2] + 0.14), 0.02, 0.02, "Leather")
cube((R[0], R[1] - 0.01, R[2] + 0.15), (0.11, 0.025, 0.02), "Gold", bevel=0.005, subd=0)
cube((R[0], R[1] - 0.02, R[2] + 0.52), (0.05, 0.012, 0.36), "Iron", bevel=0.004, subd=0)
cone((R[0], R[1] - 0.02, R[2] + 0.92), 0.05, 0.08, "Iron")
BR["Gear_anankian_sword"] = cc.parts
cc.parts = []
for s in (-1, 1):                                                                 # Leather Boots
    cyl((s * 0.18, -0.02, 0.10), 0.095, 0.16, "Leather", subd=0)
    sphere((s * 0.18, -0.08, 0.045), (0.095, 0.13, 0.05), "Leather", subd=0)
    torus((s * 0.18, -0.02, 0.18), 0.095, 0.015, "Gold")
BR["Gear_leather_boots"] = cc.parts
BRx = export_groups(BR, os.path.join(OUT_DIR, "TheBrute.fbx"), decimate_over=250, ratio=0.3)

# ======================= preview: everyone, gear on =======================
SK.location = (-2.1, 0.3, 0); NM.location = (-1.2, 0.1, 0)
for o in BLx: o.location = (-0.15, 0.0, 0)
for o in VGx: o.location = (0.85, 0.1, 0)
for o in BRx: o.location = (2.0, 0.3, 0)
render_preview(OUT_PNG, (0.0, -5.2, 2.2), (0, 0.2, 0.6), size=(1300, 700))
print("done")
