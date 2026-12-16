# The backdrop of the Shrew's Ledger window: the Shrew behind the counter of his Black Market stall at night,
# lit by lanterns, with his wares laid out. The stall sits on the right so the deal boxes on the left stay readable.
#   python3 ledger_scene.py <out.png> [width height samples]
import bpy, math, sys, os, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
bpy.ops.wm.read_factory_settings(use_empty=True)
import cc_common as cc
from cc_common import *
from mathutils import Vector

OUT = sys.argv[1] if len(sys.argv) > 1 else "/tmp/ledger_bg.png"
W = int(sys.argv[2]) if len(sys.argv) > 2 else 1600
H = int(sys.argv[3]) if len(sys.argv) > 3 else 1090
SAMPLES = int(sys.argv[4]) if len(sys.argv) > 4 else 96

# the unit helpers and the Shrew from negotiators_units.py (everything before the Snatchlings), with the faction's black
src = open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "negotiators_units.py")).read()
src = src.split("# ======================= Snatchlings")[0]
src = src.split("bpy.ops.wm.read_factory_settings(use_empty=True)")[1]
src = src.replace('"#2E3570"', '"#1B1B1F"')
exec(src)
for name, hx in {"Earth": "#4A3626", "Canvas": "#D9B26A", "Glass": "#6FA6A0", "Dark": "#141416", "Bark": "#2E2219",
                 "Moss": "#2F4A2A", "Plank": "#6E4E33"}.items():
    m = bpy.data.materials.new(name); m.use_nodes = True
    m.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = hexc(hx)
    m.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 0.7
    MATS[name] = m
MATS["Gold"].node_tree.nodes["Principled BSDF"].inputs["Metallic"].default_value = 0.85
MATS["Glass"].node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 0.15
em = MATS["Ember"].node_tree.nodes["Principled BSDF"]
em.inputs["Emission Color"].default_value = hexc("#FFB347"); em.inputs["Emission Strength"].default_value = 6.0

S = 2.3   # the stall is a board piece; scaled up so the Shrew stands behind its counter
def P(x, y, z): return (x * S, y * S, z * S)

# ground and the dark forest behind
bpy.ops.mesh.primitive_plane_add(size=40, location=(0, 0, 0)); finish(bpy.context.object, "Earth", 0)
random.seed(4)
for i in range(16):
    x = random.uniform(-6.5, 5.5); y = random.uniform(2.4, 7.5); r = random.uniform(0.18, 0.42)
    cyl((x, y, 3.0), r, 6.0, "Bark", verts=14)
    sphere((x + random.uniform(-0.4, 0.4), y, random.uniform(3.6, 5.2)), (random.uniform(1.0, 1.8),) * 3, "Moss", subd=1)
for i in range(10):   # ferns and stones at the edges
    x = random.uniform(-5, 4); y = random.uniform(1.2, 3.5)
    sphere((x, y, 0.1), (random.uniform(0.2, 0.45), random.uniform(0.2, 0.4), random.uniform(0.12, 0.25)), "Moss" if i % 2 else "Velvet", subd=1)

# the Black Market stall (as on the board, bigger): posts, a striped black-and-brass canopy, a counter, a burrow, wares
cyl(P(0, 0, 0.03), 0.48 * S, 0.06 * S, "Earth", verts=32)
cyl(P(0.24, 0.26, 0.065), 0.11 * S, 0.02 * S, "Ink", verts=20)
torus(P(0.24, 0.26, 0.07), 0.11 * S, 0.022 * S, "Earth")
for (x, y) in [(-0.30, -0.22), (0.30, -0.22), (-0.30, 0.26), (0.30, 0.26)]:
    cyl(P(x, y, 0.33), 0.02 * S, 0.66 * S, "Wood")
for i in range(7):
    cube(P(-0.32 + 0.1067 * i, 0.02, 0.68), (0.054 * S, 0.30 * S, 0.012 * S), "Body" if i % 2 == 0 else "Blanket", bevel=0.01)
for i in range(7):   # the scalloped valance hanging off the front of the canopy
    sphere(P(-0.32 + 0.1067 * i, -0.285, 0.645), (0.05 * S, 0.012 * S, 0.04 * S), "Body" if i % 2 == 0 else "Blanket", subd=1)
# the counter in front of the Shrew
cube(P(0, -0.20, 0.12), (0.30 * S, 0.06 * S, 0.12 * S), "Plank", bevel=0.02)
cube(P(0, -0.20, 0.245), (0.33 * S, 0.08 * S, 0.012 * S), "Wood", bevel=0.01)
for k in range(4):
    cube(P(-0.27 + k * 0.18, -0.262, 0.12), (0.006 * S, 0.004 * S, 0.11 * S), "Wood", bevel=0.0, subd=0)
# wares on the counter: jars, a pile of coins, a little chest, a stolen relic (a goblet)
for k, (x, c) in enumerate([(-0.24, "Glass"), (-0.17, "Glass")]):
    cyl(P(x, -0.20, 0.30), 0.028 * S, 0.09 * S, c, verts=16)
    cyl(P(x, -0.20, 0.35), 0.03 * S, 0.015 * S, "Wood", verts=16)
for k in range(7):
    cyl(P(0.16 + 0.012 * (k % 3), -0.20 + 0.01 * (k % 2), 0.255 + 0.008 * k), 0.022 * S, 0.006 * S, "Gold", verts=16)
cube(P(0.25, -0.19, 0.29), (0.045 * S, 0.03 * S, 0.035 * S), "Leather", bevel=0.005)
cube(P(0.25, -0.19, 0.325), (0.046 * S, 0.031 * S, 0.006 * S), "Gold", bevel=0.002, subd=0)
cyl(P(-0.06, -0.21, 0.27), 0.02 * S, 0.04 * S, "Gold", verts=16)
cyl(P(-0.06, -0.21, 0.31), 0.006 * S, 0.05 * S, "Gold", verts=10)
sphere(P(-0.06, -0.21, 0.35), (0.03 * S, 0.03 * S, 0.022 * S), "Gold", subd=1)
# crates and sacks around the stall
cube(P(-0.42, -0.10, 0.08), (0.09 * S, 0.08 * S, 0.08 * S), "Wood", bevel=0.01)
cube(P(-0.40, -0.08, 0.22), (0.06 * S, 0.05 * S, 0.06 * S), "Plank", bevel=0.01)
sphere(P(0.42, -0.12, 0.08), (0.08 * S, 0.08 * S, 0.09 * S), "Rope" if "Rope" in MATS else "Cream")
# lanterns hanging from the front posts
for x in (-0.30, 0.30):
    limb(P(x, -0.25, 0.62), P(x, -0.25, 0.52), 0.004 * S, 0.004 * S, "Iron")
    sphere(P(x, -0.25, 0.49), (0.03 * S, 0.03 * S, 0.04 * S), "Ember", subd=1)
    bpy.ops.object.light_add(type='POINT', location=P(x, -0.30, 0.47))
    L = bpy.context.object; L.data.energy = 140; L.data.color = (1.0, 0.70, 0.38); L.data.shadow_soft_size = 0.1
# a crooked sign
cube(P(0, -0.31, 0.74), (0.15 * S, 0.01 * S, 0.05 * S), "Wood", rot=(0, 4, 0), bevel=0.005)
sphere(P(0, -0.322, 0.74), (0.03 * S, 0.005 * S, 0.03 * S), "Gold", subd=0)

# the Shrew behind the counter, ledger and quill in hand
shrew(Fig(0.0, 0.05 * S, 0.0, 1.55))

# camera: the stall on the right third, the left in shadow for the deal boxes
cx = 0.0
bpy.ops.object.camera_add(location=(-1.05, -4.5, 1.45))
cam = bpy.context.object; bpy.context.scene.camera = cam
cam.rotation_euler = (Vector((-0.95, 0.4, 0.84)) - cam.location).to_track_quat('-Z', 'Y').to_euler()
cam.data.lens = 33
bpy.ops.object.light_add(type='SUN', location=(3, -2, 6)); sun = bpy.context.object
sun.data.energy = 0.55; sun.data.color = (0.55, 0.62, 0.95); sun.rotation_euler = (math.radians(55), 0, math.radians(-30))
bpy.ops.object.light_add(type='AREA', location=(1.6, -3.0, 2.6)); fill = bpy.context.object
fill.data.energy = 70; fill.data.size = 2.5; fill.data.color = (1.0, 0.85, 0.7)
fill.rotation_euler = (Vector((0, 0, 0.8)) - fill.location).to_track_quat('-Z', 'Y').to_euler()
world = bpy.data.worlds.new("W"); bpy.context.scene.world = world; world.use_nodes = True
world.node_tree.nodes["Background"].inputs["Color"].default_value = hexc("#141826")
world.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.5
sc = bpy.context.scene
sc.render.engine = 'CYCLES'; sc.cycles.samples = SAMPLES; sc.cycles.device = 'CPU'
try: sc.cycles.use_denoising = True
except Exception: pass
sc.view_settings.view_transform = 'AgX' if 'AgX' in [i.identifier for i in sc.view_settings.bl_rna.properties['view_transform'].enum_items] else 'Filmic'
sc.render.resolution_x, sc.render.resolution_y = W, H
sc.render.resolution_percentage = 100
sc.render.filepath = OUT
bpy.ops.render.render(write_still=True)
print("wrote", OUT)
