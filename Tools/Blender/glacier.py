# Scripted Glacier Kingdom miniatures (Blender 5.x, headless bpy): the Penguin and The Emperor Penguin.
#   python3 glacier.py <outdir> <preview.png>
import bpy, math, sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
bpy.ops.wm.read_factory_settings(use_empty=True)
import cc_common as cc
from cc_common import *

OUT_DIR = sys.argv[1] if len(sys.argv) > 1 else "/tmp"
OUT_PNG = sys.argv[2] if len(sys.argv) > 2 else "/tmp/glacier.png"

make_materials({
    "Body":    "#24466B",  # Glacier primary: the penguin's back
    "Blanket": "#EAF4FA",  # secondary: white belly
    "Ink":     "#2A2320",
    "Carrot":  "#E8822E",  # beak and feet
    "Gold":    "#F2B83B",  # the emperor's neck patch
    "Ice":     "#BFE3F2",
    "Royal":   "#9E2A2B",
})

def penguin(k=1.0, emperor=False):
    v = lambda x, y, z: (x * k, y * k, z * k)
    sphere(v(0, 0.02, 0.26), v(0.17, 0.15, 0.25), "Body")                               # body
    sphere(v(0, -0.06, 0.25), v(0.13, 0.10, 0.21), "Blanket")                           # belly
    sphere(v(0, 0.0, 0.56), v(0.12, 0.11, 0.11), "Body")                                # head
    sphere(v(0, -0.07, 0.55), v(0.08, 0.05, 0.07), "Blanket")                           # face
    for s in (-1, 1):
        sphere(v(s * 0.045, -0.105, 0.58), v(0.018, 0.012, 0.02), "Ink", subd=0)        # eyes
        sphere(v(s * 0.04, -0.115, 0.59), v(0.006, 0.004, 0.006), "Blanket", subd=0)
        sphere(v(s * 0.17, 0.0, 0.30), v(0.035, 0.08, 0.16), "Body", rot=(10, s * -18, s * 12))   # flippers
        sphere(v(s * 0.07, -0.10, 0.02), v(0.05, 0.07, 0.02), "Carrot", subd=0)         # feet
        if emperor:
            sphere(v(s * 0.085, -0.04, 0.50), v(0.04, 0.03, 0.05), "Gold", subd=0)      # yellow ear patches
    cone(v(0, -0.15, 0.54), 0.03 * k, 0.09 * k, "Carrot", rot=(90, 0, 0))               # beak
    cone(v(0, 0.16, 0.06), 0.06 * k, 0.10 * k, "Body", rot=(-110, 0, 0))                # tail

# ======================= Penguin =======================
cc.parts = []
penguin()
# a tiny knitted scarf in the secondary color reads at board zoom
torus((0, 0, 0.47), 0.10, 0.025, "Ice", rot=(8, 0, 0))
PG = export_groups({"Penguin": cc.parts}, os.path.join(OUT_DIR, "Penguin.fbx"), decimate_over=250, ratio=0.3)[0]
PG.location.x = 10

# ======================= The Emperor Penguin =======================
cc.parts = []
K = 1.4
penguin(K, emperor=True)
# royal mantle over the shoulders
shell((0, 0.04 * K, 0.36 * K), (0.21 * K, 0.19 * K, 0.30 * K), "Royal", [((0, -0.02 * K, 0), (0, 1, 0)), ((0, 0, 0.12 * K), (0, 0, 1))], thick=0.025)
torus((0, 0.0, 0.66 * K), 0.08 * K, 0.014 * K, "Ice")                                  # crown of ice
for i in range(6):
    a = i / 6 * 2 * math.pi
    cone((0.08 * K * math.cos(a), 0.08 * K * math.sin(a), 0.71 * K), 0.02 * K, 0.10 * K, "Ice", rot=(0, 0, 0))
# an icicle sceptre
limb((0.24 * K, -0.10 * K, 0.04), (0.26 * K, -0.12 * K, 0.62 * K), 0.016, 0.014, "Gold")
cone((0.26 * K, -0.12 * K, 0.70 * K), 0.045, 0.16, "Ice", rot=(0, 0, 0))
EP = export_groups({"EmperorPenguin": cc.parts}, os.path.join(OUT_DIR, "EmperorPenguin.fbx"), decimate_over=250, ratio=0.35)[0]

# ======================= preview =======================
PG.location = (-0.9, 0.2, 0)
for dx, dy in ((-0.45, 0.8), (0.9, 0.5)):
    c = PG.copy(); c.data = PG.data; bpy.context.scene.collection.objects.link(c); c.location = (dx, dy, 0)
EP.location = (0.1, -0.1, 0)
render_preview(OUT_PNG, (0.3, -4.0, 1.9), (0, 0.2, 0.45))
print("done")
