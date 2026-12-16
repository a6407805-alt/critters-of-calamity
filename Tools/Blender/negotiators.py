# NOTE: Mole, Shrew, MoleAndShrew, Thug, Bodyguard and Sapper now come from negotiators_units.py.
# NOTE: the unit models here were superseded by ref_units.py (run it after this script).
# Scripted Shrewd Negotiators miniatures (Blender 5.x, headless bpy): the Mole, the Shrew, the Mole and Shrew duo, the
# three Snatchlings (Thug, Bodyguard, Sapper: abducted rats in burlap hoods), the Black Market and the Tunnel Token.
#   python3 negotiators.py <models dir> <preview.png>
import bpy, math, sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
bpy.ops.wm.read_factory_settings(use_empty=True)
import cc_common as cc
from cc_common import *

OUT_DIR = sys.argv[1] if len(sys.argv) > 1 else "/tmp"
OUT_PNG = sys.argv[2] if len(sys.argv) > 2 else "/tmp/negotiators.png"

make_materials({
    "Body":    "#2E3570",  # faction primary: midnight-indigo cloaks
    "Blanket": "#D9B26A",  # secondary: brass waistcoats and trims
    "Slate":   "#6F7078",  # the Mole's velvet fur
    "Leather": "#6B4A2E",  # the Shrew's brown fur, straps
    "Nose":    "#D98A8A",  # pink snouts and mole claws
    "Fur":     "#D8D1C0",  # the Snatchlings' pale rat fur
    "Rope":    "#C9B48A",  # burlap hoods and sacks
    "Ink":     "#2A2320",
    "Bone":    "#F1E9D2",
    "Wood":    "#8A6440",
    "Iron":    "#9AA0A8",
    "Gold":    "#D8B04A",
    "Ember":   "#F0A030",
    "Earth":   "#5B4230",
})

def mole(ox=0.0, oy=0.0, s=1.0):
    """A round velvet mole in an indigo cloak with brass goggles, huge pink digging claws (~0.75 tall)."""
    X = lambda x, y, z: (ox + x * s, oy + y * s, z * s)
    sphere(X(0, 0.02, 0.32), (0.26 * s, 0.24 * s, 0.30 * s), "Slate")
    shell(X(0, 0.04, 0.30), (0.29 * s, 0.27 * s, 0.30 * s), "Body", keep=[(X(0, 0.04, 0.30), (0, 1, 0.25))], thick=0.02 * s)   # cloak
    sphere(X(0, -0.12, 0.58), (0.17 * s, 0.17 * s, 0.15 * s), "Slate")
    cone(X(0, -0.30, 0.55), 0.06 * s, 0.14 * s, "Nose", rot=(-95, 0, 0))
    sphere(X(0, -0.37, 0.55), (0.04 * s, 0.03 * s, 0.035 * s), "Nose")
    for sd in (-1, 1):
        torus(X(sd * 0.07, -0.25, 0.64), 0.045 * s, 0.012 * s, "Gold", rot=(80, 0, 0))
        sphere(X(sd * 0.07, -0.255, 0.64), (0.035 * s, 0.01 * s, 0.035 * s), "Ink", subd=0)
        # spade hands with claws, held up in front
        sphere(X(sd * 0.22, -0.22, 0.34), (0.10 * s, 0.05 * s, 0.09 * s), "Nose")
        for k in range(4):
            cone(X(sd * (0.16 + 0.04 * k), -0.27, 0.27), 0.014 * s, 0.07 * s, "Bone", rot=(180, 0, 0))
        sphere(X(sd * 0.12, -0.05, 0.03), (0.08 * s, 0.10 * s, 0.03 * s), "Nose")   # feet
    torus(X(0, -0.10, 0.64), 0.165 * s, 0.014 * s, "Leather", rot=(0, 0, 0))     # goggle strap

def shrew(ox=0.0, oy=0.0, s=1.0):
    """A lean brown shrew in a brass waistcoat with a long pink snout and a bulging trash sack (~0.75 tall)."""
    X = lambda x, y, z: (ox + x * s, oy + y * s, z * s)
    sphere(X(0, 0.03, 0.34), (0.15 * s, 0.14 * s, 0.24 * s), "Leather")
    sphere(X(0, -0.05, 0.34), (0.13 * s, 0.10 * s, 0.20 * s), "Blanket")           # waistcoat
    for k in range(3): sphere(X(0, -0.15, 0.26 + 0.07 * k), (0.015 * s, 0.01 * s, 0.015 * s), "Gold", subd=0)
    sphere(X(0, -0.06, 0.62), (0.12 * s, 0.13 * s, 0.11 * s), "Leather")
    limb(X(0, -0.16, 0.61), X(0, -0.36, 0.56), 0.05 * s, 0.018 * s, "Leather")
    sphere(X(0, -0.37, 0.56), (0.025 * s, 0.025 * s, 0.025 * s), "Nose")
    for sd in (-1, 1):
        sphere(X(sd * 0.06, -0.15, 0.66), (0.025 * s, 0.02 * s, 0.025 * s), "Ink", subd=0)
        sphere(X(sd * 0.09, 0.0, 0.72), (0.045 * s, 0.02 * s, 0.045 * s), "Nose")     # little round ears
        limb(X(sd * 0.06, 0.0, 0.14), X(sd * 0.07, -0.04, 0.02), 0.03 * s, 0.025 * s, "Leather")
        sphere(X(sd * 0.07, -0.08, 0.015), (0.04 * s, 0.07 * s, 0.02 * s), "Nose")
    limb(X(0.13, -0.02, 0.42), X(0.20, -0.12, 0.30), 0.03 * s, 0.025 * s, "Leather")  # arm holding a crooked spoon
    limb(X(0.21, -0.14, 0.26), X(0.22, -0.18, 0.52), 0.012 * s, 0.012 * s, "Iron")
    limb(X(-0.12, 0.02, 0.46), X(-0.16, 0.12, 0.56), 0.03 * s, 0.025 * s, "Leather")  # arm over the shoulder to the sack
    sphere(X(-0.16, 0.22, 0.52), (0.16 * s, 0.14 * s, 0.17 * s), "Rope")
    torus(X(-0.16, 0.16, 0.66), 0.05 * s, 0.015 * s, "Leather", rot=(60, 0, 0))
    limb(X(0, 0.15, 0.20), X(0.05, 0.42, 0.06), 0.03 * s, 0.01 * s, "Nose")         # tail

# ======================= Mole, Shrew, and the duo =======================
cc.parts = []; mole()
objs = export_groups({"Mole": cc.parts}, os.path.join(OUT_DIR, "Mole.fbx"), decimate_over=200, ratio=0.4)
for o in objs: o.location.x = -2.6
cc.parts = []; shrew()
objs = export_groups({"Shrew": cc.parts}, os.path.join(OUT_DIR, "Shrew.fbx"), decimate_over=200, ratio=0.4)
for o in objs: o.location.x = -1.9
cc.parts = []; mole(-0.22, 0.02, 0.95); shrew(0.26, 0.05, 0.95)
cyl((0, 0.02, 0.015), 0.50, 0.03, "Earth")                                          # a shared dirt base
objs = export_groups({"MoleAndShrew": cc.parts}, os.path.join(OUT_DIR, "MoleAndShrew.fbx"), decimate_over=200, ratio=0.4)
for o in objs: o.location.x = -1.0

# ======================= Snatchlings: rats in burlap hoods =======================
def rat():
    sphere((0, 0.02, 0.26), (0.14, 0.13, 0.19), "Fur")
    shell((0, 0.02, 0.24), (0.16, 0.15, 0.20), "Body", keep=[((0, 0.02, 0.24), (0, 1, 0.25))], thick=0.015)   # scarf-cape
    sphere((0, -0.04, 0.50), (0.12, 0.12, 0.11), "Rope")                             # burlap hood
    cone((0, -0.04, 0.63), 0.06, 0.08, "Rope", rot=(15, 0, 0))
    cone((0, -0.19, 0.47), 0.04, 0.10, "Fur", rot=(-95, 0, 0))                       # snout poking out
    sphere((0, -0.245, 0.47), (0.02, 0.02, 0.02), "Nose")
    for sd in (-1, 1):
        sphere((sd * 0.05, -0.15, 0.53), (0.02, 0.012, 0.012), "Ink", subd=0)        # eye holes
        limb((sd * 0.06, 0.0, 0.10), (sd * 0.07, -0.03, 0.02), 0.03, 0.025, "Fur")
        sphere((sd * 0.07, -0.07, 0.015), (0.04, 0.06, 0.015), "Nose")
    limb((0, 0.13, 0.15), (0.05, 0.40, 0.05), 0.025, 0.008, "Nose")                  # tail

cc.parts = []; rat()                                                               # Thug: a spiked club
limb((0.13, -0.02, 0.34), (0.18, -0.12, 0.26), 0.03, 0.025, "Fur")
limb((0.19, -0.14, 0.22), (0.21, -0.16, 0.62), 0.025, 0.05, "Wood")
for k in range(4): cone((0.21 + 0.05 * math.cos(k * 1.6), -0.16 + 0.05 * math.sin(k * 1.6), 0.56), 0.012, 0.05, "Iron", rot=(90, 0, math.degrees(k * 1.6) + 90))
limb((-0.13, -0.02, 0.34), (-0.15, -0.10, 0.26), 0.03, 0.025, "Fur")
objs = export_groups({"Thug": cc.parts}, os.path.join(OUT_DIR, "Thug.fbx"), decimate_over=200, ratio=0.4)
for o in objs: o.location.x = 0.0
cc.parts = []; rat()                                                               # Bodyguard: a big round shield
cyl((-0.02, -0.20, 0.30), 0.22, 0.04, "Iron", rot=(90, 0, 0), verts=24)
cyl((-0.02, -0.225, 0.30), 0.12, 0.02, "Body", rot=(90, 0, 0), verts=24)
sphere((-0.02, -0.24, 0.30), (0.04, 0.02, 0.04), "Blanket")
objs = export_groups({"Bodyguard": cc.parts}, os.path.join(OUT_DIR, "Bodyguard.fbx"), decimate_over=200, ratio=0.4)
for o in objs: o.location.x = 0.6
cc.parts = []; rat()                                                               # Sapper: a pickaxe and a lit bomb
limb((0.13, -0.02, 0.34), (0.17, -0.10, 0.26), 0.03, 0.025, "Fur")
limb((0.18, -0.12, 0.20), (0.18, -0.12, 0.62), 0.018, 0.018, "Wood")
limb((0.06, -0.12, 0.60), (0.30, -0.12, 0.58), 0.022, 0.008, "Iron")
sphere((-0.17, -0.12, 0.26), (0.08, 0.08, 0.08), "Ink")
limb((-0.17, -0.12, 0.34), (-0.15, -0.12, 0.40), 0.008, 0.008, "Rope")
sphere((-0.15, -0.12, 0.41), (0.02, 0.02, 0.025), "Ember")
objs = export_groups({"Sapper": cc.parts}, os.path.join(OUT_DIR, "Sapper.fbx"), decimate_over=200, ratio=0.4)
for o in objs: o.location.x = 1.2

# ======================= the Black Market: a striped stall over a burrow =======================
cc.parts = []
cyl((0, 0, 0.03), 0.44, 0.06, "Earth", verts=24)
cyl((0.18, 0.10, 0.07), 0.12, 0.02, "Ink", verts=20)                               # the burrow entrance
torus((0.18, 0.10, 0.075), 0.12, 0.025, "Earth")
for (x, y) in [(-0.28, -0.20), (0.28, -0.20), (-0.28, 0.24), (0.28, 0.24)]:
    cyl((x, y, 0.28), 0.018, 0.50, "Wood")
for i in range(6):                                                                 # striped canopy
    cube((-0.27 + 0.108 * i, 0.02, 0.56), (0.055, 0.28, 0.012), "Body" if i % 2 == 0 else "Blanket", rot=(0, 0, 0), bevel=0.005)
cube((-0.12, -0.18, 0.12), (0.09, 0.07, 0.07), "Wood", bevel=0.01)                  # crates of junk
cube((-0.08, -0.16, 0.25), (0.06, 0.05, 0.05), "Wood", bevel=0.01)
sphere((0.08, -0.20, 0.12), (0.07, 0.07, 0.07), "Rope")                             # a sack
sphere((0.27, -0.21, 0.40), (0.035, 0.035, 0.045), "Ember")                         # lantern
limb((0.27, -0.21, 0.44), (0.27, -0.21, 0.53), 0.006, 0.006, "Iron")
cube((0.0, -0.33, 0.48), (0.14, 0.01, 0.05), "Wood", rot=(15, 0, 0), bevel=0.005)  # a crooked sign
sphere((0.0, -0.345, 0.49), (0.03, 0.005, 0.03), "Gold", subd=0)
objs = export_groups({"BlackMarket": cc.parts}, os.path.join(OUT_DIR, "BlackMarket.fbx"), decimate_over=150, ratio=0.4)
for o in objs: o.location.x = 2.0

# ======================= Tunnel Token: a molehill with a dark hole =======================
cc.parts = []
sphere((0, 0, 0.0), (0.20, 0.20, 0.12), "Earth")
cyl((0, -0.02, 0.10), 0.07, 0.03, "Ink", verts=16)
for a in (0.4, 2.0, 3.9, 5.2):
    sphere((0.18 * math.cos(a), 0.18 * math.sin(a), 0.02), (0.04, 0.04, 0.025), "Earth", subd=0)
objs = export_groups({"Tunnel": cc.parts}, os.path.join(OUT_DIR, "Tunnel.fbx"), decimate_over=100, ratio=0.4)
for o in objs: o.location.x = 2.8
render_preview(OUT_PNG, (0.0, -5.6, 1.6), (0.0, 0.0, 0.35), size=(1300, 600), lens=40)
print("done")
