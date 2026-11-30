# Scripted Carnivorous Queen miniatures (Blender 5.x, headless bpy): the Larvae, the Ensnared cocoon, the Chrysalis
# (its unit piece) and the Carnivorous Queen. The Queen grows with her stage: meshes named "Count_2".."Count_4" show
# from that stage on (back spines, membranous wings, a crown of horns).
#   python3 queen.py <outdir> <preview.png>
import bpy, math, sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
bpy.ops.wm.read_factory_settings(use_empty=True)
import cc_common as cc
from cc_common import *
from mathutils import Vector

OUT_DIR = sys.argv[1] if len(sys.argv) > 1 else "/tmp"
OUT_PNG = sys.argv[2] if len(sys.argv) > 2 else "/tmp/queen.png"

make_materials({
    "Body":    "#4F6B2E",  # Queen primary: chitin
    "Blanket": "#C9B23A",  # secondary: sickly yellow bands, pupa skin
    "Ink":     "#2A2320",
    "Bone":    "#E8E0CC",  # fangs, claws
    "Silk":    "#EDE6D6",  # webbing
    "Hell":    "#7D1F21",  # eyes, maw
    "Gold":    "#F2B83B",
})

def smooth(pts, n=6):
    P = [Vector(p) for p in pts]; P = [P[0]] + P + [P[-1]]
    out = []
    for i in range(1, len(P) - 2):
        p0, p1, p2, p3 = P[i - 1], P[i], P[i + 1], P[i + 2]
        for j in range(n):
            t = j / n
            out.append(tuple(0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t ** 3)))
    out.append(tuple(P[-2]))
    return out

def leg(root, knee, foot, r, mat="Body"):
    limb(root, knee, r, r * 0.8, mat)
    limb(knee, foot, r * 0.8, r * 0.35, mat)
    sphere(knee, (r * 0.9, r * 0.9, r * 0.9), mat, subd=0)

# ======================= Larvae: a fat segmented grub rearing its head =======================
cc.parts = []
segs = [(0, 0.22, 0.08, 0.10), (0, 0.10, 0.10, 0.12), (0, -0.03, 0.14, 0.12), (0, -0.13, 0.22, 0.10), (0, -0.19, 0.31, 0.085)]
for i, (x, y, z, r) in enumerate(segs):
    sphere((x, y, z), (r * 1.05, r, r * 0.95), "Body" if i % 2 == 0 else "Blanket")
for s in (-1, 1):
    sphere((s * 0.04, -0.255, 0.34), (0.022, 0.016, 0.022), "Hell", subd=0)                  # beady eyes
    cone((s * 0.03, -0.27, 0.27), 0.014, 0.06, "Bone", rot=(70, s * 20, 0))                     # tiny mandibles
    for k in range(3):
        cone((s * 0.10, 0.12 - k * 0.11, 0.03), 0.015, 0.05, "Ink", rot=(0, s * 120, 0))       # stubby legs
LV = export_groups({"Larvae": cc.parts}, os.path.join(OUT_DIR, "Larvae.fbx"), decimate_over=250, ratio=0.3)[0]
LV.location.x = 10

# ======================= Ensnared: a victim wrapped in silk, eyes peeking out =======================
cc.parts = []
sphere((0, 0, 0.24), (0.15, 0.14, 0.25), "Silk")
sphere((0, -0.02, 0.50), (0.11, 0.10, 0.10), "Silk")
for k in range(7):                                                                          # wrapping threads
    z = 0.06 + k * 0.07
    rr = 0.15 * math.sqrt(max(0.05, 1 - ((z - 0.24) / 0.27) ** 2)) + 0.012
    torus((0, 0, z), rr, 0.008, "Silk", rot=(0, 8 * (-1) ** k, k * 23))
for s in (-1, 1):
    sphere((s * 0.035, -0.105, 0.52), (0.018, 0.01, 0.014), "Ink", subd=0)
tube(smooth([(0.08, 0.02, 0.58), (0.14, 0.05, 0.70), (0.10, 0.08, 0.82)]), 0.006, "Silk")   # the strand it hangs from
EN = export_groups({"Ensnared": cc.parts}, os.path.join(OUT_DIR, "Ensnared.fbx"), decimate_over=250, ratio=0.3)[0]
EN.location.x = 12

# ======================= Chrysalis (unit): a ridged pupa standing on silk roots =======================
cc.parts = []
sphere((0, 0, 0.30), (0.13, 0.12, 0.28), "Blanket")
sphere((0, 0, 0.60), (0.07, 0.065, 0.08), "Blanket")
for k in range(5):                                                                          # chitin ridges
    z = 0.12 + k * 0.09
    rr = 0.13 * math.sqrt(max(0.05, 1 - ((z - 0.30) / 0.30) ** 2)) + 0.006
    torus((0, 0, z), rr, 0.012, "Body", rot=(0, 0, 0))
for a in (30, 150, 270):                                                                    # gold spots
    sphere((0.12 * math.cos(math.radians(a)), 0.11 * math.sin(math.radians(a)), 0.36), (0.022, 0.022, 0.022), "Gold", subd=0)
for a in range(0, 360, 60):                                                                 # silk anchors
    tube(smooth([(0.06 * math.cos(math.radians(a)), 0.06 * math.sin(math.radians(a)), 0.06),
                 (0.16 * math.cos(math.radians(a)), 0.16 * math.sin(math.radians(a)), 0.02), (0.22 * math.cos(math.radians(a)), 0.22 * math.sin(math.radians(a)), 0.0)]), 0.008, "Silk")
CH = export_groups({"ChrysalisPupa": cc.parts}, os.path.join(OUT_DIR, "ChrysalisPupa.fbx"), decimate_over=250, ratio=0.3)[0]
CH.location.x = 14

# ======================= The Carnivorous Queen: an upright praying mantis =======================
# She stands tall on her four walking legs in a narrow stance (so she never covers the Egg Tokens around her feet),
# forelegs folded in front of her chest like a preacher's hands, a long slanted thorax, a triangular head and a slim
# abdomen swept back behind her.
cc.parts = []
# abdomen: a tapering, banded tail swept back and down
for k, (y, z, rx, ry, rz) in enumerate(((0.07, 0.43, 0.075, 0.10, 0.075), (0.15, 0.38, 0.07, 0.10, 0.07), (0.23, 0.32, 0.06, 0.10, 0.06), (0.30, 0.26, 0.045, 0.08, 0.045))):
    sphere((0, y, z), (rx, ry, rz), "Body" if k % 2 == 0 else "Blanket", rot=(35, 0, 0))
sphere((0, 0.00, 0.50), (0.085, 0.10, 0.11), "Body", rot=(-10, 0, 0))                      # waist / mesothorax
# prothorax: the long slanted "neck" of a mantis, rising to the head
for k, (y, z, rx, ry, rz) in enumerate(((-0.01, 0.58, 0.055, 0.055, 0.09), (-0.03, 0.68, 0.05, 0.05, 0.09), (-0.05, 0.78, 0.045, 0.045, 0.08))):
    sphere((0, y, z), (rx, ry, rz), "Body", rot=(-8, 0, 0))
torus((0, -0.03, 0.62), 0.058, 0.010, "Blanket", rot=(8, 0, 0))                            # yellow collar
torus((0, -0.05, 0.74), 0.050, 0.010, "Blanket", rot=(8, 0, 0))
# head: a wide triangle with big compound eyes
sphere((0, -0.08, 0.89), (0.095, 0.06, 0.065), "Body")
cone((0, -0.085, 0.84), 0.055, 0.07, "Body", rot=(180, 0, 0))                              # tapering chin
for s_ in (-1, 1):
    sphere((s_ * 0.085, -0.10, 0.91), (0.038, 0.034, 0.045), "Hell", subd=0)               # big eyes
    sphere((s_ * 0.092, -0.125, 0.92), (0.012, 0.01, 0.015), "Ink", subd=0)
    cone((s_ * 0.022, -0.125, 0.835), 0.012, 0.06, "Bone", rot=(165, s_ * 20, 0))          # mandibles
    tube(smooth([(s_ * 0.03, -0.10, 0.94), (s_ * 0.07, -0.13, 1.04), (s_ * 0.13, -0.15, 1.10)]), 0.005, "Ink")   # antennae
sphere((0, -0.14, 0.905), (0.012, 0.01, 0.012), "Hell", subd=0)
# raptorial forelegs, folded in front of the chest in prayer
for s_ in (-1, 1):
    sphere((s_ * 0.07, -0.05, 0.76), (0.030, 0.030, 0.030), "Body", subd=0)               # shoulder
    limb((s_ * 0.07, -0.05, 0.76), (s_ * 0.075, -0.17, 0.84), 0.026, 0.022, "Body")       # upper arm raised forward
    sphere((s_ * 0.075, -0.17, 0.84), (0.026, 0.026, 0.026), "Body", subd=0)              # elbow
    limb((s_ * 0.075, -0.17, 0.84), (s_ * 0.05, -0.20, 0.64), 0.022, 0.014, "Body")        # forearm folded back down
    for k in range(4):
        cone((s_ * 0.06, -0.21, 0.80 - k * 0.045), 0.007, 0.035, "Bone", rot=(-90, 0, 0))   # spikes along the forearm
    cone((s_ * 0.05, -0.20, 0.63), 0.012, 0.06, "Bone", rot=(175, 0, 0))                   # claw tip
# four walking legs in a narrow stance
for s_ in (-1, 1):
    leg((s_ * 0.06, -0.01, 0.50), (s_ * 0.17, -0.06, 0.34), (s_ * 0.13, -0.10, 0.0), 0.024)   # middle legs
    leg((s_ * 0.06, 0.06, 0.46), (s_ * 0.17, 0.14, 0.28), (s_ * 0.12, 0.12, 0.0), 0.024)      # hind legs
CORE = list(cc.parts)

# Stage 2: a row of spines along the back and tail
cc.parts = []
for k in range(5):
    cone((0, 0.06 + k * 0.06, 0.55 - k * 0.055), 0.020, 0.08, "Bone", rot=(-35 + k * 8, 0, 0))
S2 = list(cc.parts)
# Stage 3: membranous wings folded up along her back
cc.parts = []
for s_ in (-1, 1):
    sphere((s_ * 0.075, 0.17, 0.56), (0.014, 0.19, 0.075), "Silk", rot=(-28, 0, s_ * 6))                  # folded wing
    tube(smooth([(s_ * 0.04, 0.02, 0.60), (s_ * 0.08, 0.14, 0.60), (s_ * 0.09, 0.30, 0.50)]), 0.006, "Body")
S3 = list(cc.parts)
# Stage 4: a crown of horns and a gold-ringed brow, the apex predator
cc.parts = []
for a_ in range(-60, 61, 30):
    ra = math.radians(a_)
    cone((0.07 * math.sin(ra), -0.08 + 0.03 * math.cos(ra), 0.945), 0.016, 0.12 if a_ == 0 else 0.08, "Ink", rot=(-10, a_ * 0.5, 0))
torus((0, -0.08, 0.92), 0.075, 0.009, "Gold", rot=(10, 0, 0))
S4 = list(cc.parts)

QU = export_groups({"CarnivorousQueen": CORE, "Count_2": S2, "Count_3": S3, "Count_4": S4}, os.path.join(OUT_DIR, "CarnivorousQueen.fbx"), decimate_over=250, ratio=0.35)

# ======================= preview =======================
for m in QU: m.location = (0.2, 0, 0)
LV.location = (-1.0, -0.3, 0)
EN.location = (1.25, 0.3, 0)
CH.location = (-0.9, 0.8, 0)
render_preview(OUT_PNG, (0.2, -4.2, 2.0), (0.1, 0.2, 0.45))
print("done")
