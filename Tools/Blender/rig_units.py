# Auto-rigs the unit miniatures (Blender 5.x, headless bpy) and gives them animation clips.
#   python3 rig_units.py <models dir> <out dir> [Name ...]
# Reads <models dir>/<Name>.fbx (the static sculpts made by the other scripts here), adds a small skeleton
# (Root, Hips, Chest, Head, Tail, FootL, FootR), skins every mesh to it with weights worked out from where each
# vertex sits on the figure, keys the clips below and writes <out dir>/<Name>.fbx. The game loads
# Resources/Models/Rigged/<Name> when it exists (Unity imports that folder as Legacy animation, see
# Assets/Editor/RiggedModelImporter.cs) and falls back to the static model.
#
# Clips (30 fps):  Idle (loop), Walk (loop, one step each foot), Attack, Work (loop, a chopping/digging swing),
#                  Hit, Cheer, Cast (using an ability).  The game moves the piece itself; the clips only bend the body.
import bpy, sys, math, os
from mathutils import Vector, Quaternion, Matrix

UNITS = ["BandOfTroublemakers", "BloomingBriar", "Capybara", "CapybaraTrader", "CarnivorousQueen", "ChrysalisPupa",
         "Crusader", "CurlyTail", "EmperorPenguin", "Ensnared", "Faust", "Goat", "HornedBeast", "KingOfTheMillions",
         "Larvae", "LordOfWar", "Millions", "Necromouser", "Penguin", "Pilgrim", "PlatyPope", "Pyromaniac",
         "Riverkeeper", "SerpentineSovereign", "Skeleton", "Squirrel", "Tanuki", "TheBloat", "TheBrute", "TheMidian",
         "TheVanguard", "ThornedSeed", "Warband",
         "KaiserRolls", "Legionary", "Centurion", "Archer", "Cavalry", "Bombard", "Consul", "Cockatrice", "Frog", "ToadAlchemist", "Mole", "Shrew", "MoleAndShrew", "Thug", "Bodyguard", "Sapper"]
# Figures with no legs to step with (seeds, cocoons, grubs): they hop and sway but keep their base planted.
NO_FEET = {"ChrysalisPupa", "Ensnared", "ThornedSeed", "Larvae", "BloomingBriar", "SerpentineSovereign"}

def smooth(e0, e1, x):
    if e0 == e1: return 1.0 if x >= e1 else 0.0
    t = max(0.0, min(1.0, (x - e0) / (e1 - e0)))
    return t * t * (3 - 2 * t)

def rig(src, dst, name):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=src)
    meshes = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    for o in bpy.context.scene.objects:
        if o.type != 'MESH': bpy.data.objects.remove(o)
    bpy.ops.object.select_all(action='DESELECT')
    for o in meshes: o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    main = [o for o in meshes if not o.name.startswith(("Gear_", "Count_"))] or meshes
    pts = [v.co.copy() for o in main for v in o.data.vertices]
    mn = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    mx = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    H = mx.z - mn.z; W = max(mx.x - mn.x, 0.01)
    floor = mn.z
    low = [p for p in pts if p.z < floor + 0.35 * H] or pts
    cx = sum(p.x for p in low) / len(low); cy = sum(p.y for p in low) / len(low)   # where the body stands
    top = [p for p in pts if p.z > floor + 0.72 * H]
    head = Vector((sum(p.x for p in top) / len(top), sum(p.y for p in top) / len(top), sum(p.z for p in top) / len(top)))
    back = mx.y - cy                         # how far the figure reaches behind its body (tails)
    has_tail = back > 0.32 * H
    feet = name not in NO_FEET
    foot_pts = [p for p in pts if p.z < floor + 0.14 * H]
    fy = sum(p.y for p in foot_pts) / len(foot_pts) if foot_pts else cy
    fx = max((abs(p.x - cx) for p in foot_pts), default=0.2 * W) * 0.6

    # ---- skeleton
    arm = bpy.data.armatures.new("Rig"); rigobj = bpy.data.objects.new("Rig", arm)
    bpy.context.scene.collection.objects.link(rigobj)
    bpy.context.view_layer.objects.active = rigobj
    bpy.ops.object.mode_set(mode='EDIT')
    def bone(n, h, t, parent=None):
        b = arm.edit_bones.new(n); b.head = h; b.tail = t; b.roll = 0
        if parent: b.parent = arm.edit_bones[parent]
        return b
    bone("Root", (cx, cy, floor), (cx, cy, floor + 0.12 * H))
    bone("Hips", (cx, cy, floor + 0.22 * H), (cx, cy, floor + 0.48 * H), "Root")
    chest_top = Vector((head.x, head.y, floor + 0.66 * H))
    bone("Chest", (cx, cy, floor + 0.48 * H), chest_top, "Hips")
    bone("Head", chest_top, (head.x, head.y, mx.z + 0.01), "Chest")
    if has_tail:
        bone("Tail", (cx, cy + 0.3 * back, floor + 0.3 * H), (cx, mx.y, floor + 0.55 * H), "Hips")
    if feet:
        bone("FootL", (cx + fx, fy, floor), (cx + fx, fy, floor + 0.12 * H), "Root")
        bone("FootR", (cx - fx, fy, floor), (cx - fx, fy, floor + 0.12 * H), "Root")
    bpy.ops.object.mode_set(mode='OBJECT')

    # ---- skin weights from position
    for o in meshes:
        groups = {n: o.vertex_groups.new(name=n) for n in arm.bones.keys()}
        for v in o.data.vertices:
            p = v.co; h = (p.z - floor) / H
            w = {}
            foot = 0.0
            if feet:
                foot = smooth(0.17, 0.05, h) * smooth(0.04 * W, 0.2 * W, abs(p.x - cx))
                if foot > 0: w["FootL" if p.x > cx else "FootR"] = foot
            tail = 0.0
            if has_tail:
                tail = smooth(cy + 0.25 * back, cy + 0.6 * back, p.y) * smooth(0.08, 0.2, h) * (1 - foot)
                if tail > 0: w["Tail"] = tail
            r = max(0.0, 1 - foot - tail)
            up = smooth(0.38, 0.56, h); hd = smooth(0.62, 0.78, h)
            w["Hips"] = r * (1 - up)
            w["Chest"] = r * up * (1 - hd)
            w["Head"] = r * hd
            if h < 0.06 and not feet:                     # planted figures keep their base on the root
                w = {"Root": 1.0}
            for n, x in w.items():
                if x > 0.001: groups[n].add([v.index], x, 'REPLACE')
        mod = o.modifiers.new("Armature", 'ARMATURE'); mod.object = rigobj
        o.parent = rigobj

    # ---- clips
    pose = rigobj.pose.bones
    rigobj.animation_data_create()
    bm = {b.name: b.matrix_local.to_3x3() for b in arm.bones}
    def rot(bn, f, axis, deg):
        if bn not in pose: return
        pb = pose[bn]; pb.rotation_mode = 'QUATERNION'
        local = (bm[bn].inverted() @ Vector(axis)).normalized()
        pb.rotation_quaternion = Quaternion(local, math.radians(deg))
        pb.keyframe_insert("rotation_quaternion", frame=f)
    def loc(bn, f, d):
        if bn not in pose: return
        pb = pose[bn]
        pb.location = bm[bn].inverted() @ (Vector(d) * H)
        pb.keyframe_insert("location", frame=f)
    def rest(f, bones=None):
        for bn in (bones or pose.keys()):
            rot(bn, f, (1, 0, 0), 0); loc(bn, f, (0, 0, 0))
    def scl(bn, f, s):
        if bn not in pose: return
        pose[bn].scale = s; pose[bn].keyframe_insert("scale", frame=f)
    X, Y, Z = (1, 0, 0), (0, 1, 0), (0, 0, 1)     # +X rotation leans forward (the figures face -Y)
    # Long, low animals (capybaras, the Horned Beast) carry their head out front, so a forward lean swings it
    # into the ground: they lean less.
    amp = max(0.35, min(1.0, 1.6 - 0.75 * (mx.y - mn.y) / H))
    _rot = rot
    def rot(bn, f, axis, deg):
        _rot(bn, f, axis, deg * amp if axis == (1, 0, 0) and bn in ("Chest", "Head") else deg)
    def clip(n, frames, build, cyclic):
        act = bpy.data.actions.new(n); rigobj.animation_data.action = act
        for pb in pose:
            pb.rotation_mode = 'QUATERNION'; pb.rotation_quaternion = (1, 0, 0, 0); pb.location = (0, 0, 0); pb.scale = (1, 1, 1)
        rest(0); rest(frames)
        for bn in pose.keys(): scl(bn, 0, (1, 1, 1)); scl(bn, frames, (1, 1, 1))
        build()
        act.use_fake_user = True
        act.frame_range = (0, frames)
        return act

    def idle():
        rot("Chest", 30, X, 3); rot("Head", 15, Z, 4); rot("Head", 45, Z, -4)
        rot("Tail", 20, Z, 10); rot("Tail", 40, Z, -10)
        scl("Hips", 30, (1.02, 1.02, 0.98))
    def walk():
        for f, s in ((4, 1), (12, -1)):            # a step with each foot, waddling side to side
            foot = "FootL" if s > 0 else "FootR"; other = "FootR" if s > 0 else "FootL"
            loc(foot, f, (0, -0.05, 0.10)); loc(other, f, (0, 0.03, 0))
            rot("Hips", f, Y, 7 * s); rot("Chest", f, Y, -4 * s); rot("Head", f, X, 6)
            rot("Tail", f, Z, 16 * s)
        for f in (0, 8, 16):
            loc("FootL", f, (0, 0, 0)); loc("FootR", f, (0, 0, 0)); rot("Hips", f, Y, 0); rot("Head", f, X, -2)
            scl("Hips", f, (1.04, 1.04, 0.95))
        scl("Hips", 4, (0.97, 0.97, 1.04)); scl("Hips", 12, (0.97, 0.97, 1.04))
        rot("Chest", 8, X, 5); rot("Chest", 0, X, 5); rot("Chest", 16, X, 5)
    def attack():
        rot("Chest", 7, X, -16); rot("Head", 7, X, -10); loc("Hips", 7, (0, 0.06, 0)); scl("Hips", 7, (1.05, 1.05, 0.92))
        rot("Chest", 11, X, 32); rot("Head", 11, X, 14); loc("Hips", 11, (0, -0.16, 0.03)); scl("Hips", 11, (0.94, 0.94, 1.08))
        rot("Tail", 7, X, -20); rot("Tail", 11, X, 25)
        rot("Chest", 16, X, 6); loc("Hips", 16, (0, -0.04, 0))
    def work():
        rot("Chest", 8, X, -18); rot("Head", 8, X, -12); scl("Hips", 8, (0.97, 0.97, 1.05))
        rot("Chest", 12, X, 34); rot("Head", 12, X, 18); scl("Hips", 12, (1.06, 1.06, 0.9))
        loc("Hips", 12, (0, -0.05, -0.03)); loc("Hips", 8, (0, 0.02, 0))
        rot("Chest", 17, X, 26); rot("Tail", 8, Z, -12); rot("Tail", 13, Z, 12)
    def hit():
        rot("Chest", 3, X, -26); rot("Head", 3, X, -18); loc("Hips", 3, (0, 0.08, 0)); scl("Hips", 3, (1.1, 1.1, 0.85))
        rot("Chest", 7, X, -10); rot("Chest", 7, Y, 8); scl("Hips", 7, (0.96, 0.96, 1.04))
    def cheer():
        for f, s in ((5, 1), (10, -1), (15, 1), (20, -1)):
            loc("Hips", f, (0, 0, 0.10 if s > 0 else 0)); scl("Hips", f, (0.95, 0.95, 1.08) if s > 0 else (1.06, 1.06, 0.92))
            rot("Head", f, Z, 8 * s); rot("Tail", f, Z, 22 * s); rot("Chest", f, X, -8 if s > 0 else 2)
    def cast():
        # wind up (rear back, swell), then thrust the power out toward the target, then settle
        rot("Chest", 8, X, -22); rot("Head", 8, X, -16); loc("Hips", 8, (0, 0.05, 0.04)); scl("Hips", 8, (0.95, 0.95, 1.10))
        scl("Chest", 8, (1.08, 1.08, 1.08)); rot("Tail", 8, X, -25); loc("FootL", 8, (0, 0, 0.03)); loc("FootR", 8, (0, 0, 0.03))
        rot("Chest", 13, X, 24); rot("Head", 13, X, 10); loc("Hips", 13, (0, -0.10, 0.0)); scl("Hips", 13, (1.06, 1.06, 0.92))
        scl("Chest", 13, (1.0, 1.0, 1.0)); rot("Tail", 13, X, 20); loc("FootL", 13, (0, 0, 0)); loc("FootR", 13, (0, 0, 0))
        rot("Chest", 19, X, 8); rot("Head", 19, Z, 6); loc("Hips", 19, (0, -0.03, 0))
    acts = [clip("Idle", 60, idle, True), clip("Walk", 16, walk, True), clip("Attack", 20, attack, False),
            clip("Work", 24, work, True), clip("Hit", 12, hit, False), clip("Cheer", 24, cheer, False),
            clip("Cast", 26, cast, False)]
    rigobj.animation_data.action = acts[0]
    bpy.context.scene.render.fps = 30

    bpy.ops.object.select_all(action='DESELECT')
    rigobj.select_set(True)
    for o in meshes: o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=dst, use_selection=True, object_types={'ARMATURE', 'MESH'},
                             apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
                             mesh_smooth_type='FACE', path_mode='STRIP', add_leaf_bones=False, use_armature_deform_only=True,
                             bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
                             bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0)
    return rigobj, meshes, acts

if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:]
    src_dir, out_dir = argv[0], argv[1]
    names = argv[2:] or UNITS
    os.makedirs(out_dir, exist_ok=True)
    for n in names:
        rig(os.path.join(src_dir, n + ".fbx"), os.path.join(out_dir, n + ".fbx"), n)
        print("rigged", n)
