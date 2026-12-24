# 0.8.20 remakes (Blender 5.x, headless bpy): the models that looked dated next to the Tanuki and the Goat Cabal.
#   python3 remodel_0820.py <models dir> [Name ...]
# Units: Capybara, Riverkeeper, CapybaraTrader, Pilgrim, Crusader, PlatyPope, CarnivorousQueen, LordOfWar,
#        HornedBeast, Skeleton, Cavalry, Larvae
# Buildings: Igloo, Tunnel, FrozenHarbor, IcebergWall      Tokens: InitiationRite, HolyRelic, Oil, Seed, Mushroom, Egg
# Each one is written to <models dir>/<Name>.fbx (replacing the old sculpt). The units then go through rig_units.py
# for their animated copies. Material names are the colour roles CritterModels.SculptedModel recolours in the game.
import bpy, bmesh, math, sys, os, ast
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
bpy.ops.wm.read_factory_settings(use_empty=True)
import cc_common as cc
from cc_common import *
from mathutils import Vector, Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
OUT_DIR = sys.argv[1] if len(sys.argv) > 1 else "/tmp/remodel"
ONLY = set(sys.argv[2:])
os.makedirs(OUT_DIR, exist_ok=True)

make_materials({
    "Body": "#9C6B3B", "Belly": "#B98A5A", "Blanket": "#5BC0BE", "Ink": "#2A2320", "Bone": "#E8E0CC",
    "Wood": "#8A6440", "Rope": "#E5D5B5", "Carrot": "#E8822E", "Leaf": "#5E9E4B", "Flame": "#F7C948",
    "Gold": "#F2B83B", "Bloom": "#E85A6B", "Quilted": "#7D9BC4", "Stitch": "#EEF1F4", "Fleece": "#EADFC6",
    "Leather": "#5A3A22", "Mud": "#7A4E2E", "Royal": "#B23A2E", "Robe": "#F4EEDC", "Bill": "#2B3238",
    "Iron": "#B8B2A6", "Hell": "#7D1F21", "Silk": "#EDE6D6", "Cloth": "#3A1214", "Fur": "#D8D0C0",
    "Glow": "#B073FF", "Hen": "#EDE3CF", "Beak": "#E3B84A", "Stone": "#A9A39A", "Earth": "#6E5338",
    "Grass": "#7FA65A", "Water": "#3F7FA8", "Snow": "#F2F5F7", "Ice": "#BFE3F2", "Tar": "#1C1A18",
    "Moss": "#5E8A3C", "Ember": "#E8822E", "Cream": "#E6D9B0", "Slate": "#70737D",
})

# ---- helpers borrowed from the other scripts (same shapes, so the factions stay consistent)
def borrow(fname, names):
    src = open(os.path.join(HERE, fname)).read()
    tree = ast.parse(src)
    for node in tree.body:
        if isinstance(node, ast.FunctionDef) and node.name in names:
            exec(compile(ast.Module([node], []), fname, "exec"), globals())
borrow("goat_cabal.py", {"smooth", "curled_horn", "straight_horn", "flame", "candle", "goat_head"})
borrow("kaiser.py", {"comb", "chicken", "galea"})

def cut_below(obj, z=0.0):
    """Cuts a mesh off at the ground (the game stands every model on its lowest point)."""
    bpy.context.view_layer.update()
    me = obj.data; mw = obj.matrix_world; inv = mw.inverted()
    bm = bmesh.new(); bm.from_mesh(me)
    co = inv @ Vector((0, 0, z)); no = (mw.to_3x3().transposed() @ Vector((0, 0, 1))).normalized()
    bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=co, plane_no=no, clear_inner=True)
    bm.to_mesh(me); bm.free()
    return obj

def ell_z(c, r, x, y):
    """Top of an ellipsoid (centre c, radii r) above (x, y), or None."""
    q = 1 - ((x - c[0]) / r[0]) ** 2 - ((y - c[1]) / r[1]) ** 2
    return None if q <= 0 else c[2] + r[2] * math.sqrt(q)

def transform_since(n0, m):
    bpy.context.view_layer.update()
    for o in cc.parts[n0:]: o.matrix_world = m @ o.matrix_world

def want(name): return not ONLY or name in ONLY

def out(name, groups=None):
    groups = groups or {name: cc.parts}
    objs = export_groups(groups, os.path.join(OUT_DIR, name + ".fbx"), decimate_over=250, ratio=0.35)
    for o in objs: bpy.data.objects.remove(o)
    cc.parts = []

# =====================================================================================================================
# Capybaras: the same sleepy face as before (slit eyes, blunt square muzzle, little nostrils) on a rounded sculpt
# =====================================================================================================================
def capy_head(c, k=1.0):
    x, y, z = c
    sphere((x, y, z), (0.20 * k, 0.21 * k, 0.18 * k), "Body")                                              # cranium
    sphere((x, y + 0.02 * k, z - 0.07 * k), (0.19 * k, 0.17 * k, 0.12 * k), "Body")                         # heavy jowls
    cube((x, y - 0.20 * k, z - 0.05 * k), (0.145 * k, 0.12 * k, 0.10 * k), "Body", bevel=0.06 * k, subd=2)   # the blunt square muzzle
    for s in (-1, 1):
        sphere((x + s * 0.05 * k, y - 0.30 * k, z + 0.02 * k), (0.022 * k, 0.012 * k, 0.012 * k), "Ink", subd=0, rot=(-30, 0, 0))   # nostrils
        cube((x + s * 0.10 * k, y - 0.127 * k, z + 0.11 * k), (0.038 * k, 0.012 * k, 0.009 * k), "Ink",
             rot=(-12, s * 8, s * 40), bevel=0, subd=0)                                                    # sleepy slit eyes, following the head
        sphere((x + s * 0.13 * k, y + 0.06 * k, z + 0.16 * k), (0.05 * k, 0.03 * k, 0.045 * k), "Body")      # small round ears
        sphere((x + s * 0.13 * k, y + 0.045 * k, z + 0.165 * k), (0.03 * k, 0.012 * k, 0.028 * k), "Ink", subd=0)
    cube((x, y - 0.316 * k, z - 0.09 * k), (0.045 * k, 0.006 * k, 0.005 * k), "Ink", bevel=0, subd=0)     # a calm little mouth
    for i, (dx, dz) in enumerate(((-0.05, 0.17), (0.0, 0.185), (0.05, 0.17))):
        sphere((x + dx * k, y + 0.02 * k, z + dz * k), (0.035 * k, 0.035 * k, 0.03 * k), "Body")             # tuft on top
    return (x, y, z + 0.19 * k)

def capy_sitting(k=1.0):
    """A chubby capybara sitting up on its haunches, front faces -Y, ~1.0*k tall. Returns head top and shoulders."""
    v = lambda x, y, z: (x * k, y * k, z * k)
    sphere(v(0, 0.06, 0.25), (0.31 * k, 0.31 * k, 0.25 * k), "Body")                       # haunches
    sphere(v(0, -0.01, 0.47), (0.25 * k, 0.23 * k, 0.27 * k), "Body")                      # torso
    sphere(v(0, -0.12, 0.40), (0.19 * k, 0.14 * k, 0.22 * k), "Belly")                     # soft belly
    sphere(v(0, -0.03, 0.66), (0.19 * k, 0.18 * k, 0.12 * k), "Body")                      # neck
    for s in (-1, 1):
        sphere(v(s * 0.20, -0.08, 0.04), (0.075 * k, 0.13 * k, 0.04 * k), "Body")         # big hind feet
        for t in (-0.04, 0.0, 0.04):
            sphere(v(s * 0.20 + t, -0.20, 0.03), (0.022 * k, 0.03 * k, 0.02 * k), "Ink", subd=0)
        limb(v(s * 0.14, -0.12, 0.52), v(s * 0.12, -0.20, 0.07), 0.065 * k, 0.05 * k, "Body")   # front legs straight down
        sphere(v(s * 0.12, -0.22, 0.04), (0.055 * k, 0.07 * k, 0.035 * k), "Body")
        for t in (-0.025, 0.0, 0.025):
            sphere(v(s * 0.12 + t, -0.285, 0.03), (0.016 * k, 0.02 * k, 0.016 * k), "Ink", subd=0)
    top = capy_head(v(0, -0.08, 0.80), k)
    return top

if want("Capybara"):
    top = capy_sitting()
    tube([(-0.18, -0.05, 0.67), (-0.12, -0.17, 0.63), (0, -0.21, 0.615), (0.12, -0.17, 0.63), (0.18, -0.05, 0.67)], 0.028, "Blanket")   # a towel knotted at the neck
    cone((0.06, -0.21, 0.56), 0.05, 0.10, "Blanket", rot=(170, 0, 15))
    sphere((top[0], top[1] - 0.01, top[2] + 0.06), (0.085, 0.085, 0.075), "Carrot")                            # the yuzu on its head
    cone((top[0] + 0.02, top[1], top[2] + 0.15), 0.035, 0.05, "Leaf", rot=(0, 40, 0))
    sphere((top[0] + 0.05, top[1] - 0.01, top[2] + 0.14), (0.04, 0.015, 0.02), "Leaf", rot=(0, -20, 0))
    out("Capybara")

if want("Riverkeeper"):
    K = 1.15
    top = capy_sitting(K)
    cyl((top[0], top[1], top[2] + 0.01), 0.34, 0.025, "Rope", subd=0)                                         # wide straw sun hat
    cyl((top[0], top[1], top[2] + 0.08), 0.15, 0.13, "Rope", taper=0.82, subd=0)
    torus((top[0], top[1], top[2] + 0.045), 0.155, 0.018, "Blanket")
    cyl((top[0] + 0.12, top[1] + 0.02, top[2] + 0.03), 0.09, 0.012, "Leaf", subd=0)                            # a lily pad tucked in the band
    for a in range(0, 360, 60):
        r = math.radians(a)
        sphere((top[0] + 0.12 + 0.025 * math.cos(r), top[1] + 0.02 + 0.025 * math.sin(r), top[2] + 0.05), (0.022, 0.022, 0.014), "Bloom", subd=0)
    # a towel cape over the shoulders and back
    shell((0, -0.01 * K, 0.50 * K), (0.27 * K, 0.25 * K, 0.30 * K), "Blanket", [((0, 0, 0.36 * K), (0, 0, 1)), ((0, -0.02 * K, 0), (0, 1, 0))], thick=0.025)
    tube([(-0.21 * K, -0.06 * K, 0.70 * K), (0, -0.20 * K, 0.69 * K), (0.21 * K, -0.06 * K, 0.70 * K)], 0.03, "Blanket")
    # the lantern pole held in the right paw: a light for weary travellers
    px, py = 0.32 * K, -0.30 * K
    limb((0.15 * K, -0.12 * K, 0.58 * K), (px - 0.03, py + 0.04, 0.52 * K), 0.06 * K, 0.05 * K, "Body")
    sphere((px - 0.02, py + 0.01, 0.52 * K), (0.055 * K, 0.055 * K, 0.05 * K), "Body")
    limb((px, py, 0.02), (px, py, 1.42), 0.022, 0.018, "Wood")
    tube([(px, py, 1.40), (px + 0.08, py - 0.06, 1.46), (px + 0.15, py - 0.10, 1.40)], 0.014, "Wood")
    L = (px + 0.15, py - 0.10, 1.27)
    cyl(L, 0.06, 0.14, "Flame", subd=0)
    for dz in (0.08, -0.08): cyl((L[0], L[1], L[2] + dz), 0.075, 0.025, "Gold", subd=0)
    cone((L[0], L[1], L[2] + 0.12), 0.06, 0.06, "Gold")
    out("Riverkeeper")

# ---------------------------------------------------------------------------------------------------------------------
# The Capybara Trader: a big capybara on all fours under a blue quilted blanket with fleece trim, his goods packed
# neatly on his back (a brass-bound chest, a rolled teal bundle, two sacks) and a lantern on a pole at the front.
# ---------------------------------------------------------------------------------------------------------------------
if want("CapybaraTrader"):
    for (y, r) in ((0.24, (0.29, 0.30, 0.29)), (0.0, (0.30, 0.32, 0.30)), (-0.24, (0.27, 0.25, 0.28))):
        sphere((0, y, 0.45), r, "Body")
    sphere((0, -0.02, 0.33), (0.24, 0.44, 0.18), "Belly")
    sphere((0, -0.44, 0.58), (0.18, 0.16, 0.18), "Body")                                                       # neck
    capy_head((0, -0.58, 0.66))
    for sx in (-1, 1):
        for sy in (-0.26, 0.30):
            limb((sx * 0.17, sy, 0.34), (sx * 0.17, sy - 0.02, 0.07), 0.085, 0.07, "Body")
            sphere((sx * 0.17, sy - 0.05, 0.04), (0.07, 0.09, 0.04), "Body")
            for t in (-0.03, 0.0, 0.03):
                sphere((sx * 0.17 + t, sy - 0.13, 0.03), (0.018, 0.022, 0.018), "Ink", subd=0)
    C, R = (0, 0.02, 0.45), (0.335, 0.50, 0.33)
    shell(C, R, "Quilted", [((0, 0, 0.32), (0, 0, 1)), ((0, -0.30, 0), (0, 1, 0)), ((0, 0.36, 0), (0, -1, 0))], thick=0.02)
    # white diamond stitching on the blanket
    for d in [i * 0.14 for i in range(-5, 6)]:
        for sgn in (1, -1):
            pts = []
            for j in range(25):
                xx = -0.33 + j * 0.0275; yy = sgn * xx * 1.0 + d
                if not (-0.29 < yy < 0.35): continue
                zz = ell_z(C, R, xx, yy)
                if zz is None or zz < 0.33: continue
                pts.append((xx, yy, zz + 0.022))
            if len(pts) > 2: tube(pts, 0.005, "Stitch")
    # fleece trim round the blanket's edges
    for yy in (-0.30, 0.36):
        pts = []
        for j in range(21):
            xx = -0.33 + j * 0.033; zz = ell_z(C, R, xx, yy)
            if zz is not None and zz >= 0.32: pts.append((xx, yy, zz + 0.01))
        tube(pts, 0.03, "Fleece")
    for sx in (-1, 1):
        pts = []
        for j in range(21):
            yy = -0.30 + j * 0.033
            q = 1 - ((0.32 - C[2]) / R[2]) ** 2 - ((yy - C[1]) / R[1]) ** 2
            if q > 0: pts.append((sx * R[0] * math.sqrt(q) + sx * 0.012, yy, 0.32))
        tube(pts, 0.03, "Fleece")
    top = ell_z(C, R, 0, 0.0) + 0.02
    cube((0, -0.02, top + 0.07), (0.13, 0.10, 0.07), "Wood", bevel=0.015, subd=0)                              # the brass-bound chest
    for dx in (-0.09, 0.09): cube((dx, -0.02, top + 0.07), (0.015, 0.105, 0.075), "Gold", bevel=0.004, subd=0)
    cyl((0, -0.02, top + 0.14), 0.10, 0.26, "Wood", rot=(0, 90, 0), subd=0)
    cube((0, -0.125, top + 0.08), (0.025, 0.008, 0.03), "Gold", bevel=0.004, subd=0)
    cyl((0, 0.22, top - 0.02), 0.065, 0.46, "Blanket", rot=(0, 90, 0), subd=1)                                 # the rolled teal bundle
    for dx in (-0.12, 0.12): torus((dx, 0.22, top - 0.02), 0.068, 0.01, "Leather", rot=(0, 90, 0))
    for sx in (-1, 1):
        sphere((sx * 0.36, 0.06, 0.40), (0.08, 0.13, 0.12), "Rope")                                            # sacks hung at his sides
        sphere((sx * 0.355, 0.06, 0.52), (0.04, 0.05, 0.03), "Rope")
        tube([(sx * 0.33, 0.06, 0.53), (sx * 0.20, 0.06, top - 0.02)], 0.01, "Leather")
    limb((0.14, -0.20, top - 0.04), (0.20, -0.46, 1.06), 0.016, 0.014, "Wood")                                 # lantern pole
    L = (0.21, -0.49, 0.95)
    tube([(0.20, -0.46, 1.06), (L[0], L[1], 1.04)], 0.006, "Ink")
    cyl(L, 0.045, 0.10, "Flame", subd=0)
    for dz in (0.055, -0.055): cyl((L[0], L[1], L[2] + dz), 0.055, 0.02, "Gold", subd=0)
    cone((L[0], L[1], L[2] + 0.085), 0.045, 0.04, "Gold")
    out("CapybaraTrader")

# =====================================================================================================================
# Platypus Papacy: rounded robes, a real duck bill, beady eyes
# =====================================================================================================================
def platypus(robe, sleeve=None, k=1.0):
    """Upright robed platypus, front faces -Y, ~1.1*k tall. Returns head centre and both hands."""
    sleeve = sleeve or robe
    v = lambda x, y, z: (x * k, y * k, z * k)
    cyl(v(0, 0.0, 0.38), 0.30 * k, 0.74 * k, robe, taper=0.55, verts=28, subd=1)                 # robe, flared at the hem
    torus(v(0, 0.0, 0.045), 0.285 * k, 0.04 * k, robe)
    sphere(v(0, 0.0, 0.76), (0.21 * k, 0.19 * k, 0.12 * k), robe)                                 # shoulders
    for a in (40, 140, 220, 320):                                                                  # soft folds down the robe
        r = math.radians(a)
        tube([v(0.17 * math.cos(r), 0.16 * math.sin(r), 0.68), v(0.285 * math.cos(r), 0.27 * math.sin(r), 0.07)], 0.018 * k, robe)
    c = v(0, -0.03, 0.93)
    sphere(c, (0.17 * k, 0.16 * k, 0.15 * k), "Body")                                             # furry head
    sphere(v(0, -0.08, 0.87), (0.14 * k, 0.12 * k, 0.09 * k), "Body")                             # cheeks
    sphere(v(0, -0.25, 0.885), (0.10 * k, 0.15 * k, 0.034 * k), "Bill", rot=(-8, 0, 0))           # the duck bill
    sphere(v(0, -0.345, 0.872), (0.12 * k, 0.07 * k, 0.03 * k), "Bill", rot=(-8, 0, 0))           # its wide spatula tip
    for s in (-1, 1):
        sphere(v(s * 0.03, -0.355, 0.90), (0.012 * k, 0.01 * k, 0.006 * k), "Ink", subd=0)        # nostrils
        sphere(v(s * 0.085, -0.15, 0.985), (0.03 * k, 0.02 * k, 0.03 * k), "Ink", subd=0)         # beady eyes
        sphere(v(s * 0.092, -0.168, 0.995), (0.01 * k, 0.006 * k, 0.01 * k), "Bone", subd=0)      # glints
        sphere(v(s * 0.12, -0.24, 0.022), (0.085 * k, 0.12 * k, 0.022 * k), "Bill", subd=1)       # webbed feet under the hem
    sphere(v(0, 0.36, 0.06), (0.15 * k, 0.23 * k, 0.035 * k), "Body")                             # paddle tail
    hands = {}
    for s in (-1, 1):
        sh = v(s * 0.20, -0.02, 0.76); hd = v(s * 0.23, -0.22, 0.56)
        limb(sh, hd, 0.065 * k, 0.095 * k, sleeve)                                                 # wide sleeves
        sphere(v(s * 0.235, -0.25, 0.545), (0.05 * k, 0.05 * k, 0.05 * k), "Body", subd=0)       # hands
        hands[s] = v(s * 0.235, -0.27, 0.545)
    return c, hands

if want("Pilgrim"):
    c, h = platypus("Rope")
    shell((0, 0.01, 0.93), (0.205, 0.195, 0.195), "Rope", [((0, -0.08, 0), (0, 1, 0))], thick=0.02)          # the hood framing the face
    sphere((0, 0.10, 0.80), (0.16, 0.12, 0.12), "Rope")                                                        # hood folds on the back
    torus((0, 0, 0.47), 0.215, 0.016, "Leather", scale=(1, 0.95, 1))                                           # rope belt
    tube([(-0.08, -0.20, 0.46), (-0.09, -0.24, 0.30)], 0.012, "Leather")
    tube([(-0.04, -0.21, 0.46), (-0.03, -0.25, 0.33)], 0.012, "Leather")
    sx, sy = h[1][0] + 0.02, h[1][1]
    limb((sx, sy, 0.01), (sx, sy, 1.30), 0.018, 0.016, "Wood")                                                 # walking staff
    tube([(sx, sy, 1.28), (sx + 0.05, sy, 1.34), (sx + 0.02, sy, 1.40), (sx - 0.03, sy, 1.36)], 0.014, "Wood")
    sphere((sx, sy - 0.02, 1.18), (0.05, 0.015, 0.045), "Bone")                                                # a scallop shell tied on
    for a in (-30, 0, 30):
        cube((sx + 0.02 * math.sin(math.radians(a)), sy - 0.035, 1.18), (0.004, 0.003, 0.04), "Wood", rot=(0, a, 0), bevel=0, subd=0)
    sphere((-0.24, 0.06, 0.42), (0.07, 0.06, 0.08), "Leather")                                                 # a satchel on the hip
    tube([(-0.24, 0.06, 0.50), (-0.10, -0.15, 0.74), (0.16, -0.10, 0.80)], 0.012, "Leather")
    out("Pilgrim")

if want("Crusader"):
    c, h = platypus("Robe", sleeve="Iron")
    cube((0, -0.215, 0.50), (0.018, 0.012, 0.14), "Royal", rot=(-8, 0, 0), bevel=0.004, subd=0)               # the red cross on the surcoat
    cube((0, -0.205, 0.56), (0.10, 0.012, 0.018), "Royal", rot=(-8, 0, 0), bevel=0.004, subd=0)
    torus((0, 0, 0.44), 0.225, 0.018, "Leather", scale=(1, 0.95, 1))
    sphere((0, 0.0, 1.02), (0.18, 0.17, 0.12), "Iron")                                                         # a kettle helm (face stays open)
    cut_below(cc.parts[-1], 1.015)
    cyl((0, -0.01, 1.02), 0.22, 0.016, "Iron", subd=0)
    torus((0, 0.0, 1.035), 0.172, 0.011, "Royal")
    cone((0, 0.0, 1.17), 0.018, 0.05, "Iron")
    shell((0, 0.0, 0.80), (0.215, 0.20, 0.16), "Iron", [((0, 0, 0.74), (0, 0, 1)), ((0, -0.05, 0), (0, 1, 0))], thick=0.015)   # mail coif on the shoulders
    sh = (-0.25, -0.31, 0.47)                                                                                  # kite shield on the left arm, facing out
    sphere(sh, (0.12, 0.016, 0.15), "Robe")
    cone((sh[0], sh[1], sh[2] - 0.16), 0.10, 0.12, "Robe", rot=(180, 0, 0))
    o = cc.parts[-1]; o.scale = (1.0, 0.16, 1.0)
    torus((sh[0], sh[1] - 0.012, sh[2]), 0.115, 0.01, "Iron", rot=(90, 0, 0), scale=(1, 1.25, 1))
    cube((sh[0], sh[1] - 0.02, sh[2] - 0.02), (0.016, 0.006, 0.12), "Royal", bevel=0.003, subd=0)
    cube((sh[0], sh[1] - 0.02, sh[2] + 0.03), (0.08, 0.006, 0.016), "Royal", bevel=0.003, subd=0)
    s = h[1]                                                                                                   # sword held point down
    limb((s[0], s[1], s[2] + 0.06), (s[0], s[1], s[2] - 0.48), 0.022, 0.006, "Iron")
    cube((s[0], s[1], s[2] + 0.03), (0.08, 0.016, 0.014), "Gold", bevel=0.004, subd=0)
    limb((s[0], s[1], s[2] + 0.03), (s[0], s[1], s[2] + 0.12), 0.014, 0.014, "Leather")
    sphere((s[0], s[1], s[2] + 0.13), (0.022, 0.022, 0.022), "Gold", subd=0)
    out("Crusader")

if want("PlatyPope"):
    c, h = platypus("Robe")
    for z, r in ((0.045, 0.29), (0.70, 0.205)): torus((0, 0, z), r, 0.02, "Gold")
    cube((0, -0.21, 0.36), (0.045, 0.012, 0.32), "Gold", rot=(-11, 0, 0), bevel=0.005, subd=0)                # gold front panel
    shell((0, 0.0, 0.76), (0.25, 0.23, 0.17), "Royal", [((0, 0, 0.66), (0, 0, 1))], thick=0.02)               # red shoulder cape
    for s in (-1, 1): sphere((s * 0.03, -0.22, 0.72), (0.02, 0.02, 0.02), "Gold", subd=0)
    cube((0, -0.205, 0.62), (0.012, 0.01, 0.06), "Gold", bevel=0.003, subd=0)                                 # pectoral cross
    cube((0, -0.205, 0.64), (0.035, 0.01, 0.012), "Gold", bevel=0.003, subd=0)
    tube([(-0.12, -0.17, 0.72), (0, -0.215, 0.67), (0.12, -0.17, 0.72)], 0.006, "Gold")
    sphere((0, -0.02, 1.17), (0.12, 0.08, 0.21), "Robe")                                                       # the tall mitre
    cut_below(cc.parts[-1], 1.03)
    torus((0, -0.02, 1.05), 0.12, 0.016, "Gold", scale=(1, 0.68, 1))
    cube((0, -0.085, 1.17), (0.02, 0.01, 0.12), "Gold", bevel=0.003, subd=0)
    cube((0, -0.08, 1.20), (0.05, 0.01, 0.015), "Gold", bevel=0.003, subd=0)
    s = h[1]                                                                                                   # the crozier
    limb((s[0], s[1], 0.01), (s[0], s[1], 1.40), 0.018, 0.016, "Gold")
    pts = []
    for i in range(16):
        a = i / 15 * 1.6 * math.pi
        rr = 0.09 * (1 - 0.45 * i / 15)
        pts.append((s[0] + rr * math.sin(a) - 0.0, s[1], 1.40 + rr * (1 - math.cos(a))))
    tube(pts, 0.016, "Gold")
    sphere((s[0], s[1], 1.33), (0.03, 0.03, 0.03), "Gold", subd=0)
    out("PlatyPope")

# =====================================================================================================================
# The Carnivorous Queen: a towering mantis matriarch. Narrow feet (the Egg Tokens sit round them), a broad armoured
# chest, huge raised scythe arms, a crested head and a heavy banded egg-laden abdomen. Count_2..4 grow with her stage.
# =====================================================================================================================
def mleg(root, knee, foot, r, mat="Body"):
    limb(root, knee, r, r * 0.8, mat)
    limb(knee, foot, r * 0.8, r * 0.35, mat)
    sphere(knee, (r * 0.95, r * 0.95, r * 0.95), mat, subd=0)
    cone((foot[0], foot[1], foot[2] + 0.015), r * 0.5, 0.04, "Ink", rot=(180, 0, 0))

if want("CarnivorousQueen"):
    # heavy abdomen behind, banded, curving down to the ground
    for k_, (y, z, rr) in enumerate(((0.08, 0.52, 0.14), (0.19, 0.47, 0.17), (0.30, 0.40, 0.18), (0.40, 0.31, 0.16), (0.48, 0.22, 0.12), (0.53, 0.15, 0.08))):
        sphere((0, y, z), (rr * 1.05, rr * 0.85, rr * 0.9), "Body" if k_ % 2 == 0 else "Blanket", rot=(30, 0, 0))
    sphere((0, 0.02, 0.56), (0.13, 0.12, 0.13), "Body")                                                        # waist
    # broad armoured chest (mesothorax) with overlapping plates
    sphere((0, -0.02, 0.70), (0.20, 0.14, 0.16), "Body")
    for s_ in (-1, 1): sphere((s_ * 0.15, -0.03, 0.80), (0.08, 0.08, 0.07), "Body")                            # broad shoulders
    for z in (0.64, 0.72, 0.80):
        shell((0, -0.03, z), (0.195, 0.14, 0.06), "Blanket", [((0, -0.06, 0), (0, -1, 0))], thick=0.012)       # yellow plates on the front
    # long prothorax up to the head
    for k_, (y, z, rr) in enumerate(((-0.04, 0.86, 0.075), (-0.06, 0.95, 0.065), (-0.08, 1.03, 0.06))):
        sphere((0, y, z), (rr, rr, rr * 1.2), "Body")
    # the head: wide, triangular, crested
    H = (0, -0.11, 1.13)
    sphere(H, (0.12, 0.07, 0.08), "Body")
    cone((0, H[1] - 0.01, H[2] - 0.07), 0.07, 0.09, "Body", rot=(180, 0, 0))
    sphere((0, H[1] + 0.06, H[2] + 0.08), (0.14, 0.03, 0.10), "Body", rot=(-25, 0, 0))                         # crest frill
    for s in (-1, 1):
        sphere((s * 0.10, H[1] - 0.02, H[2] + 0.02), (0.05, 0.045, 0.06), "Hell", subd=1)                      # big compound eyes
        sphere((s * 0.11, H[1] - 0.055, H[2] + 0.035), (0.016, 0.012, 0.02), "Ink", subd=0)
        cone((s * 0.03, H[1] - 0.05, H[2] - 0.10), 0.018, 0.08, "Bone", rot=(160, s * 25, 0))                   # mandibles
        tube(smooth([(s * 0.04, H[1] - 0.03, H[2] + 0.06), (s * 0.10, H[1] - 0.08, H[2] + 0.18), (s * 0.18, H[1] - 0.10, H[2] + 0.25)]), 0.006, "Ink")
    # huge scythe arms raised in threat
    for s in (-1, 1):
        sh = (s * 0.17, -0.06, 0.84)
        el = (s * 0.31, -0.22, 1.06)
        wr = (s * 0.25, -0.36, 0.80)
        sphere(sh, (0.07, 0.07, 0.07), "Body", subd=0)
        limb(sh, el, 0.065, 0.055, "Body")
        sphere(el, (0.06, 0.06, 0.06), "Body", subd=0)
        limb(el, wr, 0.058, 0.035, "Body")
        for k_ in range(5):
            t = (k_ + 0.5) / 5
            p = [el[i] + (wr[i] - el[i]) * t for i in range(3)]
            cone((p[0], p[1] + 0.045, p[2]), 0.015, 0.07, "Bone", rot=(-90, 0, 0))                                 # spikes along the blade
        tube(smooth([wr, (wr[0], wr[1] - 0.05, wr[2] - 0.10), (wr[0], wr[1] + 0.03, wr[2] - 0.20)]), 0.022, "Bone")   # sickle claw
    # four walking legs in a narrow stance
    for s in (-1, 1):
        mleg((s * 0.09, -0.02, 0.58), (s * 0.23, -0.08, 0.36), (s * 0.13, -0.12, 0.0), 0.045)
        mleg((s * 0.09, 0.06, 0.54), (s * 0.23, 0.16, 0.30), (s * 0.12, 0.13, 0.0), 0.045)
    CORE = list(cc.parts); cc.parts = []
    for k_ in range(6):                                                                                        # stage 2: back spines
        cone((0, 0.10 + k_ * 0.07, 0.66 - k_ * 0.07), 0.026, 0.11, "Bone", rot=(-35 + k_ * 9, 0, 0))
    for s in (-1, 1): cone((s * 0.14, -0.02, 0.83), 0.022, 0.09, "Bone", rot=(0, s * 50, 0))
    S2 = list(cc.parts); cc.parts = []
    for s in (-1, 1):                                                                                          # stage 3: membranous wings
        sphere((s * 0.20, 0.20, 0.82), (0.02, 0.24, 0.18), "Silk", rot=(-35, 0, s * 25))
        sphere((s * 0.16, 0.26, 0.70), (0.018, 0.20, 0.13), "Silk", rot=(-45, 0, s * 18))
        for t in (0.0, 0.5, 1.0):
            tube(smooth([(s * 0.08, 0.02, 0.80), (s * (0.16 + 0.04 * t), 0.18, 0.92 - 0.06 * t), (s * (0.22 + 0.03 * t), 0.38, 0.86 - 0.18 * t)]), 0.006, "Body")
    S3 = list(cc.parts); cc.parts = []
    for a_ in range(-60, 61, 30):                                                                              # stage 4: crown of horns
        ra = math.radians(a_)
        cone((0.09 * math.sin(ra), H[1] + 0.03 * math.cos(ra), H[2] + 0.07), 0.02, 0.15 if a_ == 0 else 0.10, "Ink", rot=(-10, a_ * 0.5, 0))
    torus((0, H[1] + 0.02, H[2] + 0.085), 0.085, 0.011, "Gold", rot=(-15, 0, 0))                             # gold circlet above the eyes
    S4 = list(cc.parts); cc.parts = []
    out("CarnivorousQueen", {"CarnivorousQueen": CORE, "Count_2": S2, "Count_3": S3, "Count_4": S4})

if want("Larvae"):
    segs = [(0.30, 0.07, 0.075), (0.21, 0.085, 0.09), (0.11, 0.10, 0.105), (0.0, 0.12, 0.115), (-0.10, 0.17, 0.11), (-0.16, 0.25, 0.10), (-0.19, 0.34, 0.088)]
    for i, (y, z, r) in enumerate(segs):
        sphere((0, y, z), (r * 1.08, r * 0.95, r), "Body" if i % 2 == 0 else "Blanket")
        if i < 6:
            for s in (-1, 1): sphere((s * r * 0.55, y, z + r * 0.75), (0.016, 0.016, 0.012), "Ink", subd=0)    # dark spots along the back
        if i < 5:
            for s in (-1, 1):
                limb((s * r * 0.8, y, z - r * 0.4), (s * r * 1.05, y - 0.01, 0.01), 0.022, 0.014, "Body")   # stubby prolegs
    cone((0, 0.38, 0.06), 0.03, 0.08, "Ink", rot=(-100, 0, 0))                                                 # tail spike
    Hh = (0, -0.25, 0.42)
    sphere(Hh, (0.085, 0.075, 0.075), "Hell")                                                                   # dark red head capsule
    for s in (-1, 1):
        sphere((s * 0.045, -0.315, 0.45), (0.022, 0.016, 0.022), "Ink", subd=0)                                 # beady eyes
        sphere((s * 0.05, -0.328, 0.457), (0.007, 0.005, 0.007), "Bone", subd=0)
        tube(smooth([(s * 0.03, -0.30, 0.38), (s * 0.06, -0.35, 0.35), (s * 0.02, -0.38, 0.33)]), 0.012, "Bone")   # pincer mandibles
    sphere((0, -0.33, 0.33), (0.012, 0.012, 0.02), "Silk", subd=0)                                              # a drip of drool
    out("Larvae")

# =====================================================================================================================
# Goat Cabal demons
# =====================================================================================================================
def blade(base, tip, bend, width, mat="Iron"):
    """A curved sword blade from base to tip, bowed sideways by bend (a vector)."""
    base, tip, bend = Vector(base), Vector(tip), Vector(bend)
    n = 7
    for i in range(n):
        t0, t1 = i / n, (i + 1) / n
        p0 = base.lerp(tip, t0) + bend * math.sin(t0 * math.pi * 0.9)
        p1 = base.lerp(tip, t1) + bend * math.sin(t1 * math.pi * 0.9)
        d = p1 - p0
        w = width * (1 - 0.6 * t1)
        bpy.ops.mesh.primitive_cube_add(location=(p0 + p1) / 2)
        o = bpy.context.object
        o.scale = (w, 0.006, d.length / 2 + 0.004)
        o.rotation_euler = d.to_track_quat('Z', 'X').to_euler()
        bpy.ops.object.transform_apply(scale=True)
        finish(o, mat, 0)

if want("LordOfWar"):
    for s in (-1, 1):                                                                                          # goat legs and hooves
        limb((s * 0.11, 0.0, 0.55), (s * 0.13, -0.06, 0.30), 0.075, 0.06, "Hell")
        limb((s * 0.13, -0.06, 0.30), (s * 0.13, 0.04, 0.07), 0.06, 0.045, "Hell")
        cyl((s * 0.13, 0.02, 0.035), 0.055, 0.07, "Ink", subd=0)
    cyl((0, 0.0, 0.46), 0.25, 0.30, "Body", taper=0.75, subd=0)                                               # war skirt, jagged hem
    for a in range(0, 360, 30):
        r = math.radians(a)
        cone((0.245 * math.cos(r), 0.245 * math.sin(r), 0.30), 0.06, 0.12, "Body", rot=(180, 0, 0))
    sphere((0, 0.0, 0.76), (0.24, 0.19, 0.22), "Hell")                                                         # big chest
    shell((0, -0.01, 0.76), (0.25, 0.20, 0.23), "Slate", [((0, -0.04, 0), (0, -1, 0)), ((0, 0, 0.70), (0, 0, 1))], thick=0.02)   # dark breastplate over the upper chest
    for z in (0.62, 0.67): torus((0, -0.005, z), 0.225 if z < 0.65 else 0.235, 0.012, "Slate", scale=(1, 0.85, 0.6))   # banded belly armour
    cube((0, -0.215, 0.78), (0.012, 0.01, 0.10), "Blanket", bevel=0.003, subd=0)                               # a sigil on it
    torus((0, -0.21, 0.80), 0.05, 0.008, "Blanket", rot=(90, 0, 0))
    torus((0, 0, 0.60), 0.215, 0.025, "Leather")
    shell((0, 0.06, 0.70), (0.27, 0.20, 0.36), "Body", [((0, 0.06, 0), (0, 1, 0)), ((0, 0, 0.36), (0, 0, 1))], thick=0.02)   # torn cape
    for s in (-1, 1):
        sphere((s * 0.25, -0.01, 0.90), (0.10, 0.10, 0.08), "Iron")                                            # spiked pauldrons
        for a in (-30, 15):
            cone((s * 0.29, -0.01 + a * 0.002, 0.97), 0.022, 0.09, "Bone", rot=(0, s * 35, 0))
    goat_head((0, -0.06, 1.10), k=1.3, fur="Hell", horns=False, eyes="Blanket")
    curled_horn((0.06, -0.04, 1.24), 1, 0.20)                                                                  # one great horn sweeping back
    cone((-0.07, -0.04, 1.27), 0.045, 0.08, "Bone", rot=(0, -20, 0))                                           # the other broken off
    for s in (-1, 1):                                                                                          # arms and the two curved blades
        sh = (s * 0.26, 0.0, 0.86); el = (s * 0.40, -0.02, 0.70); hd = (s * 0.38, -0.20, 0.58)
        limb(sh, el, 0.06, 0.05, "Hell"); limb(el, hd, 0.05, 0.045, "Hell")
        sphere(hd, (0.05, 0.05, 0.05), "Hell", subd=0)
        limb((hd[0], hd[1], hd[2] + 0.04), (hd[0], hd[1], hd[2] - 0.06), 0.016, 0.016, "Leather")
        cube((hd[0], hd[1], hd[2] - 0.07), (0.06, 0.015, 0.012), "Gold", bevel=0.004, subd=0)
        blade((hd[0], hd[1], hd[2] - 0.08), (hd[0] + s * 0.10, hd[1] - 0.12, 0.08), (s * 0.06, -0.04, 0.0), 0.035)
    out("LordOfWar")

if want("HornedBeast"):
    sphere((0, -0.14, 0.56), (0.30, 0.30, 0.32), "Hell")                                                       # hulking shoulders
    sphere((0, 0.24, 0.48), (0.25, 0.26, 0.27), "Hell")                                                        # hindquarters
    sphere((0, 0.04, 0.40), (0.24, 0.36, 0.20), "Cloth")                                                       # dark belly
    for i in range(14):                                                                                        # shaggy mane over the shoulders
        a = i / 14 * math.pi * 2
        sphere((0.27 * math.cos(a) * 0.9, -0.20 + 0.10 * math.sin(a) * 0.5, 0.62 + 0.18 * math.sin(a) * 0.4 + 0.10), (0.09, 0.09, 0.10), "Cloth")
    for k_ in range(6):                                                                                        # bony ridge along the spine
        cone((0, -0.22 + k_ * 0.11, 0.88 - k_ * 0.04 - (0.06 if k_ > 3 else 0)), 0.03, 0.10, "Bone", rot=(15, 0, 0))
    for sx in (-1, 1):
        for sy, top in ((-0.20, 0.50), (0.28, 0.42)):
            limb((sx * 0.19, sy, top), (sx * 0.20, sy, 0.10), 0.10, 0.07, "Hell")
            sphere((sx * 0.20, sy, 0.13), (0.08, 0.08, 0.06), "Cloth")                                        # shaggy fetlocks
            cyl((sx * 0.20, sy - 0.01, 0.04), 0.07, 0.08, "Ink", subd=0)                                       # hooves
    Hd = (0, -0.50, 0.50)
    sphere(Hd, (0.16, 0.18, 0.15), "Hell")                                                                     # low, butting head
    cone((0, Hd[1] - 0.17, Hd[2] - 0.04), 0.10, 0.18, "Hell", rot=(100, 0, 0))
    sphere((0, Hd[1] - 0.26, Hd[2] - 0.06), (0.07, 0.05, 0.06), "Hell")
    torus((0, Hd[1] - 0.30, Hd[2] - 0.08), 0.03, 0.008, "Gold", rot=(90, 0, 0))                                # nose ring
    for s in (-1, 1):
        sphere((s * 0.09, Hd[1] - 0.12, Hd[2] + 0.05), (0.035, 0.015, 0.02), "Blanket", subd=0)                # glowing eyes
        sphere((s * 0.03, Hd[1] - 0.30, Hd[2] - 0.04), (0.012, 0.008, 0.01), "Ink", subd=0)
        curled_horn((s * 0.08, Hd[1] + 0.02, Hd[2] + 0.11), s, 0.16)                                          # massive ram horns
    torus((0, -0.36, 0.55), 0.19, 0.022, "Gold", rot=(70, 0, 0))                                               # broken chain collar
    for k_ in range(3):
        torus((0.05 + k_ * 0.03, -0.42 - k_ * 0.04, 0.38 - k_ * 0.06), 0.03, 0.008, "Gold", rot=(0, 90 * (k_ % 2), 0))
    tube(smooth([(0, 0.48, 0.60), (0, 0.58, 0.50), (0.03, 0.62, 0.34)]), 0.022, "Hell")                       # tail with a tuft
    sphere((0.03, 0.63, 0.30), (0.05, 0.05, 0.07), "Cloth")
    out("HornedBeast")

# =====================================================================================================================
# Necro-mouser: the Skeleton, a risen mouse with some swagger
# =====================================================================================================================
if want("Skeleton"):
    sk = (0, -0.03, 0.80)
    sphere(sk, (0.12, 0.13, 0.11), "Bone")                                                                     # skull
    cone((0, sk[1] - 0.15, sk[2] - 0.03), 0.07, 0.16, "Bone", rot=(100, 0, 0))                                 # pointed mouse snout
    sphere((0, sk[1] - 0.23, sk[2] - 0.045), (0.02, 0.015, 0.015), "Ink", subd=0)
    sphere((0, sk[1] - 0.06, sk[2] - 0.10), (0.07, 0.08, 0.025), "Bone")                                       # jaw, hanging open
    for i in range(5):
        cube((-0.04 + i * 0.02, sk[1] - 0.13, sk[2] - 0.07), (0.006, 0.006, 0.012), "Bone", bevel=0, subd=0)     # teeth
    for s in (-1, 1):
        sphere((s * 0.05, sk[1] - 0.09, sk[2] + 0.03), (0.035, 0.03, 0.035), "Ink", subd=0)                     # hollow eye sockets
        sphere((s * 0.05, sk[1] - 0.115, sk[2] + 0.03), (0.012, 0.01, 0.012), "Glow", subd=0)                   # soul-fire pinpoints
        cyl((s * 0.11, sk[1] + 0.03, sk[2] + 0.12), 0.07, 0.012, "Bone", rot=(80, 0, s * 20), subd=0)          # big round mouse ears
        cyl((s * 0.11, sk[1] + 0.02, sk[2] + 0.12), 0.045, 0.014, "Ink", rot=(80, 0, s * 20), subd=0)
    spine = [(0, 0.04, 0.30 + i * 0.055) for i in range(8)]
    for p in spine: sphere(p, (0.025, 0.025, 0.022), "Bone", subd=0)
    for i, z in enumerate((0.44, 0.50, 0.56, 0.62)):                                                           # ribcage
        torus((0, 0.0, z), 0.12 - abs(i - 1.5) * 0.015, 0.012, "Bone", scale=(1, 0.8, 1))
    cube((0, -0.10, 0.53), (0.012, 0.01, 0.09), "Bone", bevel=0.004, subd=0)                                    # sternum
    sphere((0, 0.02, 0.30), (0.12, 0.08, 0.05), "Bone")                                                        # pelvis
    tube([(-0.13, -0.02, 0.68), (0, -0.09, 0.66), (0.13, -0.02, 0.68)], 0.022, "Blanket")                      # a tattered scarf
    cone((0.07, -0.10, 0.60), 0.04, 0.10, "Blanket", rot=(170, 0, 10))
    shell((0, 0.06, 0.55), (0.16, 0.12, 0.18), "Cloth", [((0, 0.06, 0), (0, 1, 0)), ((0, 0, 0.40), (0, 0, 1))], thick=0.012)   # cape remnant
    for s in (-1, 1):                                                                                          # legs
        hip = (s * 0.08, 0.02, 0.29); kn = (s * 0.10, -0.03, 0.16); ft = (s * 0.10, 0.0, 0.03)
        limb(hip, kn, 0.024, 0.02, "Bone"); sphere(kn, (0.03, 0.03, 0.03), "Bone", subd=0); limb(kn, ft, 0.02, 0.016, "Bone")
        sphere((s * 0.10, -0.05, 0.02), (0.045, 0.07, 0.02), "Bone")
    s = 1                                                                                                      # right arm: a rusty sword
    sh = (0.14, 0.0, 0.64); el = (0.20, -0.06, 0.48); hd = (0.20, -0.16, 0.42)
    limb(sh, el, 0.02, 0.018, "Bone"); sphere(el, (0.026, 0.026, 0.026), "Bone", subd=0); limb(el, hd, 0.018, 0.016, "Bone")
    limb((hd[0], hd[1], hd[2] - 0.02), (hd[0] + 0.02, hd[1] - 0.10, hd[2] + 0.40), 0.022, 0.008, "Iron")
    cube((hd[0], hd[1] - 0.005, hd[2] + 0.01), (0.06, 0.014, 0.012), "Leather", bevel=0.003, subd=0)
    sh = (-0.14, 0.0, 0.64); el = (-0.21, -0.04, 0.49); hd = (-0.20, -0.12, 0.40)                              # left arm: a cracked shield
    limb(sh, el, 0.02, 0.018, "Bone"); sphere(el, (0.026, 0.026, 0.026), "Bone", subd=0); limb(el, hd, 0.018, 0.016, "Bone")
    cyl((hd[0] - 0.03, hd[1] - 0.03, hd[2] + 0.02), 0.12, 0.025, "Wood", rot=(80, 0, 20), subd=0)
    cyl((hd[0] - 0.035, hd[1] - 0.045, hd[2] + 0.02), 0.035, 0.03, "Iron", rot=(80, 0, 20), subd=0)
    tube(smooth([(0, 0.08, 0.30), (0.02, 0.20, 0.20), (-0.04, 0.30, 0.16), (-0.10, 0.32, 0.24)]), 0.012, "Bone")   # bony tail
    out("Skeleton")

# =====================================================================================================================
# Chicken Consul: the Cavalry, a rooster eques on a proper pony
# =====================================================================================================================
if want("Cavalry"):
    sphere((0, 0.04, 0.55), (0.20, 0.38, 0.20), "Mud")                                                         # pony barrel
    sphere((0, -0.24, 0.58), (0.19, 0.17, 0.19), "Mud")                                                        # chest
    sphere((0, 0.30, 0.56), (0.19, 0.17, 0.18), "Mud")                                                         # rump
    for sx in (-1, 1):
        for sy in (-0.24, 0.28):
            limb((sx * 0.11, sy, 0.48), (sx * 0.12, sy, 0.20), 0.07, 0.05, "Mud")
            limb((sx * 0.12, sy, 0.20), (sx * 0.12, sy, 0.05), 0.045, 0.04, "Mud")
            cyl((sx * 0.12, sy, 0.03), 0.05, 0.06, "Ink", subd=0)                                              # hooves
            torus((sx * 0.12, sy, 0.09), 0.045, 0.012, "Hen")                                                  # white socks
    limb((0, -0.30, 0.66), (0, -0.44, 0.92), 0.12, 0.085, "Mud")                                               # arched neck
    Hd = (0, -0.54, 0.95)
    sphere(Hd, (0.085, 0.12, 0.09), "Mud", rot=(-30, 0, 0))
    sphere((0, -0.66, 0.89), (0.07, 0.08, 0.065), "Mud", rot=(-30, 0, 0))                                      # muzzle
    for s in (-1, 1):
        sphere((s * 0.065, -0.57, 0.99), (0.018, 0.015, 0.02), "Ink", subd=0)
        sphere((s * 0.03, -0.73, 0.88), (0.012, 0.008, 0.01), "Ink", subd=0)
        cone((s * 0.045, -0.49, 1.07), 0.025, 0.08, "Mud", rot=(-15, s * 15, 0))                               # ears
    tube([(0.06, -0.62, 0.95), (0.10, -0.40, 0.80), (0.10, -0.25, 0.80)], 0.008, "Leather")                    # bridle and reins
    tube([(-0.06, -0.62, 0.95), (-0.10, -0.40, 0.80), (-0.10, -0.25, 0.80)], 0.008, "Leather")
    for i in range(7):                                                                                         # dark mane
        t = i / 6
        sphere((0, -0.33 - 0.15 * t, 0.80 + 0.22 * t), (0.035, 0.05, 0.06), "Ink")
    tube(smooth([(0, 0.44, 0.62), (0, 0.54, 0.52), (0, 0.56, 0.32), (0.02, 0.52, 0.20)]), 0.04, "Ink")       # long tail
    shell((0, 0.04, 0.55), (0.215, 0.24, 0.215), "Body", [((0, 0, 0.56), (0, 0, 1))], thick=0.02)             # crimson saddle cloth
    torus((0, 0.04, 0.60), 0.18, 0.012, "Blanket", scale=(1, 1.15, 1))
    # the rider, a little smaller, sitting astride
    n0 = len(cc.parts)
    chicken(0.62, arms=True, crest=False)
    transform_since(n0, Matrix.Translation((0, 0.06, 0.58)))
    galea({"head": (0, 0.06 - 0.08 * 0.62, 0.58 + 0.80 * 0.62)}, 0.62)
    limb((0.20, -0.02, 0.62), (0.24, -0.20, 1.28), 0.014, 0.012, "Wood")                                       # spear held upright
    cone((0.245, -0.215, 1.33), 0.022, 0.09, "Iron", rot=(-14, 0, 0))
    cube((0.255, -0.21, 1.20), (0.004, 0.05, 0.035), "Body", rot=(-14, 0, 0), bevel=0, subd=0)                  # pennant
    out("Cavalry")

# =====================================================================================================================
# Buildings
# =====================================================================================================================
if want("Igloo"):
    D, R = (0, 0.04, 0), (0.42, 0.42, 0.36)
    shell(D, R, "Snow", [((0, 0, 0.0), (0, 0, 1))], thick=0.03)                                                # snow-block dome
    for z in (0.09, 0.18, 0.26, 0.32):                                                                         # block courses
        rr = R[0] * math.sqrt(max(0.0, 1 - (z / R[2]) ** 2)) + 0.006
        torus((D[0], D[1], z), rr, 0.007, "Ice")
    for ci, (z0, z1) in enumerate(((0.0, 0.09), (0.09, 0.18), (0.18, 0.26))):                                  # staggered seams
        for j in range(10 - ci * 2):
            a = (j + 0.5 * (ci % 2)) / (10 - ci * 2) * 2 * math.pi
            r0 = R[0] * math.sqrt(max(0.0, 1 - (z0 / R[2]) ** 2)) + 0.006
            r1 = R[0] * math.sqrt(max(0.0, 1 - (z1 / R[2]) ** 2)) + 0.006
            if -2.0 < a - 4.71 < -1.0 and False: continue
            tube([(D[0] + r0 * math.cos(a), D[1] + r0 * math.sin(a), z0), (D[0] + r1 * math.cos(a), D[1] + r1 * math.sin(a), z1)], 0.006, "Ice")
    o = cyl((0, -0.38, 0.0), 0.17, 0.30, "Snow", rot=(90, 0, 0), verts=24); cut_below(o)                       # entrance tunnel
    o = cyl((0, -0.53, 0.0), 0.11, 0.02, "Ink", rot=(90, 0, 0), verts=24, subd=0); cut_below(o)                # dark doorway
    for a in (-60, -30, 0, 30, 60):
        r = math.radians(a)
        cube((0.17 * math.sin(r), -0.53, 0.17 * math.cos(r)), (0.035, 0.02, 0.022), "Ice", rot=(0, a, 0), bevel=0.006, subd=0)   # arch of ice bricks
    cyl((0.12, 0.12, 0.36), 0.035, 0.08, "Ice", subd=0)                                                        # a little vent
    for (x, y, sx) in ((-0.38, -0.20, 0.12), (0.36, -0.28, 0.10), (0.30, 0.34, 0.14), (-0.28, 0.36, 0.11)):
        o = sphere((x, y, 0.0), (sx, sx * 0.8, sx * 0.45), "Snow"); cut_below(o)                               # snow drifts
    for i, (x, y, z) in enumerate(((0.46, -0.08, 0.04), (0.50, 0.04, 0.04), (0.48, -0.02, 0.11))):
        cube((x, y, z), (0.05, 0.05, 0.035), "Ice", rot=(0, 0, 15 * i), bevel=0.008, subd=0)                   # spare ice blocks
    limb((-0.30, -0.10, 0.02), (-0.30, -0.10, 0.62), 0.012, 0.01, "Wood")                                      # faction flag
    cube((-0.30, -0.18, 0.55), (0.004, 0.08, 0.05), "Body", bevel=0, subd=0)
    out("Igloo")

if want("Tunnel"):
    o = sphere((0, 0.10, 0.0), (0.40, 0.36, 0.28), "Earth"); cut_below(o)                                      # dug-out mound
    for (x, y, s_) in ((0.25, 0.25, 0.05), (-0.22, 0.30, 0.04), (0.05, 0.36, 0.045), (-0.30, 0.05, 0.04)):
        for t in (-0.02, 0.0, 0.02): cone((x + t, y, ell_z((0, 0.10, 0.0), (0.40, 0.36, 0.28), x + t, y) or 0.0), 0.012, s_ * 1.4, "Grass")   # grass tufts
    o = sphere((0, -0.22, 0.12), (0.14, 0.10, 0.14), "Ink"); cut_below(o)                                      # the dark mouth
    for s in (-1, 1):
        limb((s * 0.15, -0.27, 0.0), (s * 0.13, -0.27, 0.27), 0.022, 0.02, "Wood")                             # timber frame
        limb((s * 0.15, -0.26, 0.04), (s * 0.06, -0.26, 0.24), 0.012, 0.012, "Wood")
    cube((0, -0.27, 0.28), (0.18, 0.025, 0.022), "Wood", bevel=0.006, subd=0)
    tube([(0.08, -0.29, 0.28), (0.08, -0.31, 0.22)], 0.004, "Ink")                                             # a lantern on the lintel
    cyl((0.08, -0.31, 0.19), 0.025, 0.05, "Flame", subd=0)
    cyl((0.08, -0.31, 0.22), 0.03, 0.01, "Gold", subd=0)
    for s in (-1, 1): cube((s * 0.06, -0.48, 0.012), (0.008, 0.22, 0.008), "Iron", bevel=0, subd=0)            # cart rails
    for k_ in range(5): cube((0, -0.30 - k_ * 0.085, 0.006), (0.10, 0.018, 0.006), "Wood", bevel=0, subd=0)
    cube((0.0, -0.58, 0.07), (0.08, 0.06, 0.05), "Wood", bevel=0.01, subd=0)                                   # a little ore cart
    for s in (-1, 1):
        for dy in (-0.04, 0.04): cyl((s * 0.085, -0.58 + dy, 0.025), 0.022, 0.012, "Iron", rot=(0, 90, 0), subd=0)
    for i in range(4): sphere((-0.02 + 0.02 * i, -0.58, 0.12 + 0.01 * (i % 2)), (0.025, 0.025, 0.02), "Stone", subd=0)
    for (x, y, r) in ((0.30, -0.22, 0.05), (-0.32, -0.18, 0.04), (0.22, -0.42, 0.03)):
        sphere((x, y, r * 0.5), (r, r * 0.9, r * 0.7), "Stone", subd=0)
    limb((-0.24, -0.30, 0.0), (-0.20, -0.20, 0.26), 0.008, 0.008, "Wood")                                      # a pickaxe leaning on the mound
    cube((-0.20, -0.20, 0.26), (0.10, 0.012, 0.012), "Iron", rot=(0, 20, 0), bevel=0.003, subd=0)
    limb((0.28, 0.0, 0.10), (0.28, 0.0, 0.50), 0.01, 0.008, "Wood")                                            # faction pennant
    cube((0.28, -0.07, 0.45), (0.004, 0.07, 0.04), "Blanket", bevel=0, subd=0)
    out("Tunnel")

if want("FrozenHarbor"):
    o = cyl((0, 0, 0.01), 0.45, 0.02, "Water", subd=0)                                                         # a patch of open water
    for (x, y, sx, sy) in ((-0.05, 0.12, 0.20, 0.16), (-0.30, 0.20, 0.10, 0.08)):
        o = sphere((x, y, 0.02), (sx, sy, 0.06), "Ice"); cut_below(o, 0.0)                                      # ice floes
        o = sphere((x, y, 0.06), (sx * 0.9, sy * 0.9, 0.025), "Snow"); cut_below(o, 0.05)
    for k_ in range(6):                                                                                        # the pier: planks on posts
        cube((0.18, -0.30 + k_ * 0.09, 0.10), (0.11, 0.038, 0.012), "Wood", rot=(0, 0, (k_ % 2) * 3), bevel=0.004, subd=0)
    for (x, y) in ((0.08, -0.32), (0.28, -0.32), (0.08, 0.16), (0.28, 0.16)):
        limb((x, y, 0.0), (x, y, 0.13), 0.02, 0.02, "Wood")
        o = sphere((x, y, 0.14), (0.028, 0.028, 0.018), "Snow"); cut_below(o, 0.13)
    limb((0.30, 0.20, 0.0), (0.30, 0.20, 0.26), 0.028, 0.024, "Wood")                                          # mooring post with a rope to the floe
    torus((0.30, 0.20, 0.20), 0.032, 0.01, "Rope")
    tube(smooth([(0.30, 0.20, 0.20), (0.15, 0.18, 0.08), (0.10, 0.14, 0.08)]), 0.006, "Rope")
    cyl((0.22, -0.16, 0.16), 0.045, 0.08, "Wood", subd=0)                                                      # a barrel of fish
    for i in range(3):
        sphere((0.21 + 0.015 * i, -0.16, 0.21), (0.012, 0.035, 0.012), "Iron", rot=(70, 0, 30 * i), subd=0)
    limb((0.08, -0.32, 0.12), (0.08, -0.32, 0.55), 0.012, 0.01, "Wood")                                        # flag at the pier end
    cube((0.08, -0.40, 0.48), (0.004, 0.08, 0.05), "Body", bevel=0, subd=0)
    for (x, y) in ((-0.26, -0.20), (-0.18, -0.28)):
        cone((x, y, 0.0), 0.06, 0.18, "Ice")                                                                   # little ice spires
    out("FrozenHarbor")

if want("IcebergWall"):
    o = sphere((0, 0, 0.0), (0.52, 0.13, 0.08), "Snow"); cut_below(o)                                          # snow ridge along the edge
    import random as _r
    rnd = _r.Random(7)
    x = -0.46
    while x < 0.47:
        h = rnd.uniform(0.22, 0.44); w = rnd.uniform(0.05, 0.08)
        lean = rnd.uniform(-10, 10)
        bpy.ops.mesh.primitive_cone_add(vertices=5, radius1=w, radius2=w * 0.25, depth=h, location=(x, rnd.uniform(-0.03, 0.03), h / 2),
                                        rotation=(math.radians(rnd.uniform(-6, 6)), math.radians(lean), math.radians(rnd.uniform(0, 70))))
        finish(bpy.context.object, "Ice", 0)
        if rnd.random() < 0.6:
            sphere((x + math.sin(math.radians(lean)) * h * 0.45, 0, h * 0.92), (w * 0.4, w * 0.4, w * 0.25), "Snow", subd=0)
        x += w * rnd.uniform(1.1, 1.5)
    for i in range(8):
        xx = -0.42 + i * 0.12
        cube((xx, rnd.choice((-0.09, 0.09)), 0.04), (0.04, 0.03, 0.035), "Ice", rot=(0, 0, rnd.uniform(0, 60)), bevel=0.006, subd=0)   # broken chunks at the foot
    out("IcebergWall")

# =====================================================================================================================
# Tokens
# =====================================================================================================================
if want("InitiationRite"):
    cyl((0, 0, 0.025), 0.40, 0.05, "Stone", verts=8, subd=0)                                                   # octagonal dais
    torus((0, 0, 0.052), 0.33, 0.012, "Blanket")                                                                # carved ring
    for a in range(5):                                                                                         # a five-point sigil
        r0, r1 = math.radians(90 + a * 144), math.radians(90 + (a + 1) * 144)
        tube([(0.31 * math.cos(r0), 0.31 * math.sin(r0), 0.054), (0.31 * math.cos(r1), 0.31 * math.sin(r1), 0.054)], 0.008, "Blanket")
    cube((0, 0.04, 0.16), (0.20, 0.12, 0.09), "Stone", bevel=0.02, subd=0)                                     # altar slab
    cube((0, 0.04, 0.255), (0.12, 0.125, 0.006), "Body", bevel=0.003, subd=0)                                  # red runner
    cube((0, -0.088, 0.20), (0.12, 0.005, 0.06), "Body", bevel=0.002, subd=0)
    for dx in (-0.08, 0.0, 0.08): cone((dx, -0.09, 0.13), 0.018, 0.03, "Gold", rot=(180, 0, 0))                # tassels
    Sk = (0, 0.06, 0.31)
    sphere(Sk, (0.06, 0.07, 0.055), "Bone")                                                                    # goat skull on the altar
    cone((0, Sk[1] - 0.09, Sk[2] - 0.02), 0.04, 0.10, "Bone", rot=(100, 0, 0))
    for s in (-1, 1):
        sphere((s * 0.025, Sk[1] - 0.05, Sk[2] + 0.01), (0.015, 0.012, 0.015), "Ink", subd=0)
        curled_horn((s * 0.03, Sk[1] + 0.01, Sk[2] + 0.04), s, 0.05)
    for (x, y) in ((0.30, 0.20), (-0.30, 0.20), (0.30, -0.18), (-0.30, -0.18)): candle((x, y, 0.05), h=0.14, r=0.022)
    limb((-0.15, -0.04, 0.262), (0.02, -0.06, 0.262), 0.012, 0.003, "Iron")                                    # ritual dagger
    cube((-0.16, -0.04, 0.262), (0.006, 0.03, 0.006), "Gold", bevel=0, subd=0)
    out("InitiationRite")

if want("HolyRelic"):
    cyl((0, 0, 0.04), 0.30, 0.08, "Stone", verts=8, subd=0)                                                    # stone plinth
    cyl((0, 0, 0.10), 0.24, 0.04, "Stone", verts=8, subd=0)
    sphere((0, 0, 0.15), (0.22, 0.16, 0.05), "Royal")                                                          # velvet cushion
    for (x, y) in ((0.2, 0.13), (-0.2, 0.13), (0.2, -0.13), (-0.2, -0.13)):
        sphere((x, y, 0.13), (0.02, 0.02, 0.03), "Gold", subd=0)
    cube((0, 0, 0.27), (0.15, 0.09, 0.08), "Gold", bevel=0.01, subd=0)                                         # the reliquary casket
    cyl((0, 0, 0.35), 0.09, 0.30, "Gold", rot=(0, 90, 0), subd=0)                                               # arched lid
    for x in (-0.07, 0.07):
        cube((x, -0.092, 0.27), (0.04, 0.005, 0.045), "Flame", bevel=0.004, subd=0)                            # glowing windows
    cube((0, 0, 0.50), (0.012, 0.012, 0.07), "Gold", bevel=0.003, subd=0)                                      # cross on top
    cube((0, 0, 0.52), (0.04, 0.012, 0.012), "Gold", bevel=0.003, subd=0)
    torus((0, 0, 0.64), 0.07, 0.008, "Gold")                                                                   # a halo above it
    out("HolyRelic")

if want("Oil"):
    for (x, y, sx, sy) in ((0.0, -0.05, 0.28, 0.20), (0.18, -0.18, 0.12, 0.09), (-0.20, -0.12, 0.10, 0.08), (0.05, -0.26, 0.09, 0.06)):
        o = sphere((x, y, 0.0), (sx, sy, 0.03), "Tar"); cut_below(o)                                           # spreading puddle
    for (x, y, r) in ((0.08, -0.10, 0.02), (-0.06, -0.16, 0.014), (0.16, -0.06, 0.012)):
        o = sphere((x, y, 0.026), (r, r, r * 0.8), "Tar", subd=0)                                              # glossy bubbles
    B = (0.02, 0.18, 0.11)
    cyl(B, 0.11, 0.26, "Wood", rot=(90, 0, 25), verts=20, subd=1)                                              # a tipped barrel
    for dy in (-0.09, 0.0, 0.09):
        p = (B[0] - dy * math.sin(math.radians(25)), B[1] + dy * math.cos(math.radians(25)), B[2])
        torus(p, 0.112, 0.01, "Iron", rot=(90, 0, 25))
    mouth = (B[0] + 0.13 * math.sin(math.radians(25)), B[1] - 0.13 * math.cos(math.radians(25)), B[2])
    cyl(mouth, 0.085, 0.01, "Tar", rot=(90, 0, 25), subd=0)
    tube(smooth([(mouth[0], mouth[1] - 0.01, mouth[2] - 0.03), (mouth[0] + 0.01, mouth[1] - 0.06, 0.03), (mouth[0], mouth[1] - 0.10, 0.02)]), 0.03, "Tar")   # oil pouring out
    out("Oil")

if want("Seed"):
    o = sphere((0, 0, 0.0), (0.24, 0.20, 0.09), "Earth"); cut_below(o)                                         # tilled mound
    for dy in (-0.10, 0.0, 0.10):
        tube([(-0.20, dy, ell_z((0, 0, 0), (0.24, 0.20, 0.09), -0.20, dy) or 0.01), (0, dy, 0.092), (0.20, dy, ell_z((0, 0, 0), (0.24, 0.20, 0.09), 0.20, dy) or 0.01)], 0.008, "Mud")   # furrows
    sphere((0.0, -0.02, 0.10), (0.05, 0.04, 0.035), "Wood", rot=(0, 20, 0))                                    # the split seed
    tube(smooth([(0.0, -0.02, 0.12), (0.0, -0.03, 0.20), (0.02, -0.02, 0.27)]), 0.01, "Leaf")                  # sprout
    for s in (-1, 1): sphere((0.02 + s * 0.05, -0.02, 0.28), (0.05, 0.02, 0.012), "Leaf", rot=(0, s * -25, 0))
    for (x, y) in ((0.15, 0.10), (-0.16, -0.08), (0.10, -0.15)):
        sphere((x, y, 0.06), (0.02, 0.018, 0.014), "Stone", subd=0)
    limb((-0.14, 0.08, 0.03), (-0.14, 0.08, 0.26), 0.008, 0.007, "Wood")                                       # a garden marker
    cube((-0.14, 0.06, 0.24), (0.04, 0.004, 0.025), "Blanket", bevel=0.002, subd=0)
    out("Seed")

if want("Mushroom"):
    o = cyl((0, 0, 0.02), 0.24, 0.04, "Moss", subd=0)                                                          # mossy patch
    o = sphere((0, 0, 0.03), (0.24, 0.22, 0.03), "Moss"); cut_below(o)
    for (x, y, h, r, tilt) in ((0.0, 0.03, 0.26, 0.13, 0), (-0.13, -0.06, 0.16, 0.08, -12), (0.12, -0.08, 0.12, 0.065, 15)):
        limb((x, y, 0.03), (x + math.sin(math.radians(tilt)) * h * 0.3, y, h), r * 0.32, r * 0.42, "Cream")      # stems
        cx = x + math.sin(math.radians(tilt)) * h * 0.3
        o = sphere((cx, y, h), (r, r, r * 0.65), "Royal", rot=(0, tilt, 0)); cut_below(o, h - r * 0.08)          # red caps
        sphere((cx, y, h - 0.005), (r * 0.9, r * 0.9, r * 0.08), "Cream", subd=0)                               # gills
        for j in range(5):
            a = j / 5 * 2 * math.pi + x * 10
            zz = h + r * 0.65 * 0.75
            sphere((cx + r * 0.55 * math.cos(a), y + r * 0.55 * math.sin(a), zz - 0.01), (r * 0.16, r * 0.16, r * 0.07), "Bone", subd=0)   # white spots
        sphere((cx, y, h + r * 0.62), (r * 0.18, r * 0.18, r * 0.08), "Bone", subd=0)
    for (x, y) in ((0.18, 0.10), (-0.18, 0.12), (0.02, -0.18), (-0.05, 0.18)):
        for t in (-0.015, 0.015): cone((x + t, y, 0.06), 0.01, 0.06, "Grass")
    out("Mushroom")

if want("Egg"):
    o = sphere((0, 0, 0.0), (0.22, 0.20, 0.04), "Silk"); cut_below(o)                                          # a silk mat
    for a in range(0, 360, 45):
        r = math.radians(a)
        tube(smooth([(0.04 * math.cos(r), 0.04 * math.sin(r), 0.04), (0.16 * math.cos(r), 0.16 * math.sin(r), 0.03), (0.24 * math.cos(r), 0.24 * math.sin(r), 0.0)]), 0.006, "Silk")
    for (x, y, h, ang) in ((0.0, 0.04, 0.15, 0), (-0.09, -0.05, 0.12, -15), (0.09, -0.05, 0.12, 15)):
        sphere((x, y, h * 0.55 + 0.02), (h * 0.42, h * 0.42, h * 0.58), "Blanket", rot=(0, ang, 0))            # glossy eggs
        for k_ in range(2):
            tube(smooth([(x - 0.02, y - h * 0.40, h * 0.3 + 0.02 + k_ * 0.03), (x, y - h * 0.43, h * 0.55 + k_ * 0.03), (x + 0.02, y - h * 0.38, h * 0.8 + 0.02)]), 0.004, "Body")   # dark veins
    for (x, y) in ((0.02, 0.04), (-0.08, -0.05)):
        torus((x, y, 0.06), 0.06, 0.006, "Silk", rot=(70, 0, 0))                                               # silk strands wrapping them
    out("Egg")

print("done")
