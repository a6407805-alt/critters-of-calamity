# The backdrop of the Capybara Trader's visit window: the Trader pulling his loaded sled up a forest path beside a
# stream, arriving to sell his goods, in warm afternoon light. He walks in on the right so the goods on the left stay
# readable. Uses the game's own Trader model (Assets/Resources/Models/CapybaraTrader.fbx).
#   python3 trader_scene.py <out.png> [width height samples]
import bpy, math, sys, os, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
bpy.ops.wm.read_factory_settings(use_empty=True)
import cc_common as cc
from cc_common import *
from mathutils import Vector

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT = sys.argv[1] if len(sys.argv) > 1 else "/tmp/trader_bg.png"
W = int(sys.argv[2]) if len(sys.argv) > 2 else 1600
H = int(sys.argv[3]) if len(sys.argv) > 3 else 1090
SAMPLES = int(sys.argv[4]) if len(sys.argv) > 4 else 96

make_materials({"Earth": "#6B5236", "Path": "#9C8058", "Moss": "#3F6A34", "MossDark": "#2C4A26", "Bark": "#4A3626",
                "Water": "#4E8FA0", "Stone": "#8C8C84", "Reed": "#6F8F3A", "Leaf": "#5E9E4B", "Petal": "#E8C04A"})
MATS["Water"].node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 0.08

# the Trader himself, coloured as in the game
bpy.ops.import_scene.fbx(filepath=os.path.join(ROOT, "Assets", "Resources", "Models", "CapybaraTrader.fbx"))
trader = [o for o in bpy.context.scene.objects if o.type == 'MESH'][0]
cols = {"Body": "#9C6B3B", "Belly": "#B98A5A", "Quilted": "#7D9BC4", "Stitch": "#EEF1F4", "Fleece": "#EADFC6", "Leather": "#5A3A22",
        "Ink": "#2A2320", "Wood": "#8A6440", "Mud": "#7A4E2E", "Rope": "#E5D5B5", "Royal": "#B23A2E", "Blanket": "#5BC0BE",
        "Flame": "#F7C948", "Gold": "#D9A441"}
for m in trader.data.materials:
    key = next((k for k in cols if m.name.startswith(k)), None)
    if key is None: continue
    m.use_nodes = True
    bsdf = m.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = hexc(cols[key]); bsdf.inputs["Roughness"].default_value = 0.6
        if key == "Gold": bsdf.inputs["Metallic"].default_value = 0.8
        if key == "Flame": bsdf.inputs["Emission Color"].default_value = hexc("#FFD070"); bsdf.inputs["Emission Strength"].default_value = 4.0
for p in trader.data.polygons: p.use_smooth = True
S = 1.55
trader.scale = (trader.scale[0] * S, trader.scale[1] * S, trader.scale[2] * S)
trader.rotation_euler[2] = math.radians(-38)          # walking in toward the viewer's left
trader.location = (0.55, 0.2, 0.0)

# ground, the path, the stream
bpy.ops.mesh.primitive_plane_add(size=40, location=(0, 0, 0)); finish(bpy.context.object, "Moss", 0)
bpy.ops.mesh.primitive_plane_add(size=1, location=(1.2, 1.5, 0.004)); p = bpy.context.object
p.scale = (3.2, 9.0, 1); p.rotation_euler[2] = math.radians(-35); finish(p, "Path", 0)
bpy.ops.mesh.primitive_plane_add(size=1, location=(-3.2, 4.0, 0.006)); s = bpy.context.object
s.scale = (2.4, 12.0, 1); s.rotation_euler[2] = math.radians(-28); finish(s, "Water", 0)
random.seed(9)
for i in range(18):   # stones along the bank
    a = random.uniform(-1, 1)
    sphere((-3.2 + 1.3 * math.cos(math.radians(62)) * a + random.choice([-1.25, 1.25]), 4.0 + 6 * a, 0.04),
           (random.uniform(0.12, 0.3), random.uniform(0.1, 0.25), random.uniform(0.06, 0.14)), "Stone", subd=1)
for i in range(26):   # reeds
    x = random.uniform(-5.0, -1.4); y = random.uniform(0.5, 9)
    cyl((x, y, 0.25), 0.015, 0.5, "Reed", rot=(random.uniform(-10, 10), random.uniform(-10, 10), 0), verts=6)
for i in range(14):   # trees
    x = random.choice([random.uniform(-7, -2.5), random.uniform(3.2, 8)]); y = random.uniform(3.5, 11)
    r = random.uniform(0.2, 0.45)
    cyl((x, y, 3.0), r, 6.0, "Bark", verts=14)
    sphere((x + random.uniform(-0.4, 0.4), y, random.uniform(4.0, 5.6)), (random.uniform(1.3, 2.0),) * 3, random.choice(["Moss", "MossDark"]), subd=1)
for i in range(30):   # flowers and ferns
    x = random.uniform(-2.5, 5); y = random.uniform(-1.5, 6)
    if abs((x - 1.2) * math.cos(math.radians(35)) + (y - 1.5) * math.sin(math.radians(35))) < 1.4: continue   # keep the path clear
    sphere((x, y, 0.08), (random.uniform(0.15, 0.35), random.uniform(0.15, 0.3), random.uniform(0.08, 0.18)), random.choice(["MossDark", "Leaf"]), subd=1)
    if random.random() < 0.5: sphere((x, y, 0.2), (0.05, 0.05, 0.03), "Petal", subd=0)
# a little dust behind the sled's runners
for i in range(6):
    sphere((1.5 + 0.25 * i, 1.6 + 0.35 * i, 0.06 + 0.02 * i), (0.12 + 0.03 * i,) * 3, "Path", subd=1)

bpy.ops.object.camera_add(location=(-1.6, -5.6, 1.7))
cam = bpy.context.object; bpy.context.scene.camera = cam
cam.rotation_euler = (Vector((-1.0, 0.8, 0.85)) - cam.location).to_track_quat('-Z', 'Y').to_euler()
cam.data.lens = 34
bpy.ops.object.light_add(type='SUN', location=(4, -3, 6)); sun = bpy.context.object
sun.data.energy = 3.2; sun.data.color = (1.0, 0.86, 0.66); sun.rotation_euler = (math.radians(55), 0, math.radians(40))
sun.data.angle = math.radians(3)
world = bpy.data.worlds.new("W"); bpy.context.scene.world = world; world.use_nodes = True
world.node_tree.nodes["Background"].inputs["Color"].default_value = hexc("#A9C4D8")
world.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.7
sc = bpy.context.scene
sc.render.engine = 'CYCLES'; sc.cycles.samples = SAMPLES; sc.cycles.device = 'CPU'
try: sc.cycles.use_denoising = True
except Exception: pass
names = [i.identifier for i in sc.view_settings.bl_rna.properties['view_transform'].enum_items]
sc.view_settings.view_transform = 'AgX' if 'AgX' in names else 'Filmic'
sc.render.resolution_x, sc.render.resolution_y = W, H
sc.render.resolution_percentage = 100
sc.render.filepath = OUT
bpy.ops.render.render(write_still=True)
print("wrote", OUT)
