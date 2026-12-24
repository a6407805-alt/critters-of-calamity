# The overgrown-ruin jungle for Critters of Calamity (Blender 5.x, headless bpy): the props that stand on the tiles
# (jungle trees, palms, ferns, broken columns, tumbled blocks, lilies and reeds), the faction tile dressings (a fire,
# a heap of fallen leaves, a miasma bog, ice shards, a supply camp), the Shiny Token's heap and gem, and the bigger
# pieces of the ruined jungle round the table (giant trees, arches, boulders). Each fits a ~1.0 footprint, front -Y.
# Material names are colour roles the game fills in (CritterModels.SculptedModel).
#   python3 environment.py <outdir> <preview.png>
import bpy, math, sys, os, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
bpy.ops.wm.read_factory_settings(use_empty=True)
import cc_common as cc
from cc_common import *
from mathutils import Vector, Matrix

OUT_DIR = sys.argv[1] if len(sys.argv) > 1 else "/tmp/envout"
OUT_PNG = sys.argv[2] if len(sys.argv) > 2 else "/tmp/environment.png"
os.makedirs(OUT_DIR, exist_ok=True)
R = random.Random(11)

make_materials({
    "Bark": "#5C3F2A", "Jungle": "#2E6B33", "Fern": "#4F8C38", "Moss": "#5F8A3C", "Vine": "#3F6E2A",
    "Bloom": "#E8576A", "Gold": "#F2B83B", "Stone": "#A9A493", "Slate": "#6F7067", "Lichen": "#A7B26E",
    "Leaf": "#4F8F4A", "Grass": "#7FA84E", "Brown": "#6B4A33", "Char": "#2B2622", "Flame": "#FFD24A",
    "Ember": "#F07A2A", "Rust": "#B5542A", "Amber": "#D99A35", "Mist": "#7FA05E", "Bone": "#EDE6D0",
    "Ink": "#2A2320", "Ice": "#BFE3F2", "Snow": "#F5F8FA", "Wood": "#8A6440", "Leather": "#5A4130",
    "Rope": "#E5D5B5", "Body": "#C86428", "Water": "#4F8FA6",
})

OUT = {}
def done(name):
    ms = export_groups({name: cc.parts}, os.path.join(OUT_DIR, name + ".fbx"), decimate_over=400, ratio=0.45)
    for m in ms: m.location.x = 60 + len(OUT) * 5
    OUT[name] = ms
    cc.parts = []

def ico(loc, r, mat, sc=(1, 1, 1), subd=1, rot=(0, 0, 0)):
    """a faceted blob (low-poly icosphere): canopies, rocks, moss"""
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=subd + 1, radius=r, location=loc, rotation=[math.radians(a) for a in rot])
    o = bpy.context.object; o.scale = sc
    # jitter the verts a little so no two blobs look alike
    for v in o.data.vertices: v.co += Vector((R.uniform(-1, 1), R.uniform(-1, 1), R.uniform(-1, 1))) * r * 0.10
    return finish(o, mat, 0, smooth=False)

def leaf(base, length, width, yaw, pitch, mat, droop=0.25):
    """a long frond: a flattened, bent blob pointing out from base"""
    bpy.ops.mesh.primitive_uv_sphere_add(segments=10, ring_count=6, location=(0, 0, 0))
    o = bpy.context.object
    for v in o.data.vertices:
        x = v.co.x
        v.co = Vector((v.co.x * length / 2 + length / 2, v.co.y * width / 2, v.co.z * width * 0.12))
        t = v.co.x / length
        v.co.z -= droop * length * t * t   # droops toward the tip
    o.rotation_euler = (0, math.radians(-pitch), math.radians(yaw))
    o.location = base
    return finish(o, mat, 0)

def vine(points, mat="Vine", r=0.012):
    return tube(points, r, mat)

# ======================= JungleTree: buttress roots, a leaning trunk, a clumped canopy with vines =======================
def jungle_tree(h=1.0, wide=1.0, seed=0, blooms=True):
    rr = random.Random(seed)
    top = Vector((rr.uniform(-0.05, 0.05), rr.uniform(-0.05, 0.05), 0.78 * h))
    limb((0, 0, 0), top, 0.10 * wide, 0.06 * wide, "Bark")
    for k in range(5):
        a = k * 2 * math.pi / 5 + rr.uniform(-0.3, 0.3)
        limb((math.cos(a) * 0.24 * wide, math.sin(a) * 0.24 * wide, 0.0), (math.cos(a) * 0.05, math.sin(a) * 0.05, 0.30 * h), 0.05 * wide, 0.03 * wide, "Bark")
    for k in range(2):   # two boughs
        a = rr.uniform(0, 2 * math.pi)
        limb(top * 0.85, top + Vector((math.cos(a) * 0.30, math.sin(a) * 0.30, 0.10)) * wide, 0.04, 0.02, "Bark")
    blobs = []
    for k in range(7):
        a = k * 2 * math.pi / 7 + rr.uniform(-0.4, 0.4)
        d = rr.uniform(0.12, 0.32) * wide
        c = top + Vector((math.cos(a) * d, math.sin(a) * d, rr.uniform(0.05, 0.25) * h))
        blobs.append(c)
        ico(c, rr.uniform(0.20, 0.30) * wide, "Jungle" if k % 2 else "Fern", sc=(1, 1, 0.72))
    ico(top + Vector((0, 0, 0.30 * h)), 0.26 * wide, "Fern", sc=(1, 1, 0.75))
    for k in range(4):   # hanging vines
        c = blobs[k * 2 % len(blobs)]
        pts = [(c.x, c.y, c.z - 0.12)]
        for s in range(1, 5): pts.append((c.x + rr.uniform(-0.02, 0.02), c.y + rr.uniform(-0.02, 0.02), c.z - 0.12 - s * 0.09 * h))
        vine(pts)
    if blooms:
        for k in range(3):
            c = blobs[rr.randrange(len(blobs))]
            ico(c + Vector((rr.uniform(-0.15, 0.15), -0.22 * wide, rr.uniform(-0.05, 0.1))), 0.035, "Bloom", subd=0)

jungle_tree(seed=1); done("EnvJungleTree")
jungle_tree(h=1.15, wide=0.85, seed=7, blooms=False); done("EnvJungleTree2")

# ======================= Palm: a curved ringed trunk and drooping fronds =======================
pts = [Vector((0, 0, 0))]
for s in range(1, 7): pts.append(Vector((0.03 * s * s / 6, 0.0, s * 0.15)))
for a, b in zip(pts, pts[1:]):
    limb(a, b, 0.065, 0.055, "Bark")
    torus(b, 0.058, 0.012, "Brown")
crown = pts[-1]
for k in range(8):
    leaf(crown, 0.50, 0.16, k * 45 + R.uniform(-10, 10), 20 + R.uniform(-8, 8), "Fern" if k % 2 else "Jungle", droop=0.6)
for k in range(3):
    a = k * 2.1
    sphere(crown + Vector((math.cos(a) * 0.05, math.sin(a) * 0.05, -0.05)), (0.04, 0.04, 0.045), "Brown", subd=0)
done("EnvPalm")

# ======================= Fern clump =======================
for k in range(9):
    leaf((0, 0, 0.02), 0.34 + R.uniform(-0.05, 0.05), 0.10, k * 40 + R.uniform(-12, 12), 40 + R.uniform(-10, 10), "Fern" if k % 3 else "Jungle", droop=0.5)
ico((0, 0, 0.02), 0.06, "Moss", sc=(1, 1, 0.5))
done("EnvFern")

# ======================= Broken column: fluted shaft snapped off, its top on the ground, moss and vines =======================
cyl((0, 0, 0.05), 0.20, 0.10, "Stone", verts=8)
bpy.ops.mesh.primitive_cylinder_add(vertices=14, radius=0.14, depth=0.62, location=(0, 0, 0.41))
col = bpy.context.object
for v in col.data.vertices:   # a jagged snapped top
    if v.co.z > 0.2: v.co.z += R.uniform(-0.09, 0.03) + (0.05 if v.co.x > 0 else -0.04)
finish(col, "Stone", 0, smooth=False)
for k in range(7):   # flutes
    a = k * 2 * math.pi / 7
    cube((math.cos(a) * 0.14, math.sin(a) * 0.14, 0.38), (0.012, 0.012, 0.26), "Slate", rot=(0, 0, math.degrees(a)), bevel=0, subd=0)
ico((0.0, 0.0, 0.70), 0.12, "Moss", sc=(1.1, 1.1, 0.4))
cyl((0.34, -0.18, 0.08), 0.13, 0.30, "Stone", rot=(90, 0, 35), verts=14)      # the fallen drum
ico((0.34, -0.18, 0.16), 0.08, "Moss", sc=(1.4, 0.8, 0.4))
for k in range(2):
    pts = []
    for s in range(9):
        a = s * 0.9 + k * 3.1
        pts.append((math.cos(a) * 0.155, math.sin(a) * 0.155, 0.08 + s * 0.07))
    vine(pts)
for k in range(6): ico((math.cos(k) * 0.15, math.sin(k) * 0.15, 0.2 + k * 0.07), 0.025, "Lichen", subd=0, sc=(1, 1, 0.5))
done("EnvColumn")

# ======================= Tumbled block: a carved lintel stone with a glyph, moss and a sprout =======================
cube((0, 0, 0.13), (0.30, 0.16, 0.13), "Stone", rot=(0, 6, 18), bevel=0.02, subd=0)
cube((0.02, -0.165, 0.14), (0.16, 0.008, 0.05), "Slate", rot=(0, 6, 18), bevel=0, subd=0)
cube((0.02, -0.168, 0.14), (0.02, 0.008, 0.08), "Slate", rot=(0, 6, 18), bevel=0, subd=0)
ico((-0.08, 0.02, 0.27), 0.14, "Moss", sc=(1.3, 1.0, 0.35))
cube((0.30, 0.18, 0.06), (0.10, 0.08, 0.06), "Stone", rot=(0, 0, 40), bevel=0.015, subd=0)
for k in range(5): leaf((-0.26, -0.10, 0.02), 0.18, 0.06, k * 72, 50, "Fern", droop=0.4)
done("EnvBlock")

# ======================= Lily pads with a flower, and reeds =======================
def lily(x, y, r, flower):
    bpy.ops.mesh.primitive_cylinder_add(vertices=20, radius=r, depth=0.012, location=(x, y, 0.008))
    o = bpy.context.object
    for v in o.data.vertices:   # the notch
        ang = math.atan2(v.co.y, v.co.x)
        if abs(ang - 0.4) < 0.25 and Vector((v.co.x, v.co.y, 0)).length > 0.01: v.co.x *= 0.15; v.co.y *= 0.15
    finish(o, "Leaf", 0, smooth=False)
    if flower:
        for k in range(7):
            a = k * 2 * math.pi / 7
            sphere((x + math.cos(a) * 0.035, y + math.sin(a) * 0.035, 0.04), (0.035, 0.016, 0.014), "Bloom", subd=0, rot=(0, -35, math.degrees(a)))
        sphere((x, y, 0.045), (0.022, 0.022, 0.018), "Gold", subd=0)
lily(0, 0, 0.22, True); lily(0.28, 0.16, 0.13, False); lily(-0.22, 0.20, 0.10, False)
done("EnvLily")
for k in range(7):
    a = k * 0.9; d = 0.06 + (k % 3) * 0.04
    base = Vector((math.cos(a) * d, math.sin(a) * d, 0))
    tip = base + Vector((R.uniform(-0.06, 0.06), R.uniform(-0.06, 0.06), 0.45 + R.uniform(-0.1, 0.12)))
    limb(base, tip, 0.012, 0.006, "Grass")
    if k % 2 == 0: cyl(tip * 0.82 + base * 0.18, 0.022, 0.10, "Brown", verts=8)
for k in range(4): leaf((0, 0, 0.0), 0.28, 0.05, k * 90 + 20, 65, "Grass", droop=0.2)
done("EnvReeds")

# ======================= Faction tile dressings =======================
# a fire: crossed charred logs, licking flames and embers
for k in range(4):
    a = k * math.pi / 4
    limb((math.cos(a) * 0.26, math.sin(a) * 0.26, 0.04), (-math.cos(a) * 0.26, -math.sin(a) * 0.26, 0.10), 0.05, 0.045, "Char")
for k, (h, r, m) in enumerate(((0.36, 0.17, "Ember"), (0.48, 0.11, "Flame"), (0.26, 0.10, "Ember"), (0.30, 0.08, "Flame"))):
    a = k * 1.7
    bpy.ops.mesh.primitive_cone_add(vertices=7, radius1=r, radius2=0.0, depth=h, location=(math.cos(a) * 0.06 * k, math.sin(a) * 0.06 * k, 0.08 + h / 2))
    o = bpy.context.object
    for v in o.data.vertices: v.co.x += math.sin(v.co.z * 18 + k) * 0.02
    finish(o, m, 0, smooth=False)
for k in range(8): ico((R.uniform(-0.3, 0.3), R.uniform(-0.3, 0.3), 0.02), 0.025, "Ember", subd=0)
done("EnvFire")
# a heap of fallen leaves
for k in range(22):
    a = R.uniform(0, 2 * math.pi); d = R.uniform(0, 0.3)
    leaf((math.cos(a) * d, math.sin(a) * d, 0.01 + (0.3 - d) * 0.25), 0.14, 0.09, R.uniform(0, 360), R.uniform(-15, 15), ("Rust", "Amber", "Brown")[k % 3], droop=0.05)
done("EnvLeaves")
# a miasma bog: a murky pool, bubbles, a skull and ribs
sphere((0, 0, 0.0), (0.36, 0.32, 0.04), "Mist", subd=1)
for x, y, r in ((-0.12, 0.08, 0.06), (0.14, -0.06, 0.05), (0.04, 0.16, 0.04), (0.20, 0.12, 0.03)): sphere((x, y, 0.03), (r, r, r * 0.9), "Mist", subd=0)
sphere((-0.10, -0.12, 0.08), (0.07, 0.065, 0.06), "Bone", subd=1)
for sx in (-1, 1): sphere((-0.10 + sx * 0.025, -0.175, 0.09), (0.016, 0.01, 0.016), "Ink", subd=0)
for k in range(4): limb((0.12 + k * 0.035, -0.18, 0.02), (0.12 + k * 0.035, -0.10, 0.12), 0.008, 0.008, "Bone")
done("EnvMiasma")
# ice shards and a drift of snow
for k in range(6):
    a = k * 2 * math.pi / 6 + R.uniform(-0.3, 0.3); d = 0.08 + (k % 2) * 0.14
    h = 0.22 + R.uniform(0, 0.22)
    bpy.ops.mesh.primitive_cone_add(vertices=5, radius1=0.06 + R.uniform(0, 0.03), radius2=0.0, depth=h, location=(math.cos(a) * d, math.sin(a) * d, h / 2 - 0.02),
                                    rotation=(math.radians(R.uniform(-15, 15)), math.radians(R.uniform(-15, 15)), 0))
    finish(bpy.context.object, "Ice", 0, smooth=False)
sphere((-0.05, 0.02, 0.0), (0.34, 0.26, 0.05), "Snow", subd=1)
done("EnvIce")
# a supply camp: crates, a sack, a pennant in the owner's colour
cube((-0.12, 0.05, 0.13), (0.15, 0.14, 0.13), "Wood", rot=(0, 0, 15), bevel=0.015, subd=0)
cube((-0.12, 0.05, 0.13), (0.155, 0.03, 0.135), "Leather", rot=(0, 0, 15), bevel=0, subd=0)
cube((0.16, 0.08, 0.09), (0.10, 0.10, 0.09), "Wood", rot=(0, 0, -20), bevel=0.012, subd=0)
cube((0.02, 0.07, 0.31), (0.09, 0.08, 0.06), "Wood", rot=(0, 0, 30), bevel=0.01, subd=0)
sphere((0.08, -0.18, 0.09), (0.11, 0.10, 0.10), "Rope", subd=1)
limb((-0.30, -0.05, 0.0), (-0.30, -0.05, 0.62), 0.012, 0.010, "Wood")
cube((-0.22, -0.05, 0.55), (0.08, 0.005, 0.05), "Body", bevel=0, subd=0)
done("EnvSupply")

# ======================= the Shiny Token: a little heap of pebbles and coins, and the cut gem =======================
for k in range(10):
    a = R.uniform(0, 2 * math.pi); d = R.uniform(0, 0.22)
    ico((math.cos(a) * d, math.sin(a) * d, 0.03 + (0.22 - d) * 0.25), R.uniform(0.04, 0.07), "Stone" if k % 3 else "Slate", subd=0, sc=(1, 1, 0.7))
for k in range(3):
    a = k * 2.2
    cyl((math.cos(a) * 0.20, math.sin(a) * 0.20, 0.03), 0.07, 0.02, "Gold", rot=(R.uniform(0, 25), 0, 0), verts=14)
ico((-0.18, 0.12, 0.02), 0.07, "Moss", sc=(1, 1, 0.4))
done("EnvShinyHeap")
# the gem: a brilliant cut (crown, girdle, pavilion), coloured by the gem
bm_pts = []
bpy.ops.mesh.primitive_cone_add(vertices=8, radius1=0.20, radius2=0.12, depth=0.10, location=(0, 0, 0.30))
finish(bpy.context.object, "Body", 0, smooth=False)
bpy.ops.mesh.primitive_cone_add(vertices=8, radius1=0.0, radius2=0.20, depth=0.26, location=(0, 0, 0.12))
finish(bpy.context.object, "Body", 0, smooth=False)
done("EnvGem")

# ======================= the ruined jungle round the table =======================
jungle_tree(h=1.6, wide=1.5, seed=21); done("EnvGiantTree")
# a broken arch: two pillars, the half that still stands, moss and vines
for sx in (-1, 1):
    cube((sx * 0.42, 0, 0.40), (0.10, 0.10, 0.40), "Stone", bevel=0.012, subd=0)
    ico((sx * 0.42, 0, 0.02), 0.13, "Moss", sc=(1.2, 1.2, 0.3))
bpy.ops.mesh.primitive_torus_add(major_radius=0.42, minor_radius=0.09, major_segments=14, minor_segments=4, location=(0, 0, 0.80), rotation=(math.radians(90), 0, 0))
arch = bpy.context.object
for v in arch.data.vertices:
    if v.co.z < 0.0 or (v.co.x > 0.12 and v.co.z > 0.25): v.co.z = max(v.co.z, 0.0) if v.co.z < 0 else v.co.z
bm = __import__("bmesh").new(); bm.from_mesh(arch.data)
__import__("bmesh").ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(0, 0, 0), plane_no=(0, 0, -1), clear_outer=True)   # keep the upper half (local)
__import__("bmesh").ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(0.18, 0, 0), plane_no=(1, 0, 0), clear_outer=True)    # the right part fell
bm.to_mesh(arch.data); bm.free()
finish(arch, "Stone", 0, smooth=False)
cube((0.55, -0.25, 0.07), (0.12, 0.09, 0.07), "Stone", rot=(10, 0, 30), bevel=0.01, subd=0)
ico((-0.1, 0, 1.18), 0.16, "Moss", sc=(1.6, 0.8, 0.45))
for k in range(3):
    x = -0.42 + k * 0.05
    vine([(x, -0.11, 1.0 - s * 0.12) for s in range(7)])
for k in range(5): leaf((0.3, -0.2, 0.0), 0.28, 0.08, k * 72, 45, "Fern", droop=0.5)
done("EnvArch")
# a mossy boulder
ico((0, 0, 0.18), 0.32, "Stone", sc=(1.2, 1.0, 0.75), subd=1)
ico((0.05, 0.02, 0.36), 0.22, "Moss", sc=(1.3, 1.1, 0.35))
ico((0.32, -0.12, 0.06), 0.11, "Stone", subd=0)
done("EnvBoulder")

names = list(OUT)
for i, n in enumerate(names):
    for m in OUT[n]: m.location = ((i % 8 - 3.5) * 1.2, (i // 8) * 1.6, 0)
render_preview(OUT_PNG, (0.0, -9.0, 5.2), (0, 1.0, 0.3), size=(1800, 900), lens=38)
print("done")
