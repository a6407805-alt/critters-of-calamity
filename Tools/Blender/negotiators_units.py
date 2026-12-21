# Scripted Shrewd Negotiators units (Blender 5.x, headless bpy), redone in the same chunky upright style as the Consul's
# chickens: the Mole (a plump velvet-grey mole in a waistcoat and bowler hat, round spectacles, pink spade hands rubbed
# together), the Shrew (a slim bookkeeper in a green eyeshade with a ledger and a quill), the Mole and Shrew duo side by
# side, and the three Snatchlings (rats in bandit masks and faction neckerchiefs): Thug, Bandit and Sapper.
# These replace the unit models from negotiators.py and ref_units.py.
#   python3 negotiators_units.py <models dir> <preview.png>
import bpy, math, sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
bpy.ops.wm.read_factory_settings(use_empty=True)
import cc_common as cc
from cc_common import *

OUT_DIR = sys.argv[1] if len(sys.argv) > 1 else "/tmp"
OUT_PNG = sys.argv[2] if len(sys.argv) > 2 else "/tmp/negotiators_units.png"

make_materials({
    "Body":    "#2E3570",  # faction primary: indigo waistcoats, neckerchiefs
    "Blanket": "#D9B26A",  # faction secondary: brass trim
    "Velvet":  "#4E4448",  # the Mole's velvet fur (charcoal with a plum warmth)
    "Mouse":   "#8C7B6A",  # the Shrew's fur
    "Cream":   "#EFE3CC",  # bellies
    "Fur":     "#D8D1C0",  # the rats' pale fur
    "Nose":    "#E79A9A",  # pink noses, hands, feet, ears, tails
    "Ink":     "#221C1A",  # eyes, masks, the bowler
    "Bone":    "#F4EEDD",  # claws, glints, pages
    "Gold":    "#D8B04A",  # spectacles, buttons, chains
    "Leather": "#6B4A2E",
    "Wood":    "#8A6440",
    "Iron":    "#9AA0A8",
    "Leaf":    "#3E9A5A",  # the Shrew's green eyeshade
    "Ember":   "#F0A030",
})

class Fig:
    """Places parts for one figure: offset, uniform scale."""
    def __init__(self, ox=0.0, oy=0.0, oz=0.0, s=1.0): self.o = (ox, oy, oz); self.s = s
    def P(self, x, y, z): return (self.o[0] + x * self.s, self.o[1] + y * self.s, self.o[2] + z * self.s)
    def R(self, *v): return tuple(a * self.s for a in v)
    def sphere(self, c, r, m, **kw): return sphere(self.P(*c), self.R(*r), m, **kw)
    def limb(self, a, b, r1, r2, m): return limb(self.P(*a), self.P(*b), r1 * self.s, r2 * self.s, m)
    def cone(self, c, r, d, m, **kw): return cone(self.P(*c), r * self.s, d * self.s, m, **kw)
    def cyl(self, c, r, d, m, **kw): return cyl(self.P(*c), r * self.s, d * self.s, m, **kw)
    def torus(self, c, R_, r, m, **kw): return torus(self.P(*c), R_ * self.s, r * self.s, m, **kw)
    def cube(self, c, r, m, **kw):
        if "bevel" in kw: kw["bevel"] = kw["bevel"] * self.s
        return cube(self.P(*c), self.R(*r), m, **kw)
    def tube(self, pts, r, m): return tube([self.P(*p) for p in pts], r * self.s, m)
    def shell(self, c, r, m, keep, thick=0.02):
        return shell(self.P(*c), self.R(*r), m, [(self.P(*co), no) for co, no in keep], thick=thick * self.s)

def front(c, r, x, z, out=0.0):
    """The y of the front (-Y) surface of an ellipsoid at (x, z), pushed out by `out`."""
    q = 1 - ((x - c[0]) / r[0]) ** 2 - ((z - c[2]) / r[2]) ** 2
    return c[1] - (r[1] + out) * math.sqrt(max(q, 0.0))

def bead_eye(f, c, r, x, z, size, glasses=False):
    """A shiny black bead eye set into the face (never sunk), with a white glint; optional round wire spectacles."""
    y = front(c, r, x, z)
    f.sphere((x, y + size * 0.35, z), (size, size * 0.8, size), "Ink", subd=1)
    f.sphere((x + size * 0.35 * (1 if x > 0 else -1), y - size * 0.35, z + size * 0.4), (size * 0.3, size * 0.15, size * 0.3), "Bone", subd=0)
    if glasses:
        f.torus((x, y - 0.02, z), size * 1.75, 0.007, "Gold", rot=(90, 0, 0))

def feet(f, xs=0.11, y=-0.05, size=1.0, claws=True):
    for sd in (-1, 1):
        f.sphere((sd * xs, y, 0.035 * size), (0.075 * size, 0.11 * size, 0.04 * size), "Nose")
        if claws:
            for k in (-1, 0, 1):
                f.cone((sd * xs + k * 0.03 * size, y - 0.10 * size, 0.03 * size), 0.012 * size, 0.04 * size, "Bone", rot=(95, 0, 0))

# ======================= the Mole =======================
def mole(f, hat=True):
    BC, BR = (0, 0.03, 0.36), (0.30, 0.27, 0.31)
    HC, HR = (0, -0.02, 0.70), (0.235, 0.22, 0.20)
    feet(f, 0.12, -0.06)
    f.sphere(BC, BR, "Velvet")                                                         # a round pear of a body
    f.sphere((0, 0.02, 0.56), (0.25, 0.23, 0.12), "Velvet")                            # shoulders blend into the head: moles have no neck
    f.sphere(HC, HR, "Velvet")                                                         # head
    # the waistcoat: an indigo band round the middle with a brass hem, two buttons and a watch chain
    f.shell(BC, (BR[0] + 0.008, BR[1] + 0.008, BR[2] + 0.008), "Body", [((0, 0, 0.17), (0, 0, 1)), ((0, 0, 0.54), (0, 0, -1))], thick=0.02)
    f.torus((0, 0.03, 0.175), 0.258, 0.012, "Blanket", scale=(1, 0.92, 1))
    for z in (0.44, 0.33):
        f.sphere((0, front(BC, BR, 0, z, 0.03), z), (0.022, 0.012, 0.022), "Gold", subd=0)
    f.tube([(-0.17, front(BC, BR, -0.17, 0.36, 0.03), 0.36), (-0.08, front(BC, BR, -0.08, 0.31, 0.035), 0.31), (0.0, front(BC, BR, 0, 0.33, 0.035), 0.33)], 0.007, "Gold")
    f.sphere((-0.18, front(BC, BR, -0.18, 0.37, 0.025), 0.37), (0.028, 0.012, 0.028), "Gold", subd=0)   # pocket watch
    # face: a short velvet snout ending in a big pink nose, a little smile, bead eyes behind round spectacles
    f.limb((0, front(HC, HR, 0, 0.66, -0.05), 0.66), (0, -0.34, 0.63), 0.075, 0.05, "Velvet")
    f.sphere((0, -0.37, 0.635), (0.058, 0.045, 0.048), "Nose")
    f.sphere((0, -0.405, 0.65), (0.02, 0.01, 0.012), "Bone", subd=0)                   # shine on the nose
    f.tube([(-0.05, -0.31, 0.585), (0, -0.325, 0.57), (0.05, -0.31, 0.585)], 0.008, "Ink")    # smile
    for sd in (-1, 1):
        bead_eye(f, HC, HR, sd * 0.085, 0.745, 0.026, glasses=True)
        f.sphere((sd * 0.13, front(HC, HR, sd * 0.13, 0.66, -0.01), 0.66), (0.045, 0.02, 0.03), "Nose", subd=0)   # rosy cheeks
    f.tube([(-0.04, front(HC, HR, -0.04, 0.75, 0.02), 0.75), (0.04, front(HC, HR, 0.04, 0.75, 0.02), 0.75)], 0.007, "Gold")   # bridge
    # arms: velvet sleeves down to big pink spade hands rubbed together in front, claws up
    for sd in (-1, 1):
        f.limb((sd * 0.26, -0.02, 0.50), (sd * 0.13, -0.28, 0.40), 0.075, 0.06, "Velvet")
        f.sphere((sd * 0.075, -0.33, 0.41), (0.07, 0.05, 0.09), "Nose", rot=(0, sd * 20, 0))
        for k in range(4):
            f.cone((sd * (0.04 + 0.025 * k), -0.35, 0.50 - 0.01 * k), 0.012, 0.05, "Bone", rot=(-10, sd * (10 - 6 * k), 0))
    f.cone((0, 0.30, 0.20), 0.04, 0.10, "Nose", rot=(-110, 0, 0))                      # a stubby tail
    if hat:                                                                            # a black bowler with an indigo band
        f.cyl((0, 0.0, 0.86), 0.21, 0.018, "Ink", rot=(-8, 0, 0))
        f.shell((0, 0.0, 0.86), (0.145, 0.145, 0.15), "Ink", [((0, 0, 0.86), (0, 0, 1))], thick=0.02)
        f.torus((0, 0.0, 0.885), 0.147, 0.022, "Body", scale=(1, 1, 0.9))
    # the black market under the respectable front: a fat cigar, a gold ring, and a long dark coat held open on
    # one side, its lining hung with smuggled watches, a vial and a knife
    f.limb((0.05, -0.33, 0.585), (0.15, -0.40, 0.57), 0.012, 0.012, "Leather")
    f.sphere((0.155, -0.405, 0.57), (0.014, 0.014, 0.014), "Ember", subd=0)
    f.torus((0.10, -0.34, 0.42), 0.02, 0.007, "Gold", rot=(90, 0, 0))
    f.shell((0.0, 0.05, 0.36), (BR[0] + 0.04, BR[1] + 0.03, BR[2] + 0.05), "Ink", [((0.06, -0.2, 0.36), (-1, -0.6, 0)), ((0, 0, 0.58), (0, 0, -1))], thick=0.02)
    f.cube((0.25, -0.20, 0.36), (0.012, 0.09, 0.15), "Body", bevel=0.005, subd=0, rot=(0, 0, -35))      # the coat's indigo lining
    for k, (z, m) in enumerate(((0.44, "Gold"), (0.37, "Gold"), (0.30, "Iron"))):
        f.sphere((0.27, -0.26 + 0.02 * k, z), (0.024, 0.01, 0.024), m, subd=0)
    f.cyl((0.24, -0.25, 0.24), 0.014, 0.05, "Leaf")                                                      # a vial

# ======================= the Shrew =======================
def shrew(f, book=True):
    BC, BR = (0, 0.03, 0.30), (0.16, 0.15, 0.22)
    HC, HR = (0, -0.03, 0.60), (0.14, 0.14, 0.13)
    feet(f, 0.075, -0.06, 0.8, claws=False)
    f.sphere(BC, BR, "Mouse")
    f.sphere((0, front(BC, BR, 0, 0.28, -0.05), 0.28), (0.10, 0.05, 0.15), "Cream")     # pale belly
    f.shell(BC, (BR[0] + 0.006, BR[1] + 0.006, BR[2] + 0.006), "Body", [((0, 0, 0.27), (0, 0, 1)), ((0, 0, 0.47), (0, 0, -1))], thick=0.015)   # waistcoat
    f.sphere((0, front(BC, BR, 0, 0.40, 0.025), 0.40), (0.016, 0.01, 0.016), "Gold", subd=0)
    f.sphere((0, -0.01, 0.48), (0.12, 0.12, 0.08), "Mouse")                            # neck
    f.sphere(HC, HR, "Mouse")
    # the long twitchy pointed snout with a pink tip and whiskers
    f.limb((0, front(HC, HR, 0, 0.58, -0.04), 0.58), (0, -0.36, 0.545), 0.06, 0.016, "Mouse")
    f.sphere((0, -0.365, 0.545), (0.022, 0.022, 0.02), "Nose")
    for sd in (-1, 1):
        bead_eye(f, HC, HR, sd * 0.07, 0.625, 0.022)
        f.sphere((sd * 0.10, 0.0, 0.73), (0.06, 0.02, 0.06), "Mouse", rot=(0, 0, sd * 15))        # big round ears
        f.sphere((sd * 0.10, -0.012, 0.73), (0.042, 0.01, 0.042), "Nose", rot=(0, 0, sd * 15))
        for k in (-1, 0, 1):
            f.limb((sd * 0.02, -0.30, 0.555), (sd * 0.13, -0.32 + k * 0.03, 0.56 + k * 0.025), 0.003, 0.002, "Ink")
    # the bookkeeper's green eyeshade: a band round the head and a visor out over the eyes
    f.torus((0, -0.03, 0.665), 0.133, 0.012, "Leaf", scale=(1, 1, 1))
    f.shell((0, -0.03, 0.665), (0.20, 0.22, 0.05), "Leaf", [((0, -0.10, 0), (0, -1, 0)), ((0, 0, 0.665), (0, 0, -1))], thick=0.012)
    # arms holding the ledger against the chest; a quill in the right hand
    for sd in (-1, 1):
        f.limb((sd * 0.14, -0.02, 0.42), (sd * 0.10, -0.17, 0.33), 0.035, 0.03, "Mouse")
        f.sphere((sd * 0.09, -0.20, 0.33), (0.03, 0.025, 0.03), "Nose", subd=0)
    if book:
        f.cube((-0.02, -0.21, 0.30), (0.09, 0.025, 0.11), "Leather", bevel=0.01, rot=(-10, 0, 0))
        f.cube((-0.02, -0.235, 0.30), (0.08, 0.004, 0.10), "Bone", bevel=0.0, subd=0, rot=(-10, 0, 0))
        f.cube((-0.02, -0.24, 0.34), (0.05, 0.003, 0.006), "Ink", bevel=0.0, subd=0, rot=(-10, 0, 0))
        f.cube((-0.02, -0.24, 0.31), (0.05, 0.003, 0.006), "Ink", bevel=0.0, subd=0, rot=(-10, 0, 0))
        f.cone((0.10, -0.22, 0.43), 0.022, 0.20, "Bone", rot=(-15, 20, 0))                       # the quill
    f.tube([(0, 0.17, 0.14), (0.05, 0.30, 0.10), (0.14, 0.38, 0.14), (0.20, 0.40, 0.24), (0.22, 0.34, 0.30)], 0.014, "Nose")   # long tail
    # the books are cooked: a fat coin purse and a key ring on the hip, a stiletto tucked in the waistcoat at the back
    f.sphere((-0.15, -0.04, 0.22), (0.05, 0.045, 0.06), "Leather")
    f.torus((-0.15, -0.04, 0.275), 0.025, 0.007, "Gold")
    f.sphere((-0.15, -0.085, 0.215), (0.016, 0.008, 0.016), "Gold", subd=0)
    f.torus((0.16, -0.03, 0.22), 0.03, 0.005, "Iron", rot=(90, 0, 90))
    f.cone((0.16, -0.035, 0.17), 0.01, 0.05, "Iron", rot=(180, 0, 0))
    f.limb((0.06, 0.17, 0.38), (0.10, 0.20, 0.52), 0.012, 0.004, "Iron")
    f.cube((0.055, 0.165, 0.37), (0.03, 0.01, 0.008), "Gold", bevel=0, subd=0)
    # one eyebrow cocked under the eyeshade
    f.limb((0.04, front(HC, HR, 0.04, 0.66, 0.01), 0.66), (0.10, front(HC, HR, 0.10, 0.675, 0.01), 0.675), 0.006, 0.005, "Ink")

# ======================= Snatchlings: rats in bandit masks =======================
def rat(f, fat=1.0):
    BC, BR = (0, 0.03, 0.30), (0.17 * fat, 0.16 * fat, 0.22)
    HC, HR = (0, -0.04, 0.58), (0.14, 0.14, 0.13)
    feet(f, 0.08, -0.06, 0.85)
    f.sphere(BC, BR, "Fur")
    f.sphere((0, front(BC, BR, 0, 0.27, -0.05), 0.27), (0.10 * fat, 0.05, 0.13), "Cream")
    f.sphere(HC, HR, "Fur")
    f.limb((0, front(HC, HR, 0, 0.555, -0.04), 0.555), (0, -0.30, 0.53), 0.065, 0.025, "Fur")
    f.sphere((0, -0.31, 0.53), (0.03, 0.025, 0.025), "Nose")
    # a black bandit mask across the eyes, tied at the back, with the eyes shining through
    f.shell(HC, (HR[0] + 0.006, HR[1] + 0.006, HR[2] + 0.006), "Ink", [((0, 0, 0.597), (0, 0, 1)), ((0, 0, 0.653), (0, 0, -1))], thick=0.012)
    for sd in (-1, 1):
        y = front(HC, HR, sd * 0.065, 0.625, 0.03)
        f.sphere((sd * 0.065, y + 0.004, 0.625), (0.024, 0.012, 0.022), "Bone", subd=0)
        f.sphere((sd * 0.065, y - 0.006, 0.622), (0.014, 0.008, 0.014), "Ink", subd=0)
        f.sphere((sd * 0.11, 0.02, 0.70), (0.06, 0.02, 0.06), "Fur", rot=(0, 0, sd * 20))          # round ears
        f.sphere((sd * 0.11, 0.008, 0.70), (0.042, 0.01, 0.042), "Nose", rot=(0, 0, sd * 20))
        for k in (-1, 1):
            f.limb((sd * 0.02, -0.26, 0.54), (sd * 0.12, -0.28, 0.54 + k * 0.02), 0.003, 0.002, "Ink")
    f.tube([(-0.02, 0.13, 0.64), (-0.06, 0.20, 0.60)], 0.012, "Ink")                     # the mask's knot tails
    f.tube([(0.02, 0.13, 0.64), (0.06, 0.20, 0.61)], 0.012, "Ink")
    # the faction neckerchief: a band and a triangle hanging in front
    f.torus((0, -0.01, 0.47), 0.125 * fat, 0.03, "Body", scale=(1, 1, 0.7))
    f.cone((0, front(BC, BR, 0, 0.42, 0.03), 0.40), 0.07, 0.12, "Body", rot=(180, 0, 0))
    f.tube([(0, 0.18, 0.14), (0.02, 0.34, 0.08), (0.10, 0.44, 0.12), (0.16, 0.48, 0.22)], 0.016, "Nose")   # tail
    hands = {}
    for sd in (-1, 1):
        sh, hd = (sd * 0.15 * fat, -0.02, 0.42), (sd * 0.19 * fat, -0.15, 0.30)
        f.limb(sh, hd, 0.04, 0.032, "Fur")
        f.sphere(hd, (0.035, 0.03, 0.035), "Nose", subd=0)
        hands[sd] = hd
    return hands

def place_on_ground(objs, x):
    for o in objs: o.location.x += x

preview = []
def build(name, fn, x):
    cc.parts = []
    fn()
    objs = export_groups({name: cc.parts}, os.path.join(OUT_DIR, name + ".fbx"), decimate_over=250, ratio=0.45)
    place_on_ground(objs, x); preview.extend(objs)
    cc.parts = []

build("Mole", lambda: mole(Fig()), -2.4)
build("Shrew", lambda: shrew(Fig(s=1.15)), -1.6)

def duo():
    mole(Fig(-0.18, 0.0))
    shrew(Fig(0.32, -0.05, 0.0, 0.85))
build("MoleAndShrew", duo, -0.6)

def thug():
    f = Fig(); h = rat(f, 1.15)
    R = h[1]
    f.limb((R[0], R[1] - 0.01, R[2] - 0.02), (R[0] + 0.02, R[1] + 0.10, R[2] + 0.36), 0.025, 0.065, "Wood")
    f.sphere((R[0] + 0.02, R[1] + 0.10, R[2] + 0.36), (0.065, 0.065, 0.065), "Wood")   # a club over the shoulder
    for k in range(5):
        a = k * 1.25
        f.cone((R[0] + 0.02 + 0.05 * math.cos(a), R[1] + 0.08, R[2] + 0.32 + 0.05 * math.sin(a)), 0.012, 0.05, "Iron", rot=(0, 90, math.degrees(a)))
    f.cube((-0.02, -0.25, 0.44), (0.04, 0.01, 0.01), "Bone", bevel=0, subd=0, rot=(0, 30, 0))        # a scar plaster
build("Thug", thug, 0.6)

def bandit():
    """A lean rat pickpocket: a wide-brimmed slouch hat, a dark cape, a stolen relic card held up in one hand
    and a swag sack over the other shoulder."""
    f = Fig(); h = rat(f, 0.95)
    R, L = h[1], h[-1]
    f.cyl((0, -0.03, 0.70), 0.22, 0.014, "Ink", rot=(-12, 0, 0))                                          # brim
    f.shell((0, -0.03, 0.70), (0.13, 0.13, 0.12), "Ink", [((0, 0, 0.70), (0, 0, 1))], thick=0.015)
    f.torus((0, -0.03, 0.725), 0.13, 0.014, "Body")
    f.shell((0, 0.06, 0.33), (0.21, 0.19, 0.30), "Ink", [((0, 0.06, 0.33), (0, 1, 0)), ((0, 0, 0.46), (0, 0, -1))], thick=0.015)   # cape
    f.cube((R[0] + 0.01, R[1] - 0.03, R[2] + 0.12), (0.05, 0.006, 0.07), "Bone", bevel=0.004, subd=0, rot=(0, 15, 0))   # a stolen card
    f.cube((R[0] + 0.01, R[1] - 0.037, R[2] + 0.12), (0.035, 0.002, 0.05), "Blanket", bevel=0, subd=0, rot=(0, 15, 0))
    f.limb(L, (L[0] - 0.02, 0.10, 0.62), 0.012, 0.012, "Fur")
    f.sphere((L[0] - 0.03, 0.18, 0.62), (0.10, 0.09, 0.11), "Leather")                                    # swag sack
    f.torus((L[0] - 0.025, 0.12, 0.66), 0.03, 0.01, "Wood")
build("Bandit", bandit, 1.4)

def sapper():
    f = Fig(); h = rat(f, 1.0)
    R, L = h[1], h[-1]
    f.shell((0, -0.04, 0.63), (0.15, 0.15, 0.14), "Leather", [((0, 0, 0.665), (0, 0, 1))], thick=0.015)   # miner's cap
    f.cyl((0, -0.17, 0.70), 0.03, 0.04, "Gold", rot=(80, 0, 0))                                         # its lamp
    f.sphere((0, -0.19, 0.703), (0.022, 0.01, 0.022), "Ember", subd=0)
    f.limb((R[0], R[1], R[2] - 0.12), (R[0], R[1], R[2] + 0.30), 0.014, 0.014, "Wood")                  # pickaxe
    f.limb((R[0] - 0.13, R[1], R[2] + 0.27), (R[0] + 0.13, R[1], R[2] + 0.27), 0.02, 0.006, "Iron")
    f.sphere((L[0] - 0.02, L[1] - 0.04, L[2]), (0.08, 0.08, 0.08), "Ink")                               # a round bomb
    f.cyl((L[0] - 0.02, L[1] - 0.04, L[2] + 0.085), 0.025, 0.025, "Iron")
    f.tube([(L[0] - 0.02, L[1] - 0.04, L[2] + 0.10), (L[0] - 0.04, L[1] - 0.05, L[2] + 0.15)], 0.006, "Bone")
    f.sphere((L[0] - 0.045, L[1] - 0.05, L[2] + 0.16), (0.02, 0.02, 0.028), "Ember", subd=0)
build("Sapper", sapper, 2.2)

render_preview(OUT_PNG, (0.0, -6.0, 1.7), (-0.1, 0.0, 0.42), size=(1600, 560), lens=36)
print("done")
