# Remodels four older miniatures in the chunky, expressive style of the Consul's chickens, the Frogs and the Mole and
# Shrew (Blender 5.x, headless bpy): the Tanuki, A Band of Troublemakers, the Emperor Penguin and the Squirrel.
# These replace the models from tanuki.py, glacier.py (the Emperor) and squirrels.py (the basic Squirrel).
#   python3 remodel_four.py <models dir> <preview.png>
import bpy, math, sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
bpy.ops.wm.read_factory_settings(use_empty=True)
import cc_common as cc
from cc_common import *

OUT_DIR = sys.argv[1] if len(sys.argv) > 1 else "/tmp"
OUT_PNG = sys.argv[2] if len(sys.argv) > 2 else "/tmp/remodel_four.png"

make_materials({
    "Body":    "#B07A3A",  # faction primary (the game recolours it): tanuki brown, squirrel orange, penguin navy
    "Blanket": "#F2C94C",  # faction secondary: scarves, the cape, drum cords
    "Cream":   "#E6D9B0",  # muzzles, bellies, cheek ruffs
    "Ink":     "#221C1A",  # masks, legs, eyes, noses
    "Bone":    "#F4EEDD",  # eye whites, glints, teeth, drum skin
    "Nose":    "#E79A9A",  # pink noses and cheeks
    "Gold":    "#E0B040",  # coins, the crown band, the penguin's ear patches
    "Leaf":    "#5E9E4B",
    "Wood":    "#8A6440",
    "Leather": "#6B4A2E",
    "Rope":    "#E5D5B5",
    "Snow":    "#F3F6F8",  # the penguin's white front, ermine
    "Ice":     "#BFE3F2",  # the ice crown and scepter
    "Carrot":  "#F08A2C",  # the penguin's feet and beak stripe
    "Ember":   "#F0A030",
    "Flame":   "#FFD24A",
    "Hell":    "#B23A2A",  # match heads, firecrackers
})

class Fig:
    """Places parts for one figure: offset, uniform scale, and a turn about the vertical axis (degrees)."""
    def __init__(self, ox=0.0, oy=0.0, oz=0.0, s=1.0, turn=0.0):
        self.o = (ox, oy, oz); self.s = s; self.t = math.radians(turn)
    def P(self, x, y, z):
        c, sn = math.cos(self.t), math.sin(self.t)
        x, y = x * c - y * sn, x * sn + y * c
        return (self.o[0] + x * self.s, self.o[1] + y * self.s, self.o[2] + z * self.s)
    def R(self, *v): return tuple(a * self.s for a in v)
    def rot(self, r): return (r[0], r[1], r[2] + math.degrees(self.t))
    def sphere(self, c, r, m, rot=(0, 0, 0), **kw): return sphere(self.P(*c), self.R(*r), m, rot=self.rot(rot), **kw)
    def limb(self, a, b, r1, r2, m): return limb(self.P(*a), self.P(*b), r1 * self.s, r2 * self.s, m)
    def cone(self, c, r, d, m, rot=(0, 0, 0)): return cone(self.P(*c), r * self.s, d * self.s, m, rot=self.rot(rot))
    def cyl(self, c, r, d, m, rot=(0, 0, 0), **kw): return cyl(self.P(*c), r * self.s, d * self.s, m, rot=self.rot(rot), **kw)
    def torus(self, c, R_, r, m, rot=(0, 0, 0), **kw): return torus(self.P(*c), R_ * self.s, r * self.s, m, rot=self.rot(rot), **kw)
    def cube(self, c, r, m, rot=(0, 0, 0), **kw):
        if "bevel" in kw: kw["bevel"] = kw["bevel"] * self.s
        return cube(self.P(*c), self.R(*r), m, rot=self.rot(rot), **kw)
    def tube(self, pts, r, m): return tube([self.P(*p) for p in pts], r * self.s, m)

def front(c, r, x, z, out=0.0):
    """The y of the front (-Y) surface of an ellipsoid at (x, z), pushed out by `out`."""
    q = 1 - ((x - c[0]) / r[0]) ** 2 - ((z - c[2]) / r[2]) ** 2
    return c[1] - (r[1] + out) * math.sqrt(max(q, 0.0))

def eye(f, c, r, x, z, size, white=False):
    """A shiny bead eye set into the face with a glint; `white` rings it with an eye-white so it reads on dark fur."""
    y = front(c, r, x, z)
    if white: f.sphere((x, y + size * 0.2, z), (size * 1.35, size * 0.7, size * 1.35), "Bone", subd=1)
    f.sphere((x, y - (size * 0.25 if white else -size * 0.35), z), (size, size * 0.8, size), "Ink", subd=1)
    f.sphere((x + size * 0.35 * (1 if x > 0 else -1), y - size * (0.9 if white else 0.35), z + size * 0.4), (size * 0.32, size * 0.15, size * 0.32), "Bone", subd=0)

# ======================= the Tanuki =======================
def tanuki(f, arms="coin", leaf=True, scarf=True, pouch=True):
    BC, BR = (0, 0.03, 0.36), (0.29, 0.27, 0.30)
    HC, HR = (0, -0.03, 0.73), (0.215, 0.20, 0.18)
    for sd in (-1, 1):                                                                    # stubby dark legs and feet
        f.sphere((sd * 0.13, -0.02, 0.10), (0.10, 0.11, 0.10), "Ink")
        f.sphere((sd * 0.13, -0.10, 0.035), (0.085, 0.11, 0.04), "Ink")
    f.sphere(BC, BR, "Body")                                                              # a round barrel of a body
    f.sphere((0, front(BC, BR, 0, 0.33, -0.07), 0.33), (0.20, 0.08, 0.21), "Cream")       # pale belly
    f.sphere((0, 0.0, 0.58), (0.23, 0.21, 0.10), "Body")                                  # shoulders into the head
    f.sphere(HC, HR, "Body")                                                              # head
    for sd in (-1, 1):
        f.sphere((sd * 0.165, -0.06, 0.645), (0.085, 0.08, 0.07), "Cream", rot=(0, sd * 20, 0))   # cheek ruffs
        f.sphere((sd * 0.15, 0.0, 0.875), (0.068, 0.04, 0.065), "Ink")                    # round ears
        f.sphere((sd * 0.15, -0.025, 0.87), (0.038, 0.02, 0.038), "Cream", subd=0)
        # the bandit mask: a dark band sloping down round each eye, a white-ringed bead eye inside it
        f.sphere((sd * 0.085, front(HC, HR, sd * 0.085, 0.735, -0.02), 0.735), (0.078, 0.035, 0.058), "Ink", rot=(0, sd * -22, 0))
        eye(f, HC, HR, sd * 0.082, 0.745, 0.022, white=True)
        f.sphere((sd * 0.145, front(HC, HR, sd * 0.145, 0.66, -0.012), 0.66), (0.035, 0.016, 0.024), "Nose", subd=0)   # rosy cheeks
    f.sphere((0, front(HC, HR, 0, 0.80, -0.02), 0.80), (0.05, 0.03, 0.05), "Cream", subd=0)   # pale blaze between the eyes
    f.sphere((0, front(HC, HR, 0, 0.665, -0.03), 0.665), (0.085, 0.07, 0.06), "Cream")    # muzzle
    f.sphere((0, front(HC, HR, 0, 0.67, 0.06), 0.68), (0.034, 0.024, 0.024), "Ink", subd=0)   # nose
    f.sphere((0.01, front(HC, HR, 0, 0.67, 0.075), 0.69), (0.01, 0.005, 0.008), "Bone", subd=0)
    f.tube([(-0.04, front(HC, HR, -0.04, 0.635, 0.035), 0.635), (0, front(HC, HR, 0, 0.62, 0.04), 0.625), (0.04, front(HC, HR, 0.04, 0.635, 0.035), 0.635)], 0.007, "Ink")   # grin
    if leaf:                                                                              # the shapeshifter's leaf on its head
        f.sphere((0.02, -0.02, 0.93), (0.10, 0.045, 0.012), "Leaf", rot=(10, -15, 25))
        f.limb((-0.06, -0.02, 0.91), (-0.10, -0.02, 0.90), 0.006, 0.004, "Wood")
        f.tube([(0.10, -0.03, 0.95), (0.02, -0.025, 0.935), (-0.06, -0.02, 0.92)], 0.004, "Ink")
    if scarf:
        f.torus((0, -0.01, 0.56), 0.21, 0.035, "Blanket", scale=(1, 0.95, 0.8))
        f.limb((0.09, -0.18, 0.55), (0.13, -0.22, 0.42), 0.035, 0.03, "Blanket")
        f.cube((0.135, -0.225, 0.40), (0.04, 0.012, 0.02), "Blanket", bevel=0.01, subd=0, rot=(0, -15, 0))
    # the bushy ringed tail curling out behind
    tail = [(0.0, 0.27, 0.20, 0.10), (0.06, 0.36, 0.22, 0.115), (0.12, 0.44, 0.27, 0.12), (0.16, 0.50, 0.35, 0.11), (0.17, 0.53, 0.44, 0.09)]
    for i, (x, y, z, r) in enumerate(tail):
        f.sphere((x, y, z), (r, r, r), "Ink" if i in (1, 3) or i == len(tail) - 1 else "Body")
    if pouch:                                                                             # a coin pouch on a belt
        f.torus((0, 0.03, 0.25), 0.285, 0.014, "Leather", scale=(1, 0.94, 1))
        f.sphere((-0.24, front(BC, BR, -0.24, 0.24, 0.0) + 0.05, 0.22), (0.06, 0.05, 0.07), "Leather")
        f.torus((-0.24, front(BC, BR, -0.24, 0.24, 0.0) + 0.05, 0.27), 0.03, 0.008, "Rope")
        f.sphere((-0.24, front(BC, BR, -0.24, 0.24, 0.0) + 0.03, 0.30), (0.025, 0.01, 0.025), "Gold", subd=0)
    hands = {}
    for sd in (-1, 1):
        sh = (sd * 0.24, -0.04, 0.50)
        if arms == "coin" and sd == 1: hd = (0.10, -0.31, 0.50)          # holding up an Anankian coin
        elif arms == "coin": hd = (-0.18, -0.22, 0.32)
        elif arms == "drum": hd = (sd * 0.26, -0.22, 0.62)               # sticks raised over the drum
        elif arms == "wave" and sd == 1: hd = (0.28, -0.10, 0.82)        # waving overhead
        else: hd = (sd * 0.20, -0.24, 0.36)
        f.limb(sh, hd, 0.065, 0.05, "Ink")
        f.sphere(hd, (0.055, 0.05, 0.055), "Ink")
        hands[sd] = hd
    if arms == "coin":
        h = hands[1]
        f.cyl((h[0] - 0.01, h[1] - 0.05, h[2] + 0.06), 0.065, 0.018, "Gold", rot=(90, 0, 0), verts=24)
        f.cube((h[0] - 0.01, h[1] - 0.062, h[2] + 0.06), (0.016, 0.004, 0.016), "Ink", bevel=0, subd=0)   # the square hole
        f.torus((h[0] - 0.01, h[1] - 0.06, h[2] + 0.06), 0.052, 0.006, "Gold", rot=(90, 0, 0))
    return hands

def build_tanuki():
    tanuki(Fig())

def build_band():
    # the big drummer, a taiko drum slung in front, both sticks up
    f = Fig(0.0, 0.05, 0.0, 1.12)
    h = tanuki(f, arms="drum", leaf=False, pouch=False)
    f.cyl((0, -0.40, 0.36), 0.17, 0.22, "Wood", rot=(90, 0, 0), verts=28)
    for yy in (-0.29, -0.51):
        f.cyl((0, yy, 0.36), 0.175, 0.01, "Bone", rot=(90, 0, 0), verts=28)
        f.torus((0, yy, 0.36), 0.172, 0.012, "Blanket", rot=(90, 0, 0))
    f.sphere((0, -0.515, 0.36), (0.06, 0.004, 0.06), "Hell", subd=0)                     # the tomoe mark
    f.tube([(-0.17, -0.40, 0.42), (-0.23, -0.20, 0.55), (0.0, -0.02, 0.60), (0.23, -0.20, 0.55), (0.17, -0.40, 0.42)], 0.012, "Blanket")
    for sd in (-1, 1):
        hd = h[sd]
        f.limb(hd, (hd[0] - sd * 0.05, hd[1] - 0.08, hd[2] + 0.16), 0.012, 0.012, "Wood")
        f.sphere((hd[0] - sd * 0.05, hd[1] - 0.08, hd[2] + 0.17), (0.03, 0.03, 0.03), "Bone", subd=0)
    # a little one riding on its head, waving the leaf
    s = Fig(0.0, 0.06, 0.86, 0.48)
    tanuki(s, arms="wave", leaf=True, scarf=True, pouch=False)
    # another at its side with a lit firecracker
    g = Fig(0.38, -0.12, 0.0, 0.55, turn=-20)
    gh = tanuki(g, arms="rest", leaf=True, scarf=False, pouch=False)
    hd = gh[1]
    g.cyl((hd[0], hd[1] - 0.05, hd[2] + 0.08), 0.035, 0.16, "Hell", verts=14)
    g.tube([(hd[0], hd[1] - 0.05, hd[2] + 0.16), (hd[0] + 0.03, hd[1] - 0.06, hd[2] + 0.22)], 0.006, "Rope")
    g.sphere((hd[0] + 0.035, hd[1] - 0.06, hd[2] + 0.235), (0.03, 0.03, 0.04), "Flame", subd=0)

# ======================= the Emperor Penguin =======================
def build_emperor():
    """The Emperor: the same round face as the basic Penguin (white face, bead eyes, short beak), only bigger and fatter,
    with the yellow ear patches, a golden bib, an ermine-trimmed cape, an ice crown and an ice scepter."""
    f = Fig()
    BC, BR = (0, 0.02, 0.47), (0.40, 0.36, 0.45)
    HC, HR = (0, -0.01, 0.98), (0.22, 0.21, 0.19)
    for sd in (-1, 1):
        f.sphere((sd * 0.14, -0.16, 0.03), (0.11, 0.14, 0.035), "Carrot")
        for k in (-1, 0, 1):
            f.sphere((sd * 0.14 + k * 0.05, -0.29, 0.03), (0.032, 0.04, 0.025), "Carrot", subd=0)
    # the royal cape hanging behind, ermine trim at the shoulders
    f.sphere((0, 0.12, 0.50), (0.43, 0.30, 0.46), "Blanket")
    f.torus((0, 0.0, 0.84), 0.26, 0.055, "Snow", scale=(1, 0.95, 0.75))
    for k in range(8):
        a = math.radians(-160 + k * 46)
        f.sphere((0.30 * math.cos(a), 0.29 * math.sin(a), 0.855), (0.015, 0.015, 0.028), "Ink", subd=0)
    f.sphere(BC, BR, "Body")                                                             # a round, fat body
    f.sphere((0, front(BC, BR, 0, 0.44, -0.10), 0.44), (0.31, 0.14, 0.37), "Snow")      # big white belly
    f.sphere((0, front(BC, BR, 0, 0.76, -0.07), 0.76), (0.20, 0.07, 0.08), "Gold")      # the golden bib under the chin
    f.sphere(HC, HR, "Body")
    # the basic Penguin's face, scaled up: a white face, bead eyes with glints, a short orange beak
    f.sphere((0, front(HC, HR, 0, 0.965, -0.08), 0.965), (0.15, 0.09, 0.13), "Snow")
    for sd in (-1, 1):
        f.sphere((sd * 0.17, -0.05, 0.90), (0.06, 0.05, 0.08), "Gold", rot=(0, sd * -25, 0))   # yellow ear patches
        f.sphere((sd * 0.072, front(HC, HR, sd * 0.072, 1.01, 0.005), 1.01), (0.030, 0.018, 0.034), "Ink", subd=0)   # bead eyes
        f.sphere((sd * 0.064, front(HC, HR, sd * 0.064, 1.022, 0.02), 1.022), (0.010, 0.006, 0.010), "Snow", subd=0) # glints
    f.cone((0, front(HC, HR, 0, 0.955, 0.04), 0.955), 0.048, 0.12, "Carrot", rot=(90, 0, 0))   # short beak
    # the ice crown: a gold band with crystal spikes
    f.torus((0, -0.01, 1.13), 0.15, 0.024, "Gold")
    for k in range(7):
        a = math.radians(-90 + (k - 3) * 30)
        h = 0.12 if k == 3 else 0.09 if k in (2, 4) else 0.065
        f.cone((0.15 * math.cos(a), -0.01 + 0.15 * math.sin(a), 1.15 + h / 2), 0.027, h, "Ice")
    f.sphere((0, -0.16, 1.13), (0.024, 0.013, 0.024), "Ice", subd=0)
    # stubby flippers: the left one on the hip, the right one holding the ice scepter
    f.sphere((-0.40, -0.02, 0.50), (0.07, 0.13, 0.24), "Body", rot=(0, -22, 0))
    f.sphere((0.39, -0.10, 0.56), (0.07, 0.13, 0.22), "Body", rot=(-35, 22, 0))
    f.limb((0.46, -0.24, 0.06), (0.46, -0.24, 1.02), 0.017, 0.017, "Ice")
    f.cone((0.46, -0.24, 1.10), 0.055, 0.16, "Ice")
    f.cone((0.46, -0.24, 0.98), 0.055, 0.10, "Ice", rot=(180, 0, 0))
    f.torus((0.46, -0.24, 0.76), 0.026, 0.011, "Gold")
    f.tube([(0, 0.34, 0.10), (0, 0.41, 0.03)], 0.045, "Body")                             # tail nub

# ======================= the Squirrel =======================
def build_squirrel():
    f = Fig()
    BC, BR = (0, 0.03, 0.32), (0.20, 0.18, 0.25)
    HC, HR = (0, -0.04, 0.66), (0.165, 0.155, 0.145)
    for sd in (-1, 1):
        f.sphere((sd * 0.10, -0.02, 0.10), (0.085, 0.10, 0.09), "Body")                 # haunches
        f.sphere((sd * 0.10, -0.12, 0.03), (0.055, 0.10, 0.03), "Body")
    # the bushy tail: a fat curve rising up the back
    # (shorter than it used to be: it rises behind the back and flicks out, well below the ears, never over the head)
    tail = [(0.22, 0.10, 0.11), (0.33, 0.20, 0.14), (0.41, 0.35, 0.16), (0.44, 0.50, 0.16), (0.42, 0.62, 0.14), (0.37, 0.70, 0.11)]
    for i, (y, z, r) in enumerate(tail):
        nxt = tail[min(i + 1, len(tail) - 1)]; prv = tail[max(i - 1, 0)]
        ang = math.degrees(math.atan2(nxt[1] - prv[1], nxt[0] - prv[0]))
        f.sphere((0, y, z), (r * 1.25, r * 1.15, r * 0.95), "Body", rot=(90 - ang, 0, 0))
    for i, (y, z, r) in enumerate(tail[1:-2]):                                           # fluffy wisps on the outside of the curl
        for sd in (-1, 0, 1):
            f.cone((sd * r * 0.7, y + r * 0.85, z + r * 0.2), r * 0.22, r * 0.55, "Body", rot=(-60, sd * 25, 0))
    f.sphere(BC, BR, "Body")
    f.sphere((0, front(BC, BR, 0, 0.30, -0.06), 0.30), (0.14, 0.08, 0.19), "Cream")      # pale belly
    f.sphere((0, -0.01, 0.50), (0.15, 0.14, 0.08), "Body")
    f.sphere(HC, HR, "Body")
    for sd in (-1, 1):
        f.sphere((sd * 0.10, front(HC, HR, sd * 0.10, 0.61, -0.03), 0.61), (0.075, 0.06, 0.06), "Cream")   # puffed cheeks
        eye(f, HC, HR, sd * 0.07, 0.70, 0.03)
        f.sphere((sd * 0.125, front(HC, HR, sd * 0.125, 0.64, 0.0), 0.64), (0.028, 0.012, 0.02), "Nose", subd=0)
        f.cone((sd * 0.10, -0.02, 0.84), 0.045, 0.14, "Body", rot=(0, sd * 12, 0))      # pointed ears
        f.cone((sd * 0.108, -0.03, 0.92), 0.02, 0.07, "Ink", rot=(0, sd * 14, 0))        # ear tufts
    f.sphere((0, front(HC, HR, 0, 0.62, -0.03), 0.62), (0.06, 0.05, 0.045), "Cream")     # muzzle
    f.sphere((0, front(HC, HR, 0, 0.635, 0.035), 0.64), (0.024, 0.016, 0.018), "Nose", subd=0)
    for sd in (-1, 1):
        f.cube((sd * 0.012, front(HC, HR, sd * 0.012, 0.585, 0.025), 0.578), (0.011, 0.006, 0.018), "Bone", bevel=0.004, subd=0)   # buck teeth
    f.tube([(-0.03, front(HC, HR, -0.03, 0.60, 0.03), 0.60), (0, front(HC, HR, 0, 0.598, 0.035), 0.596), (0.03, front(HC, HR, 0.03, 0.60, 0.03), 0.60)], 0.005, "Ink")
    # a sooty scarf and a satchel of acorns
    f.torus((0, -0.01, 0.50), 0.15, 0.03, "Blanket", scale=(1, 0.95, 0.8))
    f.limb((-0.08, -0.14, 0.49), (-0.11, -0.17, 0.38), 0.03, 0.025, "Blanket")
    f.tube([(-0.17, -0.10, 0.50), (0.0, -0.19, 0.38), (0.19, -0.05, 0.20)], 0.012, "Leather")
    f.cube((0.20, -0.05, 0.18), (0.055, 0.04, 0.05), "Leather", bevel=0.015)
    f.sphere((0.20, -0.07, 0.245), (0.03, 0.03, 0.026), "Wood", subd=0)
    f.sphere((0.20, -0.07, 0.27), (0.034, 0.034, 0.014), "Leather", subd=0)
    # arms: both paws clutching a big lit matchstick held up like a torch
    for sd in (-1, 1):
        sh, hd = (sd * 0.16, -0.04, 0.44), (sd * 0.05, -0.22, 0.38 + (0.08 if sd == 1 else 0.0))
        f.limb(sh, hd, 0.045, 0.035, "Body")
        f.sphere(hd, (0.04, 0.035, 0.04), "Body")
    f.limb((0.02, -0.24, 0.24), (0.06, -0.26, 0.86), 0.018, 0.018, "Wood")
    f.sphere((0.065, -0.262, 0.88), (0.035, 0.035, 0.05), "Hell")
    f.sphere((0.068, -0.265, 0.95), (0.045, 0.045, 0.07), "Ember", subd=1)
    f.cone((0.07, -0.266, 1.03), 0.035, 0.12, "Flame")

preview = []
def build(name, fn, x, ratio=0.5):
    cc.parts = []
    fn()
    objs = export_groups({name: cc.parts}, os.path.join(OUT_DIR, name + ".fbx"), decimate_over=400, ratio=ratio)
    for o in objs: o.location.x += x
    preview.extend(objs)
    cc.parts = []

build("Tanuki", build_tanuki, -2.1)
build("BandOfTroublemakers", build_band, -0.7, ratio=0.32)
build("EmperorPenguin", build_emperor, 0.9)
build("Squirrel", build_squirrel, 2.2)
render_preview(OUT_PNG, (0.0, -6.2, 1.9), (0.0, 0.0, 0.55), size=(1600, 640), lens=36)
print("done")
