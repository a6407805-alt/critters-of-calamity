# NOTE: the unit models here were superseded by ref_units.py (run it after this script).
# Scripted Cockatrice miniatures (Blender 5.x, headless bpy): the Cockatrice (a rooster with a serpent's tail and
# leathery wings) and its Egg building (a speckled egg in a twig nest).
#   python3 cockatrice.py <models dir> <preview.png>
import bpy, math, sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
bpy.ops.wm.read_factory_settings(use_empty=True)
import cc_common as cc
from cc_common import *

OUT_DIR = sys.argv[1] if len(sys.argv) > 1 else "/tmp"
OUT_PNG = sys.argv[2] if len(sys.argv) > 2 else "/tmp/cockatrice.png"

make_materials({
    "Body":    "#1E7A57",  # Cockatrice primary: emerald feathers
    "Blanket": "#E9C46A",  # secondary: gold breast feathers
    "Cloth":   "#124C36",  # darker scales on the serpent tail and wing membranes (game: primary toward ink)
    "Royal":   "#C1272D",  # comb and wattles
    "Carrot":  "#E8A33E",  # beak and legs
    "Ink":     "#2A2320",
    "Bone":    "#F1E9D2",  # eye whites, the Egg
    "Wood":    "#8A6440",  # the nest
    "Leaf":    "#5E9E4B",
})

# ======================= the Cockatrice (front faces -Y, ~1.3 tall) =======================
cc.parts = []
# legs: scaly yellow shanks and spread clawed toes
for s in (-1, 1):
    limb((s * 0.12, 0.02, 0.42), (s * 0.13, -0.02, 0.06), 0.035, 0.03, "Carrot")
    sphere((s * 0.12, 0.03, 0.46), (0.09, 0.09, 0.10), "Body")                                   # feathered thighs
    for a in (-30, 0, 30):
        r = math.radians(a)
        limb((s * 0.13, -0.02, 0.04), (s * 0.13 + math.sin(r) * 0.12, -0.02 - math.cos(r) * 0.12, 0.02), 0.018, 0.012, "Carrot")
        cone((s * 0.13 + math.sin(r) * 0.13, -0.02 - math.cos(r) * 0.13, 0.02), 0.012, 0.04, "Ink", rot=(90, 0, -a))
    limb((s * 0.13, 0.0, 0.04), (s * 0.13, 0.10, 0.03), 0.015, 0.012, "Carrot")                    # back toe
# plump body tipped forward, gold breast
sphere((0, 0.06, 0.66), (0.26, 0.32, 0.26), "Body", rot=(-20, 0, 0))
sphere((0, -0.14, 0.66), (0.19, 0.14, 0.20), "Blanket", rot=(-20, 0, 0))
# neck and head
limb((0, -0.12, 0.80), (0, -0.20, 1.05), 0.11, 0.08, "Body")
sphere((0, -0.22, 1.10), (0.11, 0.12, 0.11), "Body")
cone((0, -0.36, 1.09), 0.045, 0.12, "Carrot", rot=(-95, 0, 0))                                      # beak
cone((0, -0.33, 1.06), 0.03, 0.07, "Carrot", rot=(-80, 0, 0))
for i, (y, z, r) in enumerate([(-0.27, 1.20, 0.04), (-0.21, 1.23, 0.05), (-0.14, 1.21, 0.045), (-0.08, 1.17, 0.035)]):
    sphere((0, y, z), (0.022, r, r), "Royal")                                                     # comb
sphere((0, -0.31, 1.02), (0.02, 0.03, 0.05), "Royal")                                              # wattle
for s in (-1, 1):
    sphere((s * 0.075, -0.28, 1.13), (0.03, 0.02, 0.03), "Bone", subd=0)
    sphere((s * 0.085, -0.29, 1.13), (0.016, 0.012, 0.018), "Ink", subd=0)                          # a fierce eye
    cube((s * 0.075, -0.29, 1.165), (0.035, 0.01, 0.008), "Ink", rot=(0, s * 20, 0), bevel=0, subd=0)
# leathery wings, half spread: a bony arm with three finger struts and a membrane between them
for s in (-1, 1):
    sh = (s * 0.22, 0.02, 0.82)
    el = (s * 0.48, 0.10, 0.98)
    limb(sh, el, 0.035, 0.03, "Body")
    tips = [(s * 0.78, 0.18, 1.02), (s * 0.74, 0.28, 0.78), (s * 0.58, 0.30, 0.58)]
    for tp in tips:
        limb(el, tp, 0.018, 0.010, "Cloth")
        cone(tp, 0.014, 0.05, "Ink", rot=(0, s * 90, 0))
    for a, b in ((tips[0], tips[1]), (tips[1], tips[2])):
        # membrane: a thin triangle fan between the strut tips and the elbow
        mesh = bpy.data.meshes.new("wing")
        mesh.from_pydata([el, a, b, sh], [], [(0, 1, 2), (0, 2, 3)])
        o = bpy.data.objects.new("wing", mesh); bpy.context.scene.collection.objects.link(o)
        sol = o.modifiers.new("S", 'SOLIDIFY'); sol.thickness = 0.015
        finish(o, "Cloth", subd=0)
# the serpent tail: thick from the rump, coiling behind and lifting to an arrowhead tip
tail = []
for i in range(26):
    t = i / 25
    tail.append((0.18 * math.sin(t * 5.0), 0.30 + 0.55 * t, 0.62 - 0.45 * t + 0.35 * t * t + 0.05 * math.sin(t * 9)))
for i in range(len(tail) - 1):
    r = 0.09 * (1 - 0.75 * i / 25)
    limb(tail[i], tail[i + 1], r, r * 0.95, "Cloth" if i % 3 == 0 else "Body")
cone((tail[-1][0], tail[-1][1] + 0.05, tail[-1][2] + 0.02), 0.05, 0.12, "Royal", rot=(-70, 0, 0))
for i in range(2, 20, 3):   # a crest of spikes down the tail
    cone((tail[i][0], tail[i][1], tail[i][2] + 0.07 * (1 - i / 25)), 0.025, 0.07, "Royal")
# a fan of tail feathers at the rump, before the serpent takes over
for a in (-40, -15, 15, 40):
    cone((math.sin(math.radians(a)) * 0.10, 0.28, 0.82), 0.05, 0.22, "Blanket", rot=(-30, math.radians(a) * 30, a))
obj = export_groups({"Cockatrice": cc.parts}, os.path.join(OUT_DIR, "Cockatrice.fbx"), decimate_over=200, ratio=0.35)[0]
obj.location.x = -0.8
cc.parts = []

# ======================= the Egg: a speckled egg in a twig nest =======================
nest = []
for i in range(22):
    a = i / 22 * math.tau
    r = 0.30 + 0.03 * math.sin(i * 3)
    cyl((r * math.cos(a), r * math.sin(a), 0.08 + 0.03 * math.sin(i * 1.7)), 0.03, 0.26, "Wood", rot=(80 + 15 * math.sin(i), 0, math.degrees(a) + 90))
torus((0, 0, 0.08), 0.27, 0.07, "Wood")
sphere((0, 0, 0.34), (0.20, 0.20, 0.27), "Bone")
for i in range(14):
    a = i * 2.4; z = 0.18 + (i % 5) * 0.07
    r = 0.20 * math.sqrt(max(0.05, 1 - ((z - 0.34) / 0.27) ** 2))
    sphere((r * 0.93 * math.cos(a), r * 0.93 * math.sin(a), z), (0.035, 0.035, 0.03), "Body", subd=0)
for a in (0.5, 2.4, 4.3):
    cone((0.33 * math.cos(a), 0.33 * math.sin(a), 0.14), 0.03, 0.10, "Leaf", rot=(60, 0, math.degrees(a)))
objs = export_groups({"CockatriceEgg": cc.parts}, os.path.join(OUT_DIR, "CockatriceEgg.fbx"), decimate_over=100, ratio=0.3)
for o in objs: o.location.x = 0.9
render_preview(OUT_PNG, (0.2, -4.2, 1.6), (0.1, 0.0, 0.6), size=(1000, 600), lens=38)
print("done")
