# Units remodelled from the painted reference art (Dec 2026): the Frog (with its Mushroom Hat as gear), the Toad
# Alchemist, the Cockatrice, the Mole, the Shrew and the Mole and Shrew duo. These replace the versions from toads.py,
# cockatrice.py and negotiators.py (those scripts still build the buildings and tokens).
#   python3 ref_units.py <models dir> <preview dir>
import bpy, math, sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
bpy.ops.wm.read_factory_settings(use_empty=True)
import cc_common as cc
from cc_common import *

OUT_DIR = sys.argv[1] if len(sys.argv) > 1 else "/tmp"
PREV = sys.argv[2] if len(sys.argv) > 2 else "/tmp"

# Material names are matched by CritterModels.cs; the hex values here only colour the previews.
make_materials({
    "Body":    "#A8501A",  # faction primary (the Frog's scarf; the Cockatrice's wing bones, emerald in game)
    "Toad":    "#7F9150",  # olive frog skin
    "Cream":   "#E6D9B0",  # pale bellies and throats
    "Wizard":  "#5B4470",  # the Alchemist's purple hat and cape
    "Royal":   "#B8402E",  # mushroom caps, rooster comb and wattles
    "Fleece":  "#EADFC8",  # mushroom spots and gills, hat mushrooms
    "Ink":     "#2A2320",
    "Bone":    "#F1E9D2",
    "Gold":    "#D8B04A",
    "Leather": "#6B4A2E",
    "Potion":  "#7BC46A",
    "Glass":   "#CFE3DF",
    "Wood":    "#8A6440",
    "Feather": "#A89C8A",  # the Cockatrice's grey-tan plumage
    "Scale":   "#8D9196",  # its serpent scales
    "Beak":    "#E3B84A",  # rooster-yellow beak
    "Cloth":   "#124C36",  # wing membranes (game: the Cockatrice primary toward ink, a dark emerald)
    "Brown":   "#6B4A33",  # the Mole's fur
    "Mouse":   "#8C7B6A",  # the Shrew's fur
    "Nose":    "#D98A8A",
})

def frog_body(s=1.0, ox=0.0, oy=0.0, oz=0.0, lids=True):
    """The squat sitting toad of the references: a wide pear body, cream belly, heavy-lidded eyes on top of the head,
    a wide flat mouth, splayed front toes and back legs folded at the sides. Front faces -Y. Height ~0.55*s."""
    W = 1.22                                                                 # wide and fat
    X = lambda x, y, z: (ox + x * s * W, oy + y * s, oz + z * s)
    R = lambda a, b, c: (a * s * W, b * s, c * s)
    sphere(X(0, 0.05, 0.22), R(0.31, 0.29, 0.24), "Toad")                    # body
    sphere(X(0, -0.10, 0.20), R(0.23, 0.18, 0.19), "Cream")                  # belly
    sphere(X(0, -0.04, 0.42), R(0.26, 0.22, 0.15), "Toad")                   # broad head
    sphere(X(0, -0.13, 0.37), R(0.21, 0.12, 0.08), "Cream")                  # throat
    for sd in (-1, 1):
        sphere(X(sd * 0.11, -0.13, 0.53), R(0.075, 0.07, 0.06), "Toad")      # eye bumps
        sphere(X(sd * 0.11, -0.185, 0.525), R(0.05, 0.025, 0.035), "Ink", subd=0)
        if lids: cube(X(sd * 0.11, -0.19, 0.56), R(0.06, 0.02, 0.016), "Toad", rot=(18, 0, 0), bevel=0.01)   # sleepy lids
        # back legs folded at the sides
        sphere(X(sd * 0.25, 0.08, 0.10), R(0.11, 0.17, 0.10), "Toad", rot=(0, 0, sd * 15))
        sphere(X(sd * 0.27, -0.08, 0.02), R(0.08, 0.10, 0.025), "Toad")
        # front legs and splayed toes
        limb(X(sd * 0.15, -0.14, 0.18), X(sd * 0.16, -0.22, 0.03), 0.04 * s, 0.035 * s, "Toad")
        for a in (-35, 0, 35):
            r = math.radians(a)
            limb(X(sd * 0.16, -0.23, 0.02), X(sd * 0.16 + math.sin(r) * 0.07, -0.23 - math.cos(r) * 0.06, 0.012), 0.014 * s, 0.012 * s, "Toad")
            sphere(X(sd * 0.16 + math.sin(r) * 0.075, -0.23 - math.cos(r) * 0.065, 0.012), R(0.018, 0.018, 0.012), "Toad", subd=0)
    for (x, y, z) in [(0.18, 0.10, 0.36), (-0.20, 0.06, 0.32), (0.10, 0.20, 0.30), (-0.08, 0.18, 0.38), (0.22, -0.02, 0.28)]:
        sphere(X(x, y, z), R(0.025, 0.025, 0.015), "Toad", subd=0)          # warts

def mushroom_cap(c, R, H, spots=9):
    """A domed red toadstool cap with cream spots and cream gills underneath."""
    shell(c, (R, R, H), "Royal", keep=[(c, (0, 0, 1))], thick=0.02)
    cyl((c[0], c[1], c[2] + 0.004), R * 0.97, 0.012, "Fleece", verts=28)
    for i in range(spots):
        a = i * 2.39996
        rr = R * (0.0 if i == 0 else (0.45 if i < 5 else 0.78))
        z = c[2] + H * math.sqrt(max(0.0, 1 - (rr / R) ** 2))
        sphere((c[0] + rr * math.cos(a), c[1] + rr * math.sin(a), z + 0.003), (R * 0.15, R * 0.15, R * 0.06), "Fleece", subd=0)

# ======================= Frog (with Gear_mushroom_hat): the Alchemist's body with a red scarf and a toadstool cap =======================
cc.parts = []
frog_body(1.25)
# the scarf: a band round the neck and a knot with two tails at the front (sized for the Alchemist's body)
torus((0, -0.05, 0.41), 0.27, 0.035, "Body", scale=(1.24, 0.95, 0.7))
sphere((0, -0.33, 0.39), (0.05, 0.035, 0.045), "Body")
for sd in (-1, 1):
    cube((sd * 0.05, -0.35, 0.31), (0.035, 0.012, 0.075), "Body", rot=(10, sd * 25, 0), bevel=0.01)
frog = list(cc.parts)
cc.parts = []
# the red toadstool is worn like a cap: a hollow dome pulled down over the crown (no flat underside, so nothing floats),
# a ring of cream gills round the inside of the rim, tipped back so the eyes peek out under the front edge
HC, HR, HH = (0, -0.02, 0.585), 0.50, 0.36
shell(HC, (HR, HR, HH), "Royal", keep=[(HC, (0, 0, 1))], thick=0.025)
torus((HC[0], HC[1], HC[2] + 0.012), HR * 0.86, HR * 0.11, "Fleece", scale=(1, 1, 0.22))
for i in range(12):
    a = i * 2.39996
    rr = HR * (0.0 if i == 0 else (0.45 if i < 5 else 0.78))
    z = HC[2] + HH * math.sqrt(max(0.0, 1 - (rr / HR) ** 2))
    sphere((HC[0] + rr * math.cos(a), HC[1] + rr * math.sin(a), z + 0.004), (HR * 0.15, HR * 0.15, HR * 0.06), "Fleece", subd=0)
hat = list(cc.parts)
from mathutils import Matrix                                   # tipped back on the head, front edge raised
bpy.context.view_layer.update()
pivot = Matrix.Translation((0, HC[1], HC[2] + 0.12))
for o in hat:
    o.matrix_world = pivot @ Matrix.Rotation(math.radians(-22), 4, 'X') @ pivot.inverted() @ o.matrix_world
export_groups({"Frog": frog, "Gear_mushroom_hat": hat}, os.path.join(OUT_DIR, "Frog.fbx"), decimate_over=250, ratio=0.4)
render_preview(os.path.join(PREV, "frog.png"), (1.6, -2.2, 0.9), (0, 0, 0.45), size=(600, 600), lens=45)
bpy.context.scene.camera.location = (2.7, 0.0, 0.6)
bpy.context.scene.camera.rotation_euler = (Vector((0, 0, 0.5)) - bpy.context.scene.camera.location).to_track_quat('-Z', 'Y').to_euler()
bpy.context.scene.render.filepath = os.path.join(PREV, "frog_side.png"); bpy.ops.render.render(write_still=True)
for o in list(bpy.data.objects): bpy.data.objects.remove(o)

# ======================= Toad Alchemist =======================
cc.parts = []
frog_body(1.25)
# purple cape over the shoulders and back, gold brooch
shell((0, 0.06, 0.30), (0.50, 0.38, 0.36), "Wizard", keep=[((0, 0.06, 0.30), (0, 0.55, 0.3))], thick=0.025)
shell((0, -0.02, 0.42), (0.44, 0.33, 0.20), "Wizard", keep=[((0, -0.02, 0.40), (0, 0, 1))], thick=0.02)
cyl((0, -0.30, 0.44), 0.045, 0.02, "Gold", rot=(90, 0, 0))
cyl((0, -0.31, 0.44), 0.025, 0.02, "Leather", rot=(90, 0, 0))
# strap across the chest to a satchel on the left hip, a corked potion poking out
tube([(0.18, -0.29, 0.45), (-0.06, -0.33, 0.36), (-0.36, -0.22, 0.24)], 0.018, "Leather")
cube((-0.44, -0.10, 0.20), (0.09, 0.12, 0.10), "Leather", bevel=0.025)
cube((-0.45, -0.20, 0.25), (0.085, 0.02, 0.05), "Leather", rot=(-15, 0, 0), bevel=0.01)   # flap
cube((-0.45, -0.225, 0.22), (0.015, 0.006, 0.02), "Gold", bevel=0, subd=0)
sphere((-0.41, -0.04, 0.35), (0.06, 0.06, 0.07), "Glass")
sphere((-0.41, -0.04, 0.33), (0.052, 0.052, 0.045), "Potion")
cyl((-0.41, -0.04, 0.44), 0.022, 0.07, "Glass")
cyl((-0.41, -0.04, 0.49), 0.026, 0.04, "Wood")
# the wizard hat: wide floppy brim, tall cone bent back at the tip
shell((0, -0.02, 0.70), (0.62, 0.62, 0.12), "Wizard", keep=[((0, -0.02, 0.76), (0, 0, 1))], thick=0.02)   # wide drooping brim
torus((0, -0.02, 0.76), 0.47, 0.03, "Wizard", scale=(1, 1, 0.6))
pts = [(0, -0.02, 0.78), (0, 0.0, 1.01), (0, 0.05, 1.21), (0, 0.14, 1.34), (0, 0.26, 1.39)]
rads = [0.27, 0.19, 0.12, 0.07, 0.03]
for (a, b, r1, r2) in zip(pts, pts[1:], rads, rads[1:]):
    limb(a, b, r1, r2, "Wizard")
    sphere(b, (r2, r2, r2), "Wizard", subd=0)
# mushrooms instead of crescents: flat cream toadstool shapes on the hat cone and the brim
def flat_mushroom(c, normal_y, sz, rz=0.0):
    sphere((c[0], c[1], c[2] + sz * 0.35), (sz * 0.55, sz * 0.12, sz * 0.35), "Fleece", subd=0, rot=(normal_y, 0, rz))
    cube((c[0], c[1], c[2]), (sz * 0.15, sz * 0.10, sz * 0.25), "Fleece", rot=(normal_y, 0, rz), bevel=0.004, subd=0)
for (x, y, z, sz, ry, rz) in [(0.0, -0.245, 0.94, 0.14, 10, 0), (0.17, -0.14, 1.04, 0.10, 10, 45), (-0.16, -0.16, 0.92, 0.11, 10, -45), (0.0, -0.10, 1.18, 0.08, 25, 0)]:
    flat_mushroom((x, y, z), ry, sz, rz)
for k in range(5):
    a = math.radians(-120 + k * 30)
    x, y = 0.44 * math.sin(a), -0.02 - 0.44 * math.cos(a)
    sphere((x, y, 0.772), (0.05, 0.05, 0.012), "Fleece", subd=0)
    cube((x, y - 0.0, 0.768), (0.015, 0.03, 0.006), "Fleece", rot=(0, 0, math.degrees(a)), bevel=0, subd=0)
export_groups({"ToadAlchemist": cc.parts}, os.path.join(OUT_DIR, "ToadAlchemist.fbx"), decimate_over=250, ratio=0.4)
render_preview(os.path.join(PREV, "alchemist.png"), (1.3, -2.6, 1.3), (0, 0, 0.6), size=(600, 600), lens=45)
for o in list(bpy.data.objects): bpy.data.objects.remove(o)

# ======================= Cockatrice: a scruffy crouching rooster with a serpent's tail =======================
cc.parts = []
for sd in (-1, 1):                                                      # short scaly legs, long dark talons
    limb((sd * 0.13, -0.02, 0.26), (sd * 0.15, -0.08, 0.04), 0.05, 0.035, "Leather")
    for k in range(3): torus((sd * 0.145, -0.055, 0.09 + 0.05 * k), 0.04, 0.007, "Leather")
    for a in (-35, 0, 35):
        r = math.radians(a)
        tip = (sd * 0.15 + math.sin(r) * 0.15, -0.08 - math.cos(r) * 0.15, 0.015)
        limb((sd * 0.15, -0.08, 0.035), tip, 0.024, 0.015, "Leather")
        cone((tip[0] + math.sin(r) * 0.035, tip[1] - math.cos(r) * 0.035, 0.012), 0.014, 0.08, "Ink", rot=(90, 0, -a))
    limb((sd * 0.15, -0.06, 0.035), (sd * 0.15, 0.07, 0.02), 0.02, 0.013, "Leather")
sphere((0, 0.12, 0.34), (0.30, 0.42, 0.22), "Scale", rot=(-5, 0, 0))   # grey scaly body, low and long
tail = [(0, 0.45, 0.36), (0.05, 0.75, 0.28), (0.20, 1.00, 0.18), (0.45, 1.12, 0.11), (0.72, 1.05, 0.07), (0.88, 0.85, 0.05)]
trad = [0.19, 0.15, 0.11, 0.08, 0.055, 0.025]
for (a, b, r1, r2) in zip(tail, tail[1:], trad, trad[1:]):
    limb(a, b, r1, r2, "Scale")
    sphere(b, (r2, r2, r2), "Scale", subd=0)
for i in range(len(tail) - 1):
    a, b = tail[i], tail[i + 1]
    for t in (0.3, 0.8):
        p = [a[j] + (b[j] - a[j]) * t for j in range(3)]
        r = trad[i] + (trad[i + 1] - trad[i]) * t
        cone((p[0], p[1], p[2] + r * 0.95), r * 0.35, r * 0.9, "Bone")
# shaggy plumage: rows of long feathers hanging down over the shoulders, breast and flanks like shingles
def feather(c, yaw, tilt, L=0.20, W=0.06):
    """A long ragged feather hanging down and slightly out, ending in a point."""
    sphere(c, (W, W * 0.4, L * 0.5), "Feather", subd=1, rot=(tilt, 0, yaw))
    t = math.radians(tilt); yw = math.radians(yaw)
    d = (-math.sin(yw) * math.sin(t), math.cos(yw) * math.sin(t), -math.cos(t))      # the feather's downward axis
    k = L * 0.5 + L * 0.15
    cone((c[0] + d[0] * k, c[1] + d[1] * k, c[2] + d[2] * k), W * 0.75, L * 0.3, "Feather", rot=(180 + tilt, 0, yaw))
for row, (z, rx, ry, n) in enumerate([(0.40, 0.30, 0.33, 15), (0.54, 0.25, 0.26, 13), (0.68, 0.19, 0.19, 11), (0.80, 0.14, 0.14, 9)]):
    for i in range(n):
        a = i / n * math.tau + row * 0.25
        if math.sin(a) > 0.6 and row < 2: continue                  # leave the rump scaly where the tail starts
        x, y = rx * math.cos(a), 0.02 + ry * math.sin(a)
        yaw = math.degrees(a) + 90
        j = ((i * 7919 + row * 104729) % 100) / 100.0                          # deterministic jitter
        feather((x, y, z), yaw + (j - 0.5) * 25, 6 + j * 14, (0.26 - row * 0.03) * (0.8 + 0.45 * j), 0.055 - row * 0.005)
sphere((0, -0.06, 0.70), (0.17, 0.16, 0.16), "Feather")
# head: bare red face, a huge staring eye on each side, hooked pale beak, tall serrated comb, long wattles
sphere((0, -0.18, 0.88), (0.16, 0.17, 0.15), "Feather")
sphere((0, -0.27, 0.88), (0.125, 0.12, 0.12), "Royal")
for sd in (-1, 1):
    sphere((sd * 0.10, -0.27, 0.92), (0.07, 0.07, 0.07), "Bone")
    sphere((sd * 0.155, -0.285, 0.925), (0.026, 0.03, 0.03), "Ink", subd=0)
    torus((sd * 0.10, -0.27, 0.92), 0.07, 0.01, "Royal", rot=(0, 90, 0))
cone((0, -0.45, 0.885), 0.062, 0.17, "Beak", rot=(100, 0, 0))             # a proper rooster beak: upper mandible
cone((0, -0.42, 0.845), 0.038, 0.10, "Beak", rot=(108, 0, 0))             # lower mandible
for sd in (-1, 1): sphere((sd * 0.018, -0.44, 0.915), (0.008, 0.008, 0.006), "Ink", subd=0)   # nostrils

# dragon wings: a bony arm with three finger spars and a leathery membrane stretched between them and the body
import bmesh
def membrane(hub, rim, mat):
    """A leathery sheet fanned out from the hub (the wrist) to each rim point in turn: no gaps on a scalloped edge."""
    me = bpy.data.meshes.new("wing"); bm = bmesh.new()
    h = bm.verts.new(hub); vs = [bm.verts.new(p) for p in rim]
    for i in range(len(vs) - 1): bm.faces.new((h, vs[i], vs[i + 1]))
    bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new("wing", me); bpy.context.collection.objects.link(o)
    sm = o.modifiers.new("Thick", 'SOLIDIFY'); sm.thickness = 0.015; sm.offset = 0.0
    return finish(o, mat, 0)
for sd in (-1, 1):
    sh, el, wr = (sd * 0.22, 0.06, 0.62), (sd * 0.48, 0.16, 0.94), (sd * 0.62, 0.30, 1.04)
    tips = [(sd * 1.00, 0.42, 0.98), (sd * 0.92, 0.62, 0.62), (sd * 0.62, 0.62, 0.40)]
    limb(sh, el, 0.045, 0.035, "Body"); limb(el, wr, 0.035, 0.03, "Body")
    sphere(el, (0.04, 0.04, 0.04), "Body", subd=0); sphere(wr, (0.035, 0.035, 0.035), "Body", subd=0)
    cone((wr[0] + sd * 0.03, wr[1] - 0.02, wr[2] + 0.06), 0.02, 0.09, "Bone", rot=(-20, sd * 30, 0))   # thumb claw
    for t in tips:
        limb(wr, t, 0.022, 0.008, "Body")
    def dip(a, b, k=0.30):   # a scalloped trailing edge: pulled in toward the wrist between the finger tips
        m = [(a[i] + b[i]) / 2 for i in range(3)]
        return tuple(m[i] + (wr[i] - m[i]) * k for i in range(3))
    base = (sd * 0.22, 0.38, 0.42)
    membrane(wr, [el, sh, base, dip(tips[2], base, 0.2), tips[2], dip(tips[1], tips[2]), tips[1], dip(tips[0], tips[1]), tips[0]], "Cloth")
# the comb: one solid flat blade sunk into the crown, with rounded lobes along its top that overlap at their
# roots, so from the side it reads as a single fleshy serrated crest with no gaps
sphere((0, -0.15, 1.00), (0.034, 0.21, 0.075), "Royal")
for i, (y, h) in enumerate([(-0.33, 0.07), (-0.245, 0.10), (-0.155, 0.115), (-0.065, 0.10), (0.02, 0.075)]):
    sphere((0, y, 1.03 + h * 0.55), (0.03, 0.058, h), "Royal", rot=(-12 + i * 6, 0, 0))
for sd in (-1, 1):
    sphere((sd * 0.04, -0.37, 0.70), (0.045, 0.035, 0.13), "Royal")         # long wattles
export_groups({"Cockatrice": cc.parts}, os.path.join(OUT_DIR, "Cockatrice.fbx"), decimate_over=250, ratio=0.4)
render_preview(os.path.join(PREV, "cockatrice.png"), (1.6, -2.8, 1.6), (0.15, 0.3, 0.6), size=(700, 600), lens=40)
for o in list(bpy.data.objects): bpy.data.objects.remove(o)

# ======================= Mole and Shrew =======================
def mole(ox=0.0, oy=0.0, s=1.0, bag=True):
    """A big round furry brown mole in brass goggles and a leather harness, smiling, with huge pale digging claws."""
    X = lambda x, y, z: (ox + x * s, oy + y * s, z * s)
    R = lambda *v: tuple(a * s for a in v)
    sphere(X(0, 0.04, 0.30), R(0.38, 0.33, 0.30), "Brown")                 # round, bottom-heavy furry body
    sphere(X(0, -0.08, 0.58), R(0.28, 0.25, 0.23), "Brown")                # head: the highest point, no hump behind it
    for (x, y, z) in [(0, 0.02, 0.80), (0.09, -0.04, 0.79), (-0.08, 0.06, 0.79)]:
        cone(X(x, y, z), 0.03 * s, 0.06 * s, "Brown")                       # a few fuzzy tufts on the crown
    # the long pink-tipped mole snout poking forward from under the goggles
    limb(X(0, -0.25, 0.56), X(0, -0.43, 0.52), 0.075 * s, 0.035 * s, "Brown")
    sphere(X(0, -0.44, 0.52), R(0.042, 0.04, 0.036), "Nose")
    sphere(X(0, -0.28, 0.465), R(0.05, 0.025, 0.022), "Ink", subd=0)        # a small happy open mouth under it
    sphere(X(0, -0.285, 0.46), R(0.03, 0.015, 0.012), "Nose", subd=0)
    for sd in (-1, 1):
        cyl(X(sd * 0.10, -0.29, 0.66), 0.075 * s, 0.05 * s, "Gold", rot=(75, 0, 0))   # goggle rims
        cyl(X(sd * 0.10, -0.315, 0.666), 0.058 * s, 0.02 * s, "Ink", rot=(75, 0, 0))
        sphere(X(sd * 0.12, -0.325, 0.685), R(0.015, 0.005, 0.015), "Glass", subd=0)
        # the strap runs from each rim back round the head, sitting on the fur
        tube([X(sd * 0.175, -0.27, 0.66), X(sd * 0.26, -0.15, 0.67), X(sd * 0.28, 0.0, 0.67), X(sd * 0.20, 0.13, 0.68), X(0, 0.18, 0.69)], 0.016 * s, "Leather")
        # arms come out of the sides and the big pink digging hands rest flat on the ground in front, claws forward
        limb(X(sd * 0.30, -0.06, 0.24), X(sd * 0.27, -0.22, 0.06), 0.08 * s, 0.065 * s, "Brown")
        sphere(X(sd * 0.27, -0.26, 0.04), R(0.11, 0.10, 0.04), "Nose")
        for k in range(4):
            cone(X(sd * (0.20 + 0.045 * k), -0.38, 0.03), 0.022 * s, 0.13 * s, "Bone", rot=(92, 0, sd * (6 - 4 * k)))
    cyl(X(0, -0.305, 0.66), 0.015 * s, 0.03 * s, "Gold", rot=(0, 90, 0))   # goggle bridge
    torus(X(0, 0.04, 0.32), 0.375 * s, 0.014 * s, "Leather", scale=(1, 0.87, 1))                  # harness round the belly
    tube([X(-0.33, -0.06, 0.32), X(-0.18, -0.24, 0.40), X(0.05, -0.27, 0.44), X(0.24, -0.20, 0.47), X(0.30, 0.02, 0.50)], 0.02 * s, "Leather")
    for p in (X(0, -0.33, 0.30), X(-0.18, -0.25, 0.40)):
        cube(p, R(0.035, 0.012, 0.03), "Gold", bevel=0.005)
    if bag:
        cube(X(-0.36, 0.06, 0.40), R(0.10, 0.14, 0.12), "Leather", bevel=0.03)
        cube(X(-0.45, 0.06, 0.44), R(0.02, 0.13, 0.07), "Leather", rot=(0, -12, 0), bevel=0.01)
        cube(X(-0.47, 0.06, 0.42), R(0.006, 0.02, 0.025), "Gold", bevel=0, subd=0)
        sphere(X(-0.34, 0.12, 0.56), R(0.05, 0.05, 0.06), "Glass")
        sphere(X(-0.34, 0.12, 0.545), R(0.042, 0.042, 0.035), "Potion")
        cyl(X(-0.34, 0.12, 0.63), 0.02 * s, 0.05 * s, "Glass")
        cyl(X(-0.34, 0.12, 0.665), 0.024 * s, 0.03 * s, "Wood")

def shrew(ox=0.0, oy=0.0, oz=0.0, s=1.0, yaw=0.0):
    """A little grey-brown shrew on all fours: long pointed pink-tipped snout, round pink ears, long curling tail."""
    ca, sa = math.cos(math.radians(yaw)), math.sin(math.radians(yaw))
    def X(x, y, z): return (ox + (x * ca - y * sa) * s, oy + (x * sa + y * ca) * s, oz + z * s)
    R = lambda *v: tuple(a * s for a in v)
    sphere(X(0, 0.05, 0.16), R(0.12, 0.22, 0.11), "Mouse")
    sphere(X(0, -0.05, 0.13), R(0.09, 0.12, 0.07), "Cream")
    sphere(X(0, -0.18, 0.20), R(0.09, 0.10, 0.08), "Mouse")
    limb(X(0, -0.26, 0.20), X(0, -0.38, 0.17), 0.05 * s, 0.015 * s, "Mouse")
    sphere(X(0, -0.385, 0.17), R(0.02, 0.02, 0.02), "Nose")
    for sd in (-1, 1):
        sphere(X(sd * 0.045, -0.24, 0.24), R(0.017, 0.015, 0.017), "Ink", subd=0)
        sphere(X(sd * 0.065, -0.14, 0.29), R(0.05, 0.015, 0.05), "Nose", rot=(0, 0, sd * 20))
        for y in (-0.10, 0.16):
            limb(X(sd * 0.08, y, 0.10), X(sd * 0.09, y - 0.02, 0.01), 0.02 * s, 0.015 * s, "Nose")
        for k in range(3):
            limb(X(sd * 0.03, -0.30, 0.19), X(sd * 0.11, -0.33 + k * 0.03, 0.20 + (k - 1) * 0.02), 0.002 * s, 0.002 * s, "Ink")
    tube([X(0, 0.25, 0.14), X(0.0, 0.40, 0.18), X(-0.05, 0.50, 0.32), X(0.03, 0.48, 0.46), X(0.10, 0.40, 0.47)], 0.018 * s, "Nose")

cc.parts = []; mole()
export_groups({"Mole": cc.parts}, os.path.join(OUT_DIR, "Mole.fbx"), decimate_over=250, ratio=0.4)
render_preview(os.path.join(PREV, "mole.png"), (1.0, -2.2, 1.0), (0, 0, 0.4), size=(600, 600), lens=45)
for o in list(bpy.data.objects): bpy.data.objects.remove(o)
cc.parts = []; shrew(s=1.2)
export_groups({"Shrew": cc.parts}, os.path.join(OUT_DIR, "Shrew.fbx"), decimate_over=250, ratio=0.4)
for o in list(bpy.data.objects): bpy.data.objects.remove(o)
cc.parts = []; mole(); shrew(0.0, 0.0, 0.71, 0.85, yaw=-15)
export_groups({"MoleAndShrew": cc.parts}, os.path.join(OUT_DIR, "MoleAndShrew.fbx"), decimate_over=250, ratio=0.4)
render_preview(os.path.join(PREV, "duo.png"), (1.2, -2.4, 1.4), (0, 0, 0.55), size=(600, 600), lens=45)
print("done")
