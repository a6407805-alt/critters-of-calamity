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

# ======================= A Band of Troublemakers: three tanukis carrying each other, like a festival float =======================
# Two tanukis shoulder the carrying poles of a little mikoshi platform; the third rides on top beating a taiko drum.
cc.parts = []
def offset_parts(start, dx, dy, dz):
    for o in cc.parts[start:]:
        o.location.x += dx; o.location.y += dy; o.location.z += dz
KB = 0.62
for side in (-1, 1):
    n0 = len(cc.parts)
    tanuki(KB, belly=1.1)
    tube([(-0.12, -0.08, 0.40), (0, -0.14, 0.36), (0.12, -0.08, 0.40)], 0.012, "Blanket")     # festival sash
    offset_parts(n0, side * 0.26, 0.0, 0.0)
    for s in (-1, 1):                                                                           # paws raised to the poles
        limb((side * 0.26 + s * 0.15, -0.05, 0.30), (side * 0.26 + s * 0.13, -0.02, 0.62), 0.035, 0.03, "Ink")
# carrying poles resting on their shoulders, and the platform on top
for y in (-0.12, 0.12):
    cyl((0, y, 0.64), 0.028, 1.15, "Wood", rot=(0, 90, 0), subd=0)
    for x in (-0.575, 0.575):
        sphere((x, y, 0.64), (0.035, 0.035, 0.035), "Gold", subd=0)                           # gold pole caps
cube((0, 0, 0.70), (0.30, 0.22, 0.035), "Wood", bevel=0.01, subd=0)                           # platform
for x in (-0.28, 0.28):
    for y in (-0.20, 0.20):
        cyl((x, y, 0.77), 0.014, 0.10, "Gold", subd=0)                                         # railing posts
for y in (-0.20, 0.20):
    cyl((0, y, 0.82), 0.010, 0.56, "Gold", rot=(0, 90, 0), subd=0)                             # gold rails
# the rider: a smaller pot-bellied drummer standing on the platform, leaf on its head
n0 = len(cc.parts)
KR = 0.62
tanuki(KR, belly=1.2)
bpy.ops.mesh.primitive_uv_sphere_add(segments=16, ring_count=8, location=(0.02, -0.03 * KR, 0.93 * KR))
lf = bpy.context.object; lf.scale = (0.04, 0.10, 0.012); lf.rotation_euler = (math.radians(10), 0, math.radians(20)); finish(lf, "Leaf", 1)
cyl((0, -0.24, 0.26), 0.14, 0.14, "Wood", rot=(90, 0, 0), subd=0)                             # taiko drum on the belly
cyl((0, -0.315, 0.26), 0.13, 0.01, "Bone", rot=(90, 0, 0), subd=0)
torus((0, -0.31, 0.26), 0.145, 0.009, "Blanket", rot=(90, 0, 0))
for s in (-1, 1):
    limb((s * 0.17, -0.10, 0.32), (s * 0.08, -0.36, 0.44), 0.011, 0.010, "Wood")              # drumsticks raised
    sphere((s * 0.08, -0.36, 0.44), (0.018, 0.018, 0.018), "Blanket", subd=0)
offset_parts(n0, 0.0, 0.0, 0.72)
B = export_groups({"BandOfTroublemakers": cc.parts}, os.path.join(OUT_DIR, "BandOfTroublemakers.fbx"), decimate_over=250, ratio=0.3)[0]

T.location = (-1.25, 0.3, 0)
c = T.copy(); c.data = T.data; bpy.context.scene.collection.objects.link(c); c.location = (1.35, 0.4, 0)
B.location = (0.1, -0.1, 0)
render_preview(OUT_PNG, (0.4, -4.4, 2.1), (0.05, 0.1, 0.7))
print("done")
