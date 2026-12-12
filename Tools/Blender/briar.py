# Scripted Briared Flower miniatures (Blender 5.x, headless bpy): the Thorned Seed and the Blooming Briar.
# The Briar's six thorns are separate meshes named "Count_1".."Count_6"; the game shows one per Thorn it carries.
#   python3 briar.py <outdir> <preview.png>
import bpy, math, sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
bpy.ops.wm.read_factory_settings(use_empty=True)
import cc_common as cc
from cc_common import *
from mathutils import Vector

OUT_DIR = sys.argv[1] if len(sys.argv) > 1 else "/tmp"
OUT_PNG = sys.argv[2] if len(sys.argv) > 2 else "/tmp/briar.png"

make_materials({
    "Body":    "#C2295A",  # Briared Flower primary: petals
    "Blanket": "#5E8C31",  # secondary: vines, leaves
    "Ink":     "#2A2320",
    "Bone":    "#E8E0CC",
    "Wood":    "#8A6440",  # seed husk
    "Flame":   "#F7C948",  # pollen heart
    "Thorn":   "#8E4A2A",
    "Petal":   "#9E1F45",  # darker petal backs and tips
    "Leaf":    "#86A84E",  # lighter vine strands
})
from mathutils import Matrix

def strip(pts, sides, ups, widths, thick, mat, smooth_=True):
    """A thin curved ribbon: centre points, a sideways unit vector and an up unit vector at each, a width at each."""
    verts, faces = [], []
    n = len(pts)
    for i in range(n):
        p, sd, up = Vector(pts[i]), Vector(sides[i]), Vector(ups[i])
        w = widths[i] * 0.5
        for sw in (-1, 1):
            for su in (-1, 1):
                verts.append(tuple(p + sd * (w * sw) + up * (thick * 0.5 * su)))
    for i in range(n - 1):
        a0, b0 = 4 * i, 4 * (i + 1)
        for (u, v) in ((0, 2), (2, 3), (3, 1), (1, 0)):
            faces.append((a0 + u, a0 + v, b0 + v, b0 + u))
    faces.append((0, 1, 3, 2)); e = 4 * (n - 1); faces.append((e, e + 2, e + 3, e + 1))
    me = bpy.data.meshes.new("strip"); me.from_pydata(verts, [], faces); me.update()
    o = bpy.data.objects.new("strip", me); bpy.context.scene.collection.objects.link(o)
    return finish(o, mat, 0, smooth=smooth_)

def petal(C, M, ang, L, W, curl, mat, thick=0.014, droop=0.0, twist=0.0):
    """A pointed petal in the flower plane M (a rotation matrix: local Z is the flower's facing), at angle ang."""
    R = M @ Matrix.Rotation(ang, 3, 'Z')
    pts, sides, ups, ws = [], [], [], []
    N = 9
    for i in range(N):
        t = i / (N - 1)
        x = L * t
        z = curl * t * t - droop * t
        loc = Vector((x, 0.0, z))
        pts.append(tuple(Vector(C) + R @ loc))
        sides.append(tuple(R @ Vector((0, 1, 0))))
        ups.append(tuple(R @ Vector((-2 * curl * t / max(L, 1e-3), 0, 1)).normalized()))
        ws.append(W * (math.sin(math.pi * min(t, 0.999) ** 0.75)) + 0.003)
    return strip(pts, sides, ups, ws, thick, mat)

def flower(C, facing, n_out, n_in, L, W, out_mat="Body", in_mat="Body", stripe=True):
    """A star flower at C facing 'facing' (unit vector): an outer and an inner ring of pointed petals with yellow stripes."""
    f = Vector(facing).normalized()
    M = f.to_track_quat('Z', 'Y').to_matrix()
    for i in range(n_out):
        a = i / n_out * 2 * math.pi
        petal(C, M, a, L, W, L * 0.35, out_mat, droop=L * 0.25)
        petal(tuple(Vector(C) + f * 0.004), M, a, L * 0.98, W * 0.55, L * 0.32, "Petal", thick=0.016, droop=L * 0.27)   # darker back
    for i in range(n_in):
        a = (i + 0.5) / n_in * 2 * math.pi
        petal(tuple(Vector(C) + f * 0.02), M, a, L * 0.72, W * 0.85, L * 0.45, in_mat, droop=L * 0.05)
        if stripe:
            petal(tuple(Vector(C) + f * 0.03), M, a, L * 0.55, W * 0.32, L * 0.42, "Flame", thick=0.016, droop=L * 0.03)
    return M

def stamen(C, M, ang, L, lift, mat="Flame"):
    """A thin curling filament with a ball tip."""
    R = M @ Matrix.Rotation(ang, 3, 'Z')
    pts = [tuple(Vector(C) + R @ Vector((L * t, 0, lift * math.sin(t * 2.2)))) for t in (0, 0.25, 0.5, 0.75, 1.0)]
    tube(smooth(pts, 4), 0.007, "Wood")
    sphere(pts[-1], (0.028, 0.028, 0.028), mat)

def leaf_blade(a, b, W, mat="Blanket", tip="Petal"):
    """A long serrated leaf from a to b (a little curl), with a reddish tip."""
    A, B = Vector(a), Vector(b); d = (B - A); L = d.length; d.normalize()
    side = d.cross(Vector((0, 1, 0)))          # broad side toward the viewer
    if side.length < 1e-3: side = d.cross(Vector((0, 0, 1)))
    side.normalize(); up = side.cross(d).normalized()
    pts, sides, ups, ws = [], [], [], []
    N = 17
    for i in range(N):
        t = i / (N - 1)
        pts.append(tuple(A + d * (L * t) + up * (0.05 * L * math.sin(math.pi * t))))
        sides.append(tuple(side)); ups.append(tuple(up))
        serr = 0.86 if (i % 2 == 1 and 0.2 < t < 0.85) else 1.0          # saw-tooth edge
        ws.append(W * math.sin(math.pi * min(t, 0.999) ** 0.7) * serr + 0.004)
    strip(pts[:N - 3], sides[:N - 3], ups[:N - 3], ws[:N - 3], 0.014, mat, smooth_=False)
    strip(pts[N - 4:], sides[N - 4:], ups[N - 4:], ws[N - 4:], 0.015, tip, smooth_=False)


def smooth(pts, n=6):
    """Catmull-Rom through the points so vines bend instead of kinking."""
    P = [Vector(p) for p in pts]; P = [P[0]] + P + [P[-1]]
    out = []
    for i in range(1, len(P) - 2):
        p0, p1, p2, p3 = P[i - 1], P[i], P[i + 1], P[i + 2]
        for j in range(n):
            t = j / n
            out.append(tuple(0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t ** 3)))
    out.append(tuple(P[-2]))
    return out

def leaf(c, size, yaw, pitch=-25):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=16, ring_count=8, location=c)
    o = bpy.context.object; o.scale = (size * 0.45, size, size * 0.08)
    o.rotation_euler = (math.radians(pitch), 0, math.radians(yaw)); finish(o, "Blanket", 1)


# ======================= Thorned Sapling: a little flower face on vine legs =======================
cc.parts = []
# four curling root legs with reddish tips, splayed out
for i, a in enumerate((205, 250, 290, 335)):
    r = math.radians(a)
    pts = [(0.03 * math.cos(r), 0.03 * math.sin(r), 0.30), (0.12 * math.cos(r), 0.12 * math.sin(r), 0.18),
           (0.20 * math.cos(r), 0.20 * math.sin(r), 0.05), (0.27 * math.cos(r), 0.27 * math.sin(r), 0.02)]
    tube(smooth(pts, 4), 0.026, "Blanket")
    cone((0.29 * math.cos(r), 0.29 * math.sin(r), 0.02), 0.022, 0.07, "Petal", rot=(0, 90, a))
for i, a in enumerate((30, 150)):
    r = math.radians(a)
    tube(smooth([(0.03 * math.cos(r), 0.03 * math.sin(r), 0.30), (0.12 * math.cos(r), 0.12 * math.sin(r), 0.14), (0.22 * math.cos(r), 0.22 * math.sin(r), 0.02)], 4), 0.024, "Blanket")
    cone((0.24 * math.cos(r), 0.24 * math.sin(r), 0.02), 0.02, 0.06, "Petal", rot=(0, 90, a))
# a short braided stem
for j in range(2):
    tube(smooth([(0.025 * math.cos(t * 5 + j * 3.1), 0.025 * math.sin(t * 5 + j * 3.1), 0.28 + 0.22 * t) for t in (0, 0.25, 0.5, 0.75, 1.0)], 3), 0.03, "Blanket")
# leaf arms with serrated blades
leaf_blade((0.04, -0.02, 0.42), (0.32, -0.06, 0.50), 0.11)
leaf_blade((-0.04, -0.02, 0.42), (-0.32, -0.06, 0.40), 0.11)
# the flower head, facing forward and a little up
C = (0, -0.06, 0.66)
M = flower(C, (0, -1, 0.35), 8, 8, 0.22, 0.09)
sphere(tuple(Vector(C) + Vector((0, -1, 0.35)).normalized() * 0.03), (0.095, 0.06, 0.095), "Ink", rot=(-19, 0, 0))   # dark round face
f = Vector((0, -1, 0.35)).normalized()
for s in (-1, 1):
    sphere(tuple(Vector(C) + f * 0.085 + Vector((s * 0.038, 0, 0.015))), (0.022, 0.012, 0.03), "Flame", subd=1, rot=(-19, 0, 0))   # glowing eyes
for k, a in enumerate((25, 160, 205, 330)):
    stamen(tuple(Vector(C) + f * 0.02), M, math.radians(a), 0.22, 0.06)
SD = export_groups({"ThornedSeed": cc.parts}, os.path.join(OUT_DIR, "ThornedSeed.fbx"), decimate_over=250, ratio=0.3)[0]
SD.location.x = 10

# ======================= Blooming Briar: a towering star flower on a braided vine body =======================
cc.parts = []
# spreading root legs with reddish claw tips
for i in range(7):
    a = math.radians(-90 + (i - 3) * 34)
    a2 = a + math.radians(12 if i % 2 else -12)
    pts = [(0.06 * math.cos(a), 0.06 * math.sin(a), 0.36), (0.18 * math.cos(a), 0.18 * math.sin(a), 0.18),
           (0.32 * math.cos(a2), 0.32 * math.sin(a2), 0.05), (0.44 * math.cos(a2), 0.44 * math.sin(a2), 0.02)]
    tube(smooth(pts, 4), 0.045, "Blanket")
    leaf_blade((0.42 * math.cos(a2), 0.42 * math.sin(a2), 0.03), (0.58 * math.cos(a2), 0.58 * math.sin(a2), 0.07), 0.08, "Blanket")
for a in (60, 120):
    r = math.radians(a)
    tube(smooth([(0.05 * math.cos(r), 0.05 * math.sin(r), 0.36), (0.18 * math.cos(r), 0.18 * math.sin(r), 0.12), (0.30 * math.cos(r), 0.30 * math.sin(r), 0.02)], 4), 0.04, "Blanket")
# the braided vine trunk: five vines winding round each other
for j in range(5):
    pts = []
    for i in range(16):
        t = i / 15
        a = t * 5.5 + j * 1.257
        rad = 0.10 * (1 - 0.35 * t) + 0.02 * math.sin(t * 9 + j)
        pts.append((rad * math.cos(a), rad * math.sin(a), 0.18 + 1.02 * t))
    tube(smooth(pts, 3), 0.055 if j < 3 else 0.042, "Blanket" if j != 4 else "Leaf")
# two long vine arms that hang down to the knees and end in serrated leaf blades
for s in (-1, 1):
    pts = [(s * 0.06, -0.02, 1.08), (s * 0.24, -0.06, 1.02), (s * 0.40, -0.08, 0.84), (s * 0.46, -0.10, 0.60), (s * 0.50, -0.10, 0.44)]
    tube(smooth(pts, 4), 0.04, "Blanket")
    tube(smooth([(s * 0.06, 0.0, 1.0), (s * 0.20, -0.02, 0.92), (s * 0.34, -0.06, 0.70), (s * 0.40, -0.08, 0.52)], 4), 0.028, "Leaf")
    leaf_blade((s * 0.50, -0.10, 0.46), (s * 0.70, -0.12, 0.04), 0.16)
    leaf_blade((s * 0.40, -0.08, 0.80), (s * 0.70, -0.10, 0.62), 0.10)
# leaves sprouting from the trunk
for (z, yaw) in ((0.50, 40), (0.68, 140), (0.86, -20), (0.62, 210)):
    r = math.radians(yaw)
    leaf_blade((0.08 * math.cos(r), 0.08 * math.sin(r), z), (0.30 * math.cos(r), 0.30 * math.sin(r), z + 0.10), 0.10)
# the great bloom, facing forward and up toward the sun
C = (0, -0.06, 1.34)
facing = (0, -1, 0.55)
M = flower(C, facing, 12, 10, 0.46, 0.17)
f = Vector(facing).normalized()
M2 = M @ Matrix.Rotation(math.radians(15), 3, 'Z')
for i in range(10):                                                    # a second, tighter inner ring for the double bloom
    petal(tuple(Vector(C) + f * 0.05), M2, i / 10 * 2 * math.pi, 0.26, 0.10, 0.16, "Body", droop=0.0)
    petal(tuple(Vector(C) + f * 0.06), M2, i / 10 * 2 * math.pi, 0.18, 0.04, 0.12, "Flame", thick=0.016)
sphere(tuple(Vector(C) + f * 0.09), (0.07, 0.07, 0.04), "Flame", rot=(-29, 0, 0))                # the golden heart
sphere(tuple(Vector(C) + f * 0.13), (0.03, 0.03, 0.03), "Flame")
for i in range(12):                                                    # little stamen dots on the petals
    a = i / 12 * 2 * math.pi
    sphere(tuple(Vector(C) + M @ Vector((0.20 * math.cos(a), 0.20 * math.sin(a), 0.10))), (0.016, 0.016, 0.016), "Flame", subd=0)
for a in (40, 140, 200, 335):                                          # four long antennae with gold ball tips
    R = M @ Matrix.Rotation(math.radians(a), 3, 'Z')
    pts = [tuple(Vector(C) + R @ Vector((0.42 * t, 0, 0.20 * math.sin(t * 2.4) + 0.06))) for t in (0, 0.25, 0.5, 0.75, 1.0)]
    tube(smooth(pts, 4), 0.009, "Wood")
    sphere(pts[-1], (0.045, 0.045, 0.045), "Flame")
BR = {"BloomingBriar": cc.parts}
# six great thorns jutting from the trunk: one per Thorn the Briar carries
for i in range(6):
    cc.parts = []
    a = math.radians(30 + i * 60)
    z = 0.42 + (i % 3) * 0.19
    base = Vector((0.08 * math.cos(a), 0.08 * math.sin(a), z))
    d = Vector((math.cos(a), math.sin(a), 0.35)).normalized()
    limb(base, base + d * 0.24, 0.042, 0.004, "Thorn")
    BR["Count_%d" % (i + 1)] = cc.parts
BRx = export_groups(BR, os.path.join(OUT_DIR, "BloomingBriar.fbx"), decimate_over=400, ratio=0.4)

SD.location = (-0.95, 0.2, 0)
c2 = SD.copy(); c2.data = SD.data; bpy.context.scene.collection.objects.link(c2); c2.location = (1.0, 0.3, 0)
for o in BRx: o.location = (0.05, 0.0, 0)
render_preview(OUT_PNG, (0.3, -4.2, 2.2), (0.0, 0.1, 0.80))
print("done")
