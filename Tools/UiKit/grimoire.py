"""The Goat Cabal's Grimoire, redrawn: a tooled oxblood leather cover with a gilt sigil and corner guards, and aged
parchment pages (fibres, foxing, darkened deckled edges, a red ruled frame, an inked sigil and faded script).
Writes Assets/Resources/Grimoire/grimoire_{cover,left,right,flip}.png at twice the old size (same aspect).
Run: python3 Tools/UiKit/grimoire.py"""
import math, os, random
import numpy as np
import cairocffi as cairo
from PIL import Image, ImageFilter, ImageChops

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
OUT = os.path.join(ROOT, 'Assets', 'Resources', 'Grimoire')
rng = np.random.default_rng(66)

def noise(w, h, scale, seed):
    r = np.random.default_rng(seed)
    n = r.normal(0, 1, (h // scale + 3, w // scale + 3)).astype(np.float32)
    im = Image.fromarray(((n * 40) + 128).clip(0, 255).astype(np.uint8)).resize((w + 3 * scale, h + 3 * scale), Image.BICUBIC)
    a = (np.array(im).astype(np.float32)[:h, :w] - 128) / 40
    return a

def fbm(w, h, seed, octaves=((96, 1.0), (32, 0.6), (8, 0.35), (2, 0.2))):
    return sum(noise(w, h, s, seed + i) * a for i, (s, a) in enumerate(octaves))

def surface(w, h):
    s = cairo.ImageSurface(cairo.FORMAT_ARGB32, w, h); return s, cairo.Context(s)

def to_rgba(s):
    w, h = s.get_width(), s.get_height()
    a = np.frombuffer(s.get_data(), np.uint8).reshape(h, w, 4).astype(np.float32)
    al = a[..., 3:4]; rgb = a[..., [2, 1, 0]]
    rgb = np.where(al > 0, rgb * 255.0 / np.maximum(al, 1), 0)
    return np.concatenate([rgb, al], -1)

def comp(base, over):
    """alpha-composite float RGBA arrays"""
    a = over[..., 3:4] / 255.0
    out = base.copy(); out[..., :3] = base[..., :3] * (1 - a) + over[..., :3] * a
    out[..., 3:4] = np.maximum(base[..., 3:4], over[..., 3:4])
    return out

def rrect(c, x, y, w, h, r):
    c.new_sub_path(); c.arc(x + w - r, y + r, r, -math.pi / 2, 0); c.arc(x + w - r, y + h - r, r, 0, math.pi / 2)
    c.arc(x + r, y + h - r, r, math.pi / 2, math.pi); c.arc(x + r, y + r, r, math.pi, 1.5 * math.pi); c.close_path()

def sigil(c, cx, cy, R, line):
    """the Cabal's mark: goat horns over a ringed pentagram"""
    c.set_line_width(line)
    c.arc(cx, cy, R, 0, 2 * math.pi); c.stroke()
    c.arc(cx, cy, R * 0.86, 0, 2 * math.pi); c.stroke()
    pts = [(cx + math.cos(-math.pi / 2 + k * 4 * math.pi / 5) * R * 0.84, cy + math.sin(-math.pi / 2 + k * 4 * math.pi / 5) * R * 0.84) for k in range(5)]
    c.move_to(*pts[0]); [c.line_to(*p) for p in pts[1:]]; c.close_path(); c.stroke()
    for k in range(24):
        a = k * 2 * math.pi / 24
        c.arc(cx + math.cos(a) * R * 0.93, cy + math.sin(a) * R * 0.93, line * 0.55, 0, 2 * math.pi); c.fill()
    for sgn in (-1, 1):   # horns
        c.move_to(cx + sgn * R * 0.45, cy - R * 0.92)
        c.curve_to(cx + sgn * R * 0.6, cy - R * 1.55, cx + sgn * R * 1.35, cy - R * 1.6, cx + sgn * R * 1.45, cy - R * 1.05)
        c.stroke()

def cover():
    W, H = 840, 1080
    lum = fbm(W, H, 3)
    base = np.zeros((H, W, 4), np.float32)
    leather = np.array([92, 18, 22], np.float32)
    base[..., :3] = leather + lum[..., None] * np.array([14, 5, 5])
    # pebbled grain
    peb = noise(W, H, 2, 9) * 7
    base[..., :3] += peb[..., None]
    base[..., 3] = 255
    # vignette and worn lighter edges
    yy, xx = np.mgrid[0:H, 0:W]
    d = np.minimum(np.minimum(xx, W - 1 - xx), np.minimum(yy, H - 1 - yy)).astype(np.float32)
    wear = np.clip(1 - d / 26, 0, 1) * (0.5 + 0.5 * np.clip(noise(W, H, 6, 4), -1, 1))
    base[..., :3] += wear[..., None] * np.array([70, 40, 28])
    vig = ((xx - W / 2) / (W / 2)) ** 2 + ((yy - H / 2) / (H / 2)) ** 2
    base[..., :3] *= (1 - 0.28 * np.clip(vig, 0, 1.4))[..., None]
    # spine: darker strip with raised bands
    spine = xx < 70
    base[spine, :3] *= 0.72
    for by in (150, 300, 780, 930):
        band = (np.abs(yy - by) < 10) & spine
        base[band, :3] *= 1.35
        base[(np.abs(yy - by - 12) < 3) & spine, :3] *= 0.6
    # blind tooling: double frame embossed (light above-left, dark below-right)
    s, c = surface(W, H)
    for (off, col) in ((-1.5, (1, 0.8, 0.7, 0.18)), (1.5, (0, 0, 0, 0.45))):
        c.set_source_rgba(*col)
        for inset in (96, 112):
            rrect(c, inset + off, 34 + inset - 70 + off, W - inset - 40 - (inset - 70) - 0, H - 2 * (inset - 36), 10); c.set_line_width(3); c.stroke()
        # diamond lattice inside the frame, very faint
        c.set_line_width(1.5)
        for k in range(-12, 14):
            c.move_to(130 + k * 60 + off, 90 + off); c.line_to(130 + k * 60 + 900 + off, 990 + off)
            c.move_to(130 + k * 60 + off, 990 + off); c.line_to(130 + k * 60 + 900 + off, 90 + off)
        c.save(); c.stroke(); c.restore()
    over = to_rgba(s)
    # the lattice only inside the inner frame
    mask = np.zeros((H, W), np.float32); mask[150:H - 150, 150:W - 110] = 1
    over[..., 3] *= np.where((xx > 150) & (xx < W - 110) & (yy > 150) & (yy < H - 150), 0.35, 1.0)
    base = comp(base, over)
    # gilt: sigil and corner guards, with a metal gradient and a bevel
    s, c = surface(W, H)
    c.set_source_rgba(1, 1, 1, 1)
    sigil(c, W / 2 + 18, H / 2 + 40, 150, 9)
    for (x, y, sx, sy) in ((84, 36, 1, 1), (W - 30, 36, -1, 1), (84, H - 36, 1, -1), (W - 30, H - 36, -1, -1)):
        c.move_to(x, y); c.line_to(x + sx * 120, y); c.line_to(x + sx * 120, y + sy * 18); c.line_to(x + sx * 18, y + sy * 18)
        c.line_to(x + sx * 18, y + sy * 120); c.line_to(x, y + sy * 120); c.close_path(); c.fill()
        c.arc(x + sx * 40, y + sy * 40, 13, 0, 2 * math.pi); c.fill()
    gmask = to_rgba(s)[..., 3] / 255.0
    gold = np.zeros((H, W, 4), np.float32)
    g = np.clip((yy / H) * 0.7 + 0.3 * np.sin(xx / 40.0 + yy / 55.0), 0, 1)
    gold[..., 0] = 236 - 90 * g; gold[..., 1] = 196 - 90 * g; gold[..., 2] = 110 - 60 * g
    # bevel: light from top-left using the mask's gradient
    m = Image.fromarray((gmask * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(2.2))
    ma = np.array(m).astype(np.float32) / 255
    gy, gx = np.gradient(ma)
    shade = np.clip(-(gx + gy) * 9, -1, 1)
    gold[..., :3] += shade[..., None] * 70
    gold[..., 3] = gmask * 255
    # a soft shadow under the gilt
    sh = np.zeros((H, W, 4), np.float32); sh[..., 3] = np.array(Image.fromarray((gmask * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(4))).astype(np.float32) * 0.6
    sh = np.roll(np.roll(sh, 3, 0), 3, 1)
    base = comp(base, sh); base = comp(base, gold)
    # rounded outer corners
    s, c = surface(W, H); rrect(c, 0, 0, W, H, 24); c.set_source_rgba(1, 1, 1, 1); c.fill()
    base[..., 3] = to_rgba(s)[..., 3]
    save(base, 'grimoire_cover')

def parchment(W, H, seed, gutter_left):
    yy, xx = np.mgrid[0:H, 0:W]
    lum = fbm(W, H, seed)
    p = np.zeros((H, W, 4), np.float32)
    p[..., 0] = 234 + lum * 6; p[..., 1] = 218 + lum * 7; p[..., 2] = 178 + lum * 9; p[..., 3] = 255
    # fibres
    fib = noise(W, H, 1, seed + 7)
    fib = np.array(Image.fromarray(((fib * 30) + 128).clip(0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur((6, 0.6)) if False else ImageFilter.BoxBlur(1))).astype(np.float32)
    p[..., :3] += ((fib - 128) / 30 * 4)[..., None]
    # foxing: a few brown spots
    r = random.Random(seed)
    s, c = surface(W, H)
    for _ in range(18):
        x, y, rad = r.uniform(0, W), r.uniform(0, H), r.uniform(4, 26)
        g = cairo.RadialGradient(x, y, 0, x, y, rad); g.add_color_stop_rgba(0, 0.55, 0.36, 0.16, r.uniform(0.08, 0.22)); g.add_color_stop_rgba(1, 0.55, 0.36, 0.16, 0)
        c.set_source(g); c.arc(x, y, rad, 0, 2 * math.pi); c.fill()
    p = comp(p, to_rgba(s))
    # darker edges, and the gutter shadow on the binding side
    d = np.minimum(np.minimum(xx, W - 1 - xx), np.minimum(yy, H - 1 - yy)).astype(np.float32)
    edge = np.clip(1 - d / 60, 0, 1) ** 1.6
    p[..., :3] *= (1 - 0.30 * edge)[..., None]
    gx = (xx if gutter_left else (W - 1 - xx)).astype(np.float32)
    gut = np.clip(1 - gx / 110, 0, 1) ** 2
    p[..., :3] *= (1 - 0.35 * gut)[..., None]
    # deckled edge: a ragged alpha on the outer three sides
    rag = (noise(W, H, 3, seed + 3) * 3 + 6)
    outer = np.minimum(np.minimum(yy, H - 1 - yy), (W - 1 - xx) if gutter_left else xx).astype(np.float32)
    p[..., 3] = np.clip((outer - rag) * 80, 0, 255)
    return p

def ink_layer(W, H, draw):
    s, c = surface(W, H); draw(c); return to_rgba(s)

def ruled(c, W, H):
    c.set_source_rgba(0.55, 0.12, 0.10, 0.75); c.set_line_width(3); c.rectangle(38, 38, W - 76, H - 76); c.stroke()
    c.set_line_width(1.2); c.rectangle(50, 50, W - 100, H - 100); c.stroke()
    # corner flourishes
    for (x, y, sx, sy) in ((50, 50, 1, 1), (W - 50, 50, -1, 1), (50, H - 50, 1, -1), (W - 50, H - 50, -1, -1)):
        c.move_to(x, y + sy * 46); c.curve_to(x + sx * 4, y + sy * 14, x + sx * 14, y + sy * 4, x + sx * 46, y); c.stroke()
        c.arc(x + sx * 14, y + sy * 14, 4, 0, 2 * math.pi); c.fill()

def script_lines(c, x0, y0, x1, y1, seed, alpha):
    r = random.Random(seed)
    c.set_source_rgba(0.28, 0.13, 0.08, alpha); c.set_line_width(2.2)
    y = y0
    while y < y1:
        x = x0 + r.uniform(0, 10)
        while x < x1 - 30:
            wl = r.uniform(18, 70)
            c.move_to(x, y)
            for k in range(int(wl / 6)):
                c.line_to(x + k * 6 + 3, y + r.uniform(-4, 4)); c.line_to(x + k * 6 + 6, y + r.uniform(-1, 1))
            c.stroke(); x += wl + r.uniform(10, 18)
        y += 30

def left():
    W, H = 800, 1040
    p = parchment(W, H, 21, gutter_left=False)
    def draw(c):
        ruled(c, W, H)
        c.set_source_rgba(0.50, 0.10, 0.08, 0.9); sigil(c, W / 2, H / 2 + 30, 170, 5)
        # faded notes around the sigil
        script_lines(c, 90, 90, W - 90, 200, 5, 0.35)
        script_lines(c, 90, H - 190, W - 90, H - 80, 6, 0.35)
        # little marks at the pentagram points
        r = random.Random(3)
        c.set_source_rgba(0.30, 0.14, 0.08, 0.6); c.set_line_width(2)
        for k in range(5):
            a = -math.pi / 2 + k * 2 * math.pi / 5
            x, y = W / 2 + math.cos(a) * 230, H / 2 + 30 + math.sin(a) * 230
            c.move_to(x - 10, y - 10); c.line_to(x + 10, y + 10); c.move_to(x + 10, y - 10); c.line_to(x - 10, y + 10); c.stroke()
    p = comp(p, ink_layer(W, H, draw))
    save(p, 'grimoire_left')

def right():
    W, H = 800, 1040
    p = parchment(W, H, 31, gutter_left=True)
    p = comp(p, ink_layer(W, H, lambda c: ruled(c, W, H)))
    save(p, 'grimoire_right')

def flip():
    W, H = 800, 1040
    p = parchment(W, H, 41, gutter_left=True)
    def draw(c):
        ruled(c, W, H)
        # an illuminated drop capital and lines of script
        c.set_source_rgba(0.50, 0.10, 0.08, 0.9); c.rectangle(80, 80, 110, 110); c.fill()
        c.set_source_rgba(0.89, 0.75, 0.42, 1); c.set_line_width(4); c.rectangle(88, 88, 94, 94); c.stroke()
        c.select_font_face('Georgia', cairo.FONT_SLANT_NORMAL, cairo.FONT_WEIGHT_BOLD); c.set_font_size(84); c.move_to(102, 168); c.show_text('C')
        script_lines(c, 210, 100, W - 80, 200, 11, 0.6)
        script_lines(c, 80, 220, W - 80, H - 90, 12, 0.6)
    p = comp(p, ink_layer(W, H, draw))
    save(p, 'grimoire_flip')

def save(a, name):
    Image.fromarray(np.clip(a, 0, 255).astype(np.uint8), 'RGBA').save(os.path.join(OUT, name + '.png'))
    print('wrote', name)

if __name__ == '__main__':
    cover(); left(); right(); flip()
