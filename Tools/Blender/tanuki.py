# Scripted Trouble Making Tanukis miniatures (Blender 5.x, headless bpy): the Tanuki and A Band of Troublemakers.
#   python3 tanuki.py <outdir> <preview.png>
import bpy, math, sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
bpy.ops.wm.read_factory_settings(use_empty=True)
import cc_common as cc
from cc_common import *

OUT_DIR = sys.argv[1] if len(sys.argv) > 1 else "/tmp"
OUT_PNG = sys.argv[2] if len(sys.argv) > 2 else "/tmp/tanuki.png"

make_materials({
    "Body":    "#CC9A2E",  # Tanuki primary
    "Belly":   "#D8A77A",
    "Blanket": "#F2C94C",  # Tanuki secondary: scarf, drum cord
    "Ink":     "#2A2320",  # eye mask, paws, tail rings
    "Bone":    "#E8E0CC",  # muzzle, drum skin
    "Rope":    "#E5D5B5",  # straw hat
    "Wood":    "#8A6440",
    "Gold":    "#F2B83B",  # Anankian coin
    "Leaf":    "#5E9E4B",
    "Nose":    "#2A2320",
})

def tanuki(k=1.0, belly=1.0):
    """Upright tanuki, front faces -Y, ~1.0*k tall to the top of the head."""
    v = lambda x, y, z: (x * k, y * k, z * k)
    for s in (-1, 1):
        sphere(v(s * 0.13, -0.03, 0.12), (0.10 * k, 0.12 * k, 0.12 * k), "Ink")                  # dark legs
        sphere(v(s * 0.13, -0.12, 0.03), (0.08 * k, 0.10 * k, 0.03 * k), "Ink", subd=0)
    sphere(v(0, 0.0, 0.38), (0.27 * k * belly, 0.25 * k * belly, 0.28 * k), "Body")              # round body
    sphere(v(0, -0.12 * belly, 0.34), (0.20 * k * belly, 0.16 * k * belly, 0.21 * k), "Belly")    # big belly
    sphere(v(0, -0.04, 0.72), (0.20 * k, 0.18 * k, 0.17 * k), "Body")                             # head
    sphere(v(0, -0.17, 0.68), (0.10 * k, 0.09 * k, 0.07 * k), "Bone")                             # pale muzzle
    sphere(v(0, -0.255, 0.70), (0.035 * k, 0.025 * k, 0.025 * k), "Nose", subd=0)
    for s in (-1, 1):
        sphere(v(s * 0.10, -0.15, 0.75), (0.075 * k, 0.04 * k, 0.05 * k), "Ink", rot=(0, s * 25, 0))   # the bandit mask
        sphere(v(s * 0.10, -0.185, 0.765), (0.022 * k, 0.012 * k, 0.022 * k), "Bone", subd=0)         # eye glints
        sphere(v(s * 0.105, -0.19, 0.76), (0.013 * k, 0.008 * k, 0.013 * k), "Ink", subd=0)
        sphere(v(s * 0.15, -0.02, 0.87), (0.06 * k, 0.03 * k, 0.06 * k), "Ink")                      # round ears
        sphere(v(s * 0.26, -0.10, 0.42), (0.065 * k, 0.065 * k, 0.09 * k), "Ink")                    # arms / paws
    # big bushy striped tail
    for i in range(5):
        t = i / 4
        sphere(v(0.04 * t, 0.26 + 0.10 * t, 0.16 + 0.20 * t), (0.11 * k, 0.11 * k, 0.09 * k), "Ink" if i % 2 else "Body")

# ======================= Tanuki: straw hat, coin pouch on the back =======================
cc.parts = []
tanuki()
cyl((0, -0.03, 0.86), 0.26, 0.03, "Rope", subd=0)                                     # wide straw hat brim
cone((0, -0.03, 0.94), 0.17, 0.14, "Rope")
tube([(-0.17, -0.12, 0.62), (0, -0.21, 0.56), (0.17, -0.12, 0.62)], 0.025, "Blanket")  # scarf
cyl((0.0, 0.25, 0.42), 0.12, 0.035, "Gold", rot=(80, 0, 0), subd=0)                    # a stolen Anankian coin on the back
cube((0.0, 0.272, 0.42), (0.035, 0.01, 0.035), "Ink", rot=(80, 0, 45), bevel=0, subd=0)
tube([(-0.18, -0.10, 0.58), (-0.10, 0.20, 0.52), (0.0, 0.25, 0.50)], 0.012, "Wood")
T = export_groups({"Tanuki": cc.parts}, os.path.join(OUT_DIR, "Tanuki.fbx"), decimate_over=250, ratio=0.25)[0]
T.location.x = 10

# ======================= A Band of Troublemakers: three tanukis climbing over each other =======================
# The bottom one braces on all fours, the middle one scrambles up its back, and the top one stands on the middle
# one's shoulders, reaching up.
cc.parts = []
from mathutils import Matrix
def place(start, rot_x, rot_z, offset):
    """Tilts the parts added since start (about X, then Z, around the origin) and moves them."""
    m = Matrix.Translation(offset) @ Matrix.Rotation(math.radians(rot_z), 4, 'Z') @ Matrix.Rotation(math.radians(rot_x), 4, 'X')
    bpy.context.view_layer.update()   # new objects' world matrices are stale until the scene updates
    for o in cc.parts[start:]:
        o.matrix_world = m @ o.matrix_world
KB = 0.60
n0 = len(cc.parts); tanuki(KB, belly=1.15)                       # bottom: squatting under the weight
place(n0, 0, 0, (0.0, -0.10, 0.0))
n0 = len(cc.parts); tanuki(KB, belly=1.0)                        # middle: standing on its back, clinging to its head
place(n0, -6, 10, (0.07, 0.10, 0.34))
for s in (-1, 1):
    limb((0.07 + s * 0.12, 0.04, 0.60), (0.03 + s * 0.10, -0.02, 0.56), 0.042, 0.038, "Ink")   # short stubby arms
    sphere((0.03 + s * 0.10, -0.03, 0.555), (0.042, 0.042, 0.034), "Ink", subd=0)              # paws on the bottom one's head
n0 = len(cc.parts); tanuki(KB * 0.92, belly=1.0)                 # top: scrambling over the middle one's head
place(n0, -10, -14, (-0.05, 0.26, 0.68))
for s in (-1, 1):
    limb((-0.05 + s * 0.11, 0.21, 0.91), (0.02 + s * 0.09, 0.15, 0.865), 0.040, 0.036, "Ink")
    sphere((0.02 + s * 0.09, 0.14, 0.86), (0.040, 0.040, 0.032), "Ink", subd=0)
tube([(-0.17, -0.22, 0.38), (0.0, -0.30, 0.34), (0.17, -0.22, 0.38)], 0.014, "Blanket")   # festival sash on the bottom one
B = export_groups({"BandOfTroublemakers": cc.parts}, os.path.join(OUT_DIR, "BandOfTroublemakers.fbx"), decimate_over=250, ratio=0.3)[0]

T.location = (-1.25, 0.3, 0)
c = T.copy(); c.data = T.data; bpy.context.scene.collection.objects.link(c); c.location = (1.35, 0.4, 0)
B.location = (0.1, -0.1, 0)
render_preview(OUT_PNG, (0.4, -4.4, 2.1), (0.05, 0.1, 0.7))
print("done")
