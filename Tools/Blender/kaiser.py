# Scripted Kaiser miniatures (Blender 5.x, headless bpy): Kaiser Rolls and his legions (Legionary, Centurion, Archer,
# Cavalry, Bombard, Consul), plus the Fortress building, whose extra towers ("Count_2", "Count_3") show its tier.
#   python3 kaiser.py <models dir> <preview.png>
import bpy, math, sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
bpy.ops.wm.read_factory_settings(use_empty=True)
import cc_common as cc
from cc_common import *

OUT_DIR = sys.argv[1] if len(sys.argv) > 1 else "/tmp"
OUT_PNG = sys.argv[2] if len(sys.argv) > 2 else "/tmp/kaiser.png"

make_materials({
    "Body":    "#8E1B24",  # Kaiser primary: crimson tunics and coats
    "Blanket": "#E2B44C",  # Kaiser secondary: gold trim
    "Skin":    "#E8A0A0",  # pig pink
    "Nose":    "#D98A8A",
    "Ink":     "#2A2320",
    "Iron":    "#B9B4A8",  # helmets, blades
    "Leather": "#5A3A22",
    "Wood":    "#8A6440",
    "Gold":    "#F2B83B",
    "Royal":   "#9E2A2B",  # crests and capes
    "Robe":    "#F4EFE4",  # the Consul's toga
    "Leaf":    "#5E9E4B",  # laurels
    "Rope":    "#E5D5B5",  # scrolls, bowstring
    "Mud":     "#7A4E2E",  # the pony
    "Stone":   "#C9C2B2",  # the Fortress
})

def pig(k=1.0, fat=1.0, arms=True):
    """A stout pig standing on two legs, front faces -Y. Returns anchor points."""
    v = lambda x, y, z: (x * k, y * k, z * k)
    for s in (-1, 1):
        cyl(v(s * 0.11, 0.0, 0.12), 0.075 * k, 0.24 * k, "Skin", subd=1)                 # stubby legs
        cyl(v(s * 0.11, -0.01, 0.025), 0.08 * k, 0.05 * k, "Ink")                        # hooves
    sphere(v(0, 0.02, 0.42), (0.27 * k * fat, 0.24 * k * fat, 0.26 * k), "Body")        # tunic over the round body
    torus(v(0, 0.02, 0.56), 0.20 * k * fat, 0.03 * k, "Blanket", scale=(1, 0.9, 1))     # gold-trimmed collar
    torus(v(0, 0.02, 0.30), 0.25 * k * fat, 0.022 * k, "Leather", scale=(1, 0.9, 1))   # belt
    sphere(v(0, -0.04, 0.80), (0.21 * k, 0.20 * k, 0.19 * k), "Skin")                   # head
    cyl(v(0, -0.23, 0.77), 0.085 * k, 0.09 * k, "Skin", rot=(90, 0, 0))                # snout
    cyl(v(0, -0.28, 0.77), 0.078 * k, 0.012 * k, "Nose", rot=(90, 0, 0))
    for s in (-1, 1):
        sphere(v(s * 0.028, -0.29, 0.775), (0.014 * k, 0.008 * k, 0.02 * k), "Ink", subd=0)   # nostrils
        sphere(v(s * 0.085, -0.19, 0.86), (0.024 * k, 0.012 * k, 0.026 * k), "Ink", subd=0)    # eyes
        cone(v(s * 0.13, -0.02, 0.97), 0.06 * k, 0.12 * k, "Skin", rot=(-25, s * 35, 0))       # floppy ears
    tail = [v(0, 0.24, 0.36)]
    for i in range(1, 14):
        a = i * 0.7; rr = 0.035 * (1 - i / 20)
        tail.append(v(rr * math.cos(a), 0.27 + i * 0.004, 0.40 + rr * math.sin(a)))
    tube(tail, 0.014 * k, "Skin")
    hands = {}
    if arms:
        for s in (-1, 1):
            sh = v(s * 0.25 * fat, -0.02, 0.52)
            hd = v(s * 0.31 * fat, -0.16, 0.36)
            limb(sh, hd, 0.055 * k, 0.05 * k, "Skin")
            sphere(hd, (0.055 * k, 0.055 * k, 0.05 * k), "Skin")
            hands[s] = hd
    return {"top": v(0, -0.04, 0.99), "head": v(0, -0.04, 0.80), "hands": hands}

def galea(a, k=1.0, crest="Royal", transverse=False):
    """A round legion helmet with a crest."""
    h = (a["head"][0], a["head"][1], a["head"][2] + 0.05 * k)
    shell(h, (0.22 * k, 0.21 * k, 0.20 * k), "Iron", [((0, 0, h[2] - 0.02 * k), (0, 0, 1))], thick=0.02)
    torus((h[0], h[1], h[2] - 0.01 * k), 0.215 * k, 0.012 * k, "Iron", scale=(1, 0.97, 1))
    if transverse:
        cube((h[0], h[1], h[2] + 0.21 * k), (0.20 * k, 0.03 * k, 0.07 * k), crest, bevel=0.02, subd=1)
    else:
        cube((h[0], h[1] + 0.02 * k, h[2] + 0.21 * k), (0.03 * k, 0.17 * k, 0.07 * k), crest, bevel=0.02, subd=1)

def export_one(name, preview_at=None):
    obj = export_groups({name: cc.parts}, os.path.join(OUT_DIR, name + ".fbx"), decimate_over=200, ratio=0.35)[0]
    cc.parts = []
    return obj

placed = []
def place(obj, x, y=0.0):
    obj.location = (x, y, 0); placed.append(obj)

# ======================= Legionary: helmet, big shield, short sword =======================
cc.parts = []
a = pig()
galea(a)
L, R = a["hands"][-1], a["hands"][1]
cube((-0.20, -0.30, 0.42), (0.17, 0.035, 0.26), "Body", rot=(0, 0, 25), bevel=0.03, subd=0)          # scutum, held in front
cube((-0.21, -0.335, 0.42), (0.15, 0.01, 0.015), "Blanket", rot=(0, 0, 25), bevel=0, subd=0)
cube((-0.21, -0.335, 0.42), (0.015, 0.01, 0.23), "Blanket", rot=(0, 0, 25), bevel=0, subd=0)
sphere((-0.215, -0.345, 0.42), (0.045, 0.03, 0.045), "Gold", subd=0)                                  # boss
cube((R[0] + 0.02, R[1] - 0.04, R[2] + 0.16), (0.02, 0.012, 0.15), "Iron", bevel=0.004, subd=0)       # gladius
cube((R[0] + 0.02, R[1] - 0.04, R[2] + 0.01), (0.05, 0.02, 0.012), "Gold", bevel=0.004, subd=0)
place(export_one("Legionary"), -2.4)

# ======================= Centurion: transverse crest, cape, vine staff =======================
cc.parts = []
a = pig()
galea(a, transverse=True)
L, R = a["hands"][-1], a["hands"][1]
shell((0, 0.06, 0.50), (0.30, 0.26, 0.34), "Royal", [((0, 0.06, 0), (0, 1, 0))], thick=0.02)          # cape
for s in (-1, 1): sphere((s * 0.2, -0.05, 0.6), (0.06, 0.06, 0.04), "Gold", subd=0)                     # phalerae
limb((R[0] + 0.02, R[1] - 0.02, 0.05), (R[0] + 0.03, R[1] - 0.03, 0.80), 0.015, 0.013, "Wood")          # vine staff
place(export_one("Centurion"), -1.6)

# ======================= Archer: leather cap, bow, quiver =======================
cc.parts = []
a = pig()
h = a["head"]
shell((h[0], h[1], h[2] + 0.06), (0.21, 0.20, 0.17), "Leather", [((0, 0, h[2] + 0.02), (0, 0, 1))], thick=0.02)
cone((h[0], h[1] + 0.05, h[2] + 0.24), 0.03, 0.10, "Royal", rot=(-30, 0, 0))                             # a feather
L, R = a["hands"][-1], a["hands"][1]
bow = [(L[0] - 0.02, L[1] - 0.05 + 0.06 * math.sin(t * math.pi), 0.10 + t * 0.62) for t in [i / 10 for i in range(11)]]
bow = [(p[0], p[1] - 0.10 * math.sin((p[2] - 0.10) / 0.62 * math.pi), p[2]) for p in bow]
tube(bow, 0.014, "Wood")
tube([bow[0], (L[0] - 0.02, L[1] - 0.02, 0.41), bow[-1]], 0.004, "Rope")
cyl((0.12, 0.22, 0.55), 0.05, 0.30, "Leather", rot=(20, 0, 0))                                         # quiver
for i in range(3): cone((0.10 + i * 0.02, 0.27, 0.73), 0.02, 0.06, "Royal", rot=(20, 0, 0))
place(export_one("Archer"), -0.8)

# ======================= Cavalry: a pig on a stocky pony with a lance =======================
cc.parts = []
P = (0, 0.05, 0)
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
# the rider, smaller, sitting astride
k = 0.75
for s in (-1, 1): limb((s * 0.12, 0.0, 0.75), (s * 0.20, -0.05, 0.55), 0.05, 0.045, "Skin")
sphere((0, 0.02, 0.86), (0.20, 0.18, 0.19), "Body")
sphere((0, -0.02, 1.13), (0.16, 0.15, 0.14), "Skin")
cyl((0, -0.16, 1.11), 0.064, 0.07, "Skin", rot=(90, 0, 0)); cyl((0, -0.195, 1.11), 0.058, 0.01, "Nose", rot=(90, 0, 0))
for s in (-1, 1):
    sphere((s * 0.06, -0.13, 1.17), (0.018, 0.01, 0.02), "Ink", subd=0)
shell((0, -0.02, 1.17), (0.17, 0.16, 0.15), "Iron", [((0, 0, 1.15), (0, 0, 1))], thick=0.02)
cube((0, 0.0, 1.32), (0.022, 0.13, 0.05), "Royal", bevel=0.015, subd=1)
limb((0.20, 0.30, 0.75), (0.20, -0.75, 1.05), 0.015, 0.012, "Wood")                                      # lance
cone((0.20, -0.80, 1.065), 0.025, 0.10, "Iron", rot=(-74, 0, 0))
cube((0.20, -0.62, 1.03), (0.004, 0.06, 0.04), "Body", rot=(16, 0, 0), bevel=0, subd=0)                  # pennant
place(export_one("Cavalry"), 0.2)

# ======================= Bombard: a bronze cannon on a carriage, with its gunner =======================
cc.parts = []
for s in (-1, 1):
    torus((s * 0.20, 0.05, 0.18), 0.15, 0.03, "Wood", rot=(0, 90, 0))                                   # wheels
    for i in range(6):
        a_ = i * math.pi / 3
        limb((s * 0.20, 0.05, 0.18), (s * 0.20, 0.05 + 0.14 * math.cos(a_), 0.18 + 0.14 * math.sin(a_)), 0.012, 0.012, "Wood")
cube((0, 0.15, 0.20), (0.13, 0.30, 0.06), "Wood", rot=(-10, 0, 0), bevel=0.02, subd=0)                  # carriage
cyl((0, -0.10, 0.34), 0.085, 0.60, "Gold", rot=(80, 0, 0), taper=0.8)                                   # bronze barrel
torus((0, -0.38, 0.39), 0.07, 0.018, "Gold", rot=(80, 0, 0))
sphere((0, 0.22, 0.29), (0.08, 0.08, 0.08), "Gold", subd=0)
for p in [(0.30, -0.15, 0.04), (0.36, -0.08, 0.04), (0.33, -0.12, 0.10)]:
    sphere(p, (0.05, 0.05, 0.05), "Ink", subd=0)                                                       # cannonballs
cc.parts_cannon = list(cc.parts)
a = pig(0.8)
for o in cc.parts[len(cc.parts_cannon):]: o.location.x += -0.42; o.location.y += 0.15
galea({"head": (-0.42, 0.15 - 0.03, 0.64)}, 0.8, crest="Body")
limb((-0.28, 0.0, 0.20), (-0.18, -0.30, 0.62), 0.012, 0.012, "Wood")                                     # ramrod
place(export_one("Bombard"), 1.3)

# ======================= Consul: toga, laurel wreath, a scroll =======================
cc.parts = []
a = pig(1.0, 1.05)
shell((0, 0.01, 0.43), (0.30, 0.27, 0.30), "Robe", [((0, 0, 0.18), (0, 0, 1))], thick=0.02)            # toga
tube([(-0.26, -0.12, 0.62), (-0.05, -0.24, 0.45), (0.18, -0.22, 0.25), (0.28, -0.05, 0.20)], 0.025, "Body")   # the crimson stripe
torus((0, -0.04, 0.92), 0.17, 0.02, "Leaf", scale=(1, 1, 1))                                             # laurel wreath
for i in range(12):
    ang = i / 12 * math.tau
    cone((0.17 * math.cos(ang), -0.04 + 0.17 * math.sin(ang), 0.93), 0.025, 0.06, "Leaf", rot=(0, 70, math.degrees(ang)))
R = a["hands"][1]
cyl((R[0], R[1] - 0.04, R[2] + 0.02), 0.04, 0.22, "Rope", rot=(0, 90, 20))                               # scroll
for s in (-1, 1): sphere((R[0] + s * 0.10, R[1] - 0.04 - s * 0.03, R[2] + 0.02), (0.03, 0.03, 0.045), "Wood", subd=0)
place(export_one("Consul"), 2.2)

# ======================= Kaiser Rolls: big, a spiked helmet, a moustache, epaulettes and a sabre =======================
cc.parts = []
a = pig(1.15, 1.25)
h = a["head"]
shell((h[0], h[1], h[2] + 0.12), (0.23, 0.22, 0.19), "Ink", [((0, 0, h[2] + 0.11), (0, 0, 1))], thick=0.02)   # pickelhaube, above the eyes
cube((h[0], h[1] - 0.19, h[2] + 0.12), (0.13, 0.05, 0.012), "Ink", rot=(-20, 0, 0), bevel=0.01, subd=0)       # visor
sphere((h[0], h[1] - 0.17, h[2] + 0.22), (0.06, 0.02, 0.05), "Gold", subd=0)                                  # eagle plate
cyl((h[0], h[1], h[2] + 0.32), 0.03, 0.06, "Gold")
cone((h[0], h[1], h[2] + 0.41), 0.03, 0.14, "Gold")                                                          # the spike
for s in (-1, 1):   # a grand curled moustache under the snout
    tube([(0, -0.33, 0.83), (s * 0.08, -0.33, 0.82), (s * 0.16, -0.31, 0.84), (s * 0.21, -0.28, 0.89), (s * 0.20, -0.27, 0.94)], 0.022, "Ink")
    sphere((s * 0.33, 0.0, 0.68), (0.09, 0.08, 0.04), "Gold", subd=0)                                         # epaulettes
    for i in range(4): cyl((s * 0.38, 0.0, 0.64 - i * 0.01), 0.008, 0.06, "Gold")
for i in range(4): sphere((0, -0.29, 0.64 - i * 0.09), (0.02, 0.012, 0.02), "Gold", subd=0)                    # buttons
tube([(-0.30, -0.10, 0.70), (-0.05, -0.28, 0.52), (0.25, -0.20, 0.33)], 0.03, "Blanket")                         # sash
shell((0, 0.10, 0.62), (0.40, 0.32, 0.42), "Royal", [((0, 0.10, 0), (0, 1, 0))], thick=0.025)                  # cape
R = a["hands"][1]
tube([(R[0], R[1] - 0.02, R[2]), (R[0] + 0.03, R[1] - 0.10, R[2] + 0.25), (R[0] + 0.02, R[1] - 0.16, R[2] + 0.48)], 0.016, "Iron")   # sabre
torus((R[0], R[1] - 0.02, R[2] + 0.02), 0.05, 0.01, "Gold", rot=(90, 0, 0))
place(export_one("KaiserRolls"), 3.4)

# ======================= Fortress: a stone keep; Count_2 adds side towers, Count_3 a great tower with the eagle =======================
cc.parts = []
cube((0, 0, 0.30), (0.42, 0.42, 0.30), "Stone", bevel=0.02, subd=0)                                    # the walls
for sx in (-1, 1):
    for i in range(5):
        cube((sx * 0.40, -0.32 + i * 0.16, 0.66), (0.045, 0.05, 0.06), "Stone", bevel=0.005, subd=0)    # merlons
        cube((-0.32 + i * 0.16, sx * 0.40, 0.66), (0.05, 0.045, 0.06), "Stone", bevel=0.005, subd=0)
cube((0, -0.425, 0.18), (0.13, 0.02, 0.18), "Wood", bevel=0.01, subd=0)                                # gate
cyl((0, -0.43, 0.36), 0.13, 0.02, "Wood", rot=(90, 0, 0))
cyl((0.30, -0.30, 0.95), 0.012, 0.6, "Wood")
cube((0.38, -0.30, 1.12), (0.08, 0.006, 0.10), "Body", bevel=0, subd=0)                                # banner
base = list(cc.parts)
cc.parts = []
for sx in (-1, 1):
    cyl((sx * 0.46, -0.46, 0.45), 0.13, 0.90, "Stone")
    cone((sx * 0.46, -0.46, 1.02), 0.16, 0.24, "Body")
    cyl((sx * 0.46, 0.46, 0.45), 0.13, 0.90, "Stone")
    cone((sx * 0.46, 0.46, 1.02), 0.16, 0.24, "Body")
t2 = list(cc.parts)
cc.parts = []
cyl((0, 0.08, 0.95), 0.20, 0.90, "Stone")
for i in range(8):
    ang = i / 8 * math.tau
    cube((0.19 * math.cos(ang), 0.08 + 0.19 * math.sin(ang), 1.44), (0.04, 0.04, 0.05), "Stone", rot=(0, 0, math.degrees(ang)), bevel=0.004, subd=0)
cyl((0, 0.08, 1.60), 0.015, 0.40, "Wood")
sphere((0, 0.08, 1.82), (0.07, 0.03, 0.05), "Gold", subd=0)                                            # the gold eagle
for s in (-1, 1): cone((s * 0.07, 0.08, 1.84), 0.03, 0.12, "Gold", rot=(0, s * 70, 0))
cube((0.10, 0.08, 1.60), (0.10, 0.006, 0.12), "Blanket", bevel=0, subd=0)
t3 = list(cc.parts)
objs = export_groups({"Fortress": base, "Count_2": t2, "Count_3": t3}, os.path.join(OUT_DIR, "Fortress.fbx"), decimate_over=600, ratio=0.5)
for o in objs: o.location.x += 4.8
cc.parts = []
render_preview(OUT_PNG, (1.2, -7.0, 2.8), (1.2, 0.0, 0.5), size=(1400, 600), lens=34)
print("done")
