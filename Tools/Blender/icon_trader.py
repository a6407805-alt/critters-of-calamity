# Renders the desktop / launcher icon: a close, three-quarter portrait of the Capybara Trader (Blender 5.x, headless).
#   python3 icon_trader.py <CapybaraTrader.fbx> <out.png>
import bpy, sys, math
from mathutils import Vector
src, out = sys.argv[1], sys.argv[2]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src)
cols = {"Body": "#9C6B3B", "Belly": "#B98A5A", "Blanket": "#5BC0BE", "Ink": "#2A2320", "Wood": "#8A6440",
        "Rope": "#E5D5B5", "Gold": "#F2B83B", "Quilted": "#7D9BC4", "Stitch": "#EEF1F4", "Fleece": "#EADFC6",
        "Leather": "#5A3A22", "Flame": "#F7C948"}
def lin(h):
    h = h.lstrip('#'); c = [int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return tuple((v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4) for v in c) + (1,)
for m in bpy.data.materials:
    key = next((k for k in cols if m.name.startswith(k)), None)
    m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    if b and key:
        b.inputs["Base Color"].default_value = lin(cols[key])
        b.inputs["Roughness"].default_value = 0.35 if key == "Gold" else 0.55
        if key == "Gold": b.inputs["Metallic"].default_value = 0.8
        if key == "Flame": b.inputs["Emission Color"].default_value = lin(cols[key]); b.inputs["Emission Strength"].default_value = 3.0
meshes = [o for o in bpy.context.scene.objects if o.type == 'MESH']
bpy.context.view_layer.update()
pts = [o.matrix_world @ Vector(c) for o in meshes for c in o.bound_box]
mn = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
mx = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
# the FBX comes in Y-up converted: find the face (front is the most negative Y in Blender space after import)
centre = (mn + mx) / 2
H = mx.z - mn.z
look = Vector((centre.x + 0.06, mn.y + (mx.y - mn.y) * 0.28, mn.z + H * 0.62))
cam_dir = Vector((0.55, -1.0, 0.30)).normalized()
bpy.ops.object.camera_add(location=look + cam_dir * 1.75)
cam = bpy.context.object; bpy.context.scene.camera = cam
cam.rotation_euler = (look - cam.location).to_track_quat('-Z', 'Y').to_euler()
cam.data.lens = 50
bpy.ops.object.light_add(type='AREA', location=look + Vector((1.2, -1.6, 1.8))); k = bpy.context.object
k.data.energy = 260; k.data.size = 2.0; k.rotation_euler = (look - k.location).to_track_quat('-Z', 'Y').to_euler()
bpy.ops.object.light_add(type='AREA', location=look + Vector((-1.8, -0.6, 0.8))); f = bpy.context.object
f.data.energy = 90; f.data.size = 2.5; f.data.color = (0.8, 0.9, 1.0); f.rotation_euler = (look - f.location).to_track_quat('-Z', 'Y').to_euler()
bpy.ops.object.light_add(type='AREA', location=look + Vector((-0.5, 1.8, 1.5))); r = bpy.context.object
r.data.energy = 140; r.data.size = 1.5; r.rotation_euler = (look - r.location).to_track_quat('-Z', 'Y').to_euler()
w = bpy.data.worlds.new("W"); bpy.context.scene.world = w; w.use_nodes = True
w.node_tree.nodes["Background"].inputs["Color"].default_value = (0.5, 0.55, 0.6, 1); w.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.5
sc = bpy.context.scene
sc.render.engine = 'CYCLES'; sc.cycles.samples = 64; sc.cycles.use_denoising = True; sc.cycles.device = 'CPU'
sc.render.film_transparent = True
sc.render.resolution_x = sc.render.resolution_y = 768
sc.render.filepath = out
bpy.ops.render.render(write_still=True)
print("done", mn, mx)
