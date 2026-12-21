# Scripted Horde of Millions miniatures (Blender 5.x, headless bpy): the Millions rabbit and the King of the Millions.
#   python3 horde.py <Millions.fbx> <KingOfTheMillions.fbx> <preview.png>
import bpy, math, sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
bpy.ops.wm.read_factory_settings(use_empty=True)
import cc_common as cc
from cc_common import *

OUT_M, OUT_K, OUT_PNG = (sys.argv[1:4] + ["/tmp/Millions.fbx", "/tmp/King.fbx", "/tmp/horde.png"][len(sys.argv[1:4]):])

make_materials({
    "Body":    "#D99B66",  # Horde primary
    "Blanket": "#F5E6D3",  # Horde secondary: belly, inner ears
    "Nose":    "#D98A8A",
    "Bone":    "#E8E0CC",  # teeth, cotton tail, ermine
    "Ink":     "#2A2320",
    "Royal":   "#9E2A2B",  # king's mantle
    "Gold":    "#F2B83B",
    "Carrot":  "#E8822E",
    "Leaf":    "#5E9E4B",
})

def ear(base, length, lean, tilt, s, bent=False):
    """Long ear rising from base; s = side (-1/1). Bent ears flop forward halfway up."""
    lower = length if not bent else length * 0.55
    c = (base[0] + s * 0.02, base[1], base[2] + lower * 0.5)
    sphere(c, (0.055 * length / 0.45, 0.026, lower * 0.53), "Body", rot=(tilt, s * lean, 0))
    sphere((c[0], c[1] - 0.012, c[2]), (0.032 * length / 0.45, 0.02, lower * 0.42), "Blanket", rot=(tilt, s * lean, 0))
    if bent:
        hl = length * 0.25   # upper half flops forward and down from the top of the lower half
        top = (c[0] + s * 0.01, base[1] - 0.866 * hl * 0.85, base[2] + lower - 0.5 * hl * 0.85)
        sphere(top, (0.05 * length / 0.45, 0.024, hl), "Body", rot=(120, 0, s * 8))
        sphere((top[0], top[1] - 0.012, top[2] + 0.01), (0.03 * length / 0.45, 0.02, hl * 0.8), "Blanket", rot=(120, 0, s * 8))

def rabbit(k=1.0):
    """A round, fluffy rabbit (front faces -Y): a chubby loaf of a body, a big round head, tall ears, wide black eyes,
    a tiny nose and a big cloud of a tail."""
    v = lambda x, y, z: (x * k, y * k, z * k)
    r = lambda x, y, z: (x * k, y * k, z * k)
    sphere(v(0, 0.06, 0.24), r(0.30, 0.31, 0.24), "Body")                        # chubby body
    sphere(v(0, -0.14, 0.24), r(0.19, 0.12, 0.17), "Blanket")                   # pale chest fluff
    for s in (-1, 1):
        sphere(v(s * 0.20, -0.06, 0.04), r(0.08, 0.15, 0.045), "Body", rot=(0, 0, s * -6))    # hind feet, mostly hidden under the body
        sphere(v(s * 0.07, -0.25, 0.17), r(0.04, 0.035, 0.03), "Body")                        # tiny front paws tucked in the fluff
    sphere(v(0, -0.06, 0.58), r(0.24, 0.22, 0.21), "Body")                       # big round head
    for s in (-1, 1):
        sphere(v(s * 0.13, -0.18, 0.53), r(0.09, 0.07, 0.07), "Body")            # round cheeks
        sphere(v(s * 0.12, -0.255, 0.62), r(0.035, 0.012, 0.028), "Ink", subd=0) # wide black eyes
        sphere(v(s * 0.11, -0.262, 0.635), r(0.009, 0.004, 0.009), "Bone", subd=0)
        tube([v(s * 0.05, -0.27, 0.54), v(s * 0.16, -0.28, 0.56)], 0.0025 * k, "Ink")   # whiskers
    sphere(v(0, -0.275, 0.56), r(0.028, 0.016, 0.02), "Nose", subd=0)          # tiny triangle nose
    tube([v(-0.03, -0.272, 0.52), v(0, -0.275, 0.535), v(0.03, -0.272, 0.52)], 0.003 * k, "Ink")   # smile
    for i, (dx, dy, dz, rr) in enumerate(((0, 0.34, 0.24, 0.11), (0.08, 0.38, 0.30, 0.08), (-0.08, 0.38, 0.30, 0.08),
                                         (0.07, 0.36, 0.16, 0.08), (-0.07, 0.36, 0.16, 0.08), (0, 0.42, 0.24, 0.07))):
        sphere(v(dx, dy, dz), r(rr, rr, rr), "Bone")                             # cloud of a tail

def ears(k=1.0, length=0.44):
    for s in (-1, 1):
        base = (s * 0.10 * k, -0.05 * k, 0.74 * k)
        c = (base[0] + s * 0.03 * k, base[1], base[2] + length * k * 0.5)
        sphere(c, (0.07 * k, 0.035 * k, length * k * 0.55), "Body", rot=(-4, s * 12, 0))
        sphere((c[0], c[1] - 0.02 * k, c[2] - 0.01 * k), (0.04 * k, 0.02 * k, length * k * 0.42), "Blanket", rot=(-4, s * 12, 0))

# ======================= Millions =======================
cc.parts = []
rabbit()
ears()
M = {"Millions": cc.parts}
millions = export_groups(M, OUT_M, decimate_over=250, ratio=0.2)[0]
millions.location.x = 10   # out of the way while the king is built

# ======================= King of the Millions: the same rabbit, bigger, with a gold crown and a royal cape =======================
cc.parts = []
K = 1.62   # 20% bigger than before

rabbit(K)
ears(K)
torus((0, -0.07 * K, 0.78 * K), 0.13 * K, 0.025 * K, "Gold")
for i in range(6):
    a = i / 6 * 2 * math.pi
    cone((0.13 * K * math.cos(a), -0.07 * K + 0.13 * K * math.sin(a), 0.85 * K), 0.03 * K, 0.11 * K, "Gold")
    sphere((0.13 * K * math.cos(a), -0.07 * K + 0.13 * K * math.sin(a), 0.91 * K), (0.018 * K, 0.018 * K, 0.018 * K), "Gold", subd=0)
sphere((0, -0.20 * K, 0.79 * K), (0.03 * K, 0.018 * K, 0.03 * K), "Royal", subd=0)   # ruby
# a royal cape: a red mantle round the back and shoulders with an ermine collar, clasped with gold under the chin
shell((0, 0.08 * K, 0.26 * K), (0.33 * K, 0.34 * K, 0.30 * K), "Royal", [((0, 0.0, 0.26 * K), (0, 1, 0)), ((0, 0, 0.42 * K), (0, 0, -1))], thick=0.02 * K)
torus((0, -0.04 * K, 0.40 * K), 0.24 * K, 0.045 * K, "Bone", scale=(1, 0.95, 0.75))
for i in range(7):
    a = math.radians(20 + i * 23)
    sphere((0.245 * K * math.cos(a), -0.04 * K + 0.23 * K * math.sin(a), 0.40 * K), (0.012 * K, 0.012 * K, 0.02 * K), "Ink", subd=0)
sphere((0, -0.27 * K, 0.40 * K), (0.035 * K, 0.02 * K, 0.035 * K), "Gold", subd=0)
KG = {"KingOfTheMillions": cc.parts}
king = export_groups(KG, OUT_K, decimate_over=250, ratio=0.35)[0]

# ======================= preview: the king and three of his Millions =======================
millions.location = (-1.1, 0.4, 0)
for dx, dy in ((-0.45, 0.9), (1.0, 0.5)):
    c = millions.copy(); c.data = millions.data; bpy.context.scene.collection.objects.link(c); c.location = (dx, dy, 0)
king.location = (0.2, -0.1, 0)
render_preview(OUT_PNG, (0.6, -4.2, 2.1), (0, 0.2, 0.6))
print("done")
