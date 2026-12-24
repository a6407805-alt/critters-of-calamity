"""Tileable textures for the board's tiles (overgrown-ruin jungle look): jungle floor, mossy flagstones, a shallow
stream over pebbles, scorched ground with embers, a miasma bog, glacier ice, fallen leaves, a cart track, and the
earth of the tile sides. Every texture wraps seamlessly (noise is made periodic, shapes are drawn wrapped).
Writes Assets/Resources/Board/*.png.   Run: python3 Tools/UiKit/board_textures.py"""
import math, os, random, sys
import numpy as np
import cairocffi as cairo
from PIL import Image, ImageFilter

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
OUT = os.path.join(ROOT, 'Assets', 'Resources', 'Board')
os.makedirs(OUT, exist_ok=True)
N = 1024

def pnoise(n, sigma, seed):
    """periodic smooth noise in [-1,1]-ish: white noise low-passed in Fourier space"""
    r = np.random.default_rng(seed)
    w = r.normal(0, 1, (n, n))
    f = np.fft.fftfreq(n)
    fx, fy = np.meshgrid(f, f)
    g = np.exp(-(fx ** 2 + fy ** 2) * (2 * math.pi * sigma) ** 2 / 2)
    out = np.real(np.fft.ifft2(np.fft.fft2(w) * g))
    return out / (out.std() + 1e-6)

def fbm(n, seed, scales=((90, 1.0), (30, 0.5), (10, 0.3), (3, 0.15))):
    return sum(pnoise(n, s, seed + i) * a for i, (s, a) in enumerate(scales)) / sum(a for _, a in scales)

def surface():
    s = cairo.ImageSurface(cairo.FORMAT_ARGB32, N, N); return s, cairo.Context(s)

def layer(s):
    a = np.frombuffer(s.get_data(), np.uint8).reshape(N, N, 4).astype(np.float32)
    al = a[..., 3:4]; rgb = a[..., [2, 1, 0]]
    rgb = np.where(al > 0, rgb * 255.0 / np.maximum(al, 1), 0)
    return np.concatenate([rgb, al], -1)

def over(base, top):
    a = top[..., 3:4] / 255.0
    base[..., :3] = base[..., :3] * (1 - a) + top[..., :3] * a
    return base

def shadowed(base, top, off=4, blur=3, strength=0.45):
    """composite a layer with a soft drop shadow (light from the top-left)"""
    sh = Image.fromarray(top[..., 3].astype(np.uint8)).filter(ImageFilter.GaussianBlur(blur))
    sh = np.roll(np.roll(np.array(sh).astype(np.float32), off, 0), off, 1) / 255.0 * strength
    base[..., :3] *= (1 - sh)[..., None]
    return over(base, top)

def wrapped(c, draw, x, y, margin=120):
    """draw a shape at (x, y) and at its wrapped copies near the edges"""
    for dx in (-N, 0, N):
        for dy in (-N, 0, N):
            X, Y = x + dx, y + dy
            if -margin < X < N + margin and -margin < Y < N + margin:
                c.save(); c.translate(X, Y); draw(c); c.restore()

def base_rgb(col, lum, amt):
    b = np.zeros((N, N, 3), np.float32); b[...] = col
    b += lum[..., None] * np.array(amt, np.float32)
    return b

def save(rgb, name):
    Image.fromarray(np.clip(rgb, 0, 255).astype(np.uint8), 'RGB').save(os.path.join(OUT, name + '.png'))
    print('wrote', name)

def periodic_voronoi(n_pts, seed, n=N):
    """distance to the nearest and second nearest seed (wrapping), and the nearest seed's index"""
    r = np.random.default_rng(seed)
    pts = r.uniform(0, n, (n_pts, 2))
    yy, xx = np.mgrid[0:n, 0:n].astype(np.float32)
    d1 = np.full((n, n), 1e9, np.float32); d2 = np.full((n, n), 1e9, np.float32); idx = np.zeros((n, n), np.int32)
    for i, (px, py) in enumerate(pts):
        dx = np.abs(xx - px); dx = np.minimum(dx, n - dx)
        dy = np.abs(yy - py); dy = np.minimum(dy, n - dy)
        d = np.sqrt(dx * dx + dy * dy)
        closer = d < d1
        d2 = np.where(closer, d1, np.minimum(d2, d))
        idx = np.where(closer, i, idx)
        d1 = np.where(closer, d, d1)
    return d1, d2, idx

# ------------------------------------------------------------------ jungle floor
def frond(c, length, width, col, col2):
    c.set_line_width(2.2); c.set_source_rgba(*col2, 1)
    c.move_to(0, 0); c.curve_to(length * 0.3, -length * 0.05, length * 0.7, length * 0.02, length, length * 0.08); c.stroke()
    k = 9
    for i in range(1, k):
        t = i / k
        x = length * t; y = length * 0.08 * t * t
        w = width * (1 - t * 0.85)
        for s in (-1, 1):
            c.move_to(x, y); c.curve_to(x + w * 0.4, y + s * w * 0.6, x + w * 0.9, y + s * w * 0.9, x + w * 1.1, y + s * w * 0.8)
            c.curve_to(x + w * 0.7, y + s * w * 0.3, x + w * 0.4, y + s * w * 0.1, x, y)
            c.set_source_rgba(*col, 1); c.fill()

def broadleaf(c, length, width, col, vein):
    c.move_to(0, 0); c.curve_to(length * 0.25, -width, length * 0.75, -width, length, 0)
    c.curve_to(length * 0.75, width, length * 0.25, width, 0, 0); c.set_source_rgba(*col, 1); c.fill()
    c.set_line_width(1.6); c.set_source_rgba(*vein, 0.8); c.move_to(0, 0); c.line_to(length * 0.95, 0); c.stroke()
    c.set_line_width(1.0)
    for i in range(1, 6):
        x = length * i / 6
        for s in (-1, 1): c.move_to(x, 0); c.line_to(x + length * 0.1, s * width * 0.55); c.stroke()

def jungle(seed=1, name='tile_jungle', tint=1.0):
    r = random.Random(seed)
    lum = fbm(N, seed)
    b = base_rgb((44, 62, 30), lum, (12, 16, 7))
    soil = np.clip(pnoise(N, 40, seed + 9), -2, 2)
    b = b * (1 - 0.25 * np.clip(soil, 0, 1))[..., None] + np.array([58, 44, 28]) * 0.25 * np.clip(soil, 0, 1)[..., None]
    b = np.concatenate([b, np.full((N, N, 1), 255, np.float32)], -1)
    # litter: small brown and dark leaves
    s, c = surface()
    for _ in range(420):
        x, y, a = r.uniform(0, N), r.uniform(0, N), r.uniform(0, 6.3)
        col = r.choice([(0.36, 0.27, 0.15), (0.30, 0.34, 0.16), (0.42, 0.33, 0.18), (0.22, 0.30, 0.14)])
        L = r.uniform(14, 30)
        wrapped(c, lambda c, a=a, col=col, L=L: (c.rotate(a), broadleaf(c, L, L * 0.35, col, (0.15, 0.12, 0.08))), x, y)
    b = shadowed(b, layer(s), off=2, blur=1.5, strength=0.35)
    # moss cushions
    moss = pnoise(N, 14, seed + 3)
    m = np.clip((moss - 0.6) * 2.5, 0, 1)
    b[..., :3] = b[..., :3] * (1 - m[..., None]) + (np.array([84, 122, 46]) + lum[..., None] * 18) * m[..., None]
    # ferns and broad leaves
    s, c = surface()
    for _ in range(46):
        x, y = r.uniform(0, N), r.uniform(0, N)
        n = r.randint(4, 7); L = r.uniform(70, 120)
        g = r.choice([(0.30, 0.55, 0.20), (0.24, 0.46, 0.17), (0.36, 0.60, 0.24)])
        g2 = tuple(v * 0.6 for v in g)
        a0 = r.uniform(0, 6.3)
        def fern(c, n=n, L=L, g=g, g2=g2, a0=a0):
            for k in range(n):
                c.save(); c.rotate(a0 + k * 2 * math.pi / n + r.uniform(-0.2, 0.2)); frond(c, L * r.uniform(0.8, 1.1), L * 0.16, g, g2); c.restore()
        wrapped(c, fern, x, y, margin=160)
    for _ in range(30):
        x, y, a = r.uniform(0, N), r.uniform(0, N), r.uniform(0, 6.3)
        L = r.uniform(50, 90)
        g = r.choice([(0.20, 0.42, 0.18), (0.27, 0.50, 0.22)])
        wrapped(c, lambda c, a=a, L=L, g=g: (c.rotate(a), broadleaf(c, L, L * 0.38, g, (0.55, 0.70, 0.35))), x, y)
    b = shadowed(b, layer(s), off=5, blur=4, strength=0.5)
    # tiny flowers and pebbles
    s, c = surface()
    for _ in range(70):
        x, y = r.uniform(0, N), r.uniform(0, N)
        col = r.choice([(0.92, 0.36, 0.42), (0.98, 0.85, 0.35), (0.96, 0.94, 0.88)])
        def fl(c, col=col):
            for k in range(5):
                a = k * 1.2566; c.arc(math.cos(a) * 4, math.sin(a) * 4, 3.2, 0, 6.3); c.set_source_rgba(*col, 1); c.fill()
            c.arc(0, 0, 2.2, 0, 6.3); c.set_source_rgba(0.95, 0.75, 0.2, 1); c.fill()
        wrapped(c, fl, x, y)
    b = shadowed(b, layer(s), off=1, blur=1, strength=0.3)
    save(b[..., :3] * tint, name)

# ------------------------------------------------------------------ mossy flagstones
def ruin():
    d1, d2, idx = periodic_voronoi(46, 5)
    edge = d2 - d1
    r = np.random.default_rng(6)
    tone = r.uniform(-1, 1, 46)
    lum = fbm(N, 7)
    stone = np.zeros((N, N, 3), np.float32)
    base = np.array([150, 144, 126], np.float32)
    stone[...] = base
    stone += (tone[idx] * 14)[..., None] * np.array([1.0, 1.0, 0.9])
    stone += lum[..., None] * np.array([10, 10, 9])
    # bevel: lighter near the top-left of each stone's edge, darker toward the joint
    bev = np.clip(edge / 14.0, 0, 1)
    stone *= (0.72 + 0.28 * bev)[..., None]
    # joints: dark earth filled with moss
    joint = np.clip(1 - edge / 7.0, 0, 1)
    mossy = np.clip(pnoise(N, 10, 8) * 0.8 + 0.6, 0, 1)
    jc = np.array([40, 46, 26], np.float32) * (1 - mossy[..., None]) + np.array([86, 118, 48], np.float32) * mossy[..., None]
    stone = stone * (1 - joint[..., None]) + jc * joint[..., None]
    # moss creeping over the stones from the joints
    creep = np.clip(1 - edge / 28.0, 0, 1) * np.clip(pnoise(N, 16, 9) - 0.2, 0, 1)
    stone = stone * (1 - creep[..., None] * 0.8) + np.array([92, 128, 52]) * creep[..., None] * 0.8
    # lichen spots
    lich = np.clip((pnoise(N, 4, 10) - 1.8) * 3, 0, 1)
    stone = stone * (1 - lich[..., None] * 0.7) + np.array([182, 190, 120]) * lich[..., None] * 0.7
    b = np.concatenate([stone, np.full((N, N, 1), 255, np.float32)], -1)
    # cracks
    s, c = surface(); rr = random.Random(5)
    for _ in range(26):
        x, y = rr.uniform(0, N), rr.uniform(0, N)
        def crack(c):
            c.set_source_rgba(0.13, 0.12, 0.10, 0.85); c.set_line_width(1.8)
            px, py = 0, 0; c.move_to(0, 0)
            a = rr.uniform(0, 6.3)
            for k in range(rr.randint(4, 9)):
                a += rr.uniform(-0.7, 0.7); px += math.cos(a) * rr.uniform(8, 18); py += math.sin(a) * rr.uniform(8, 18); c.line_to(px, py)
            c.stroke()
        wrapped(c, crack, x, y)
    b = over(b, layer(s))
    # a few ferns sprouting from the joints
    s, c = surface()
    for _ in range(14):
        x, y = rr.uniform(0, N), rr.uniform(0, N)
        def sprout(c):
            for k in range(5):
                c.save(); c.rotate(k * 1.25 + rr.uniform(-0.2, 0.2)); frond(c, rr.uniform(34, 56), 8, (0.32, 0.56, 0.22), (0.2, 0.34, 0.14)); c.restore()
        wrapped(c, sprout, x, y)
    b = shadowed(b, layer(s), off=3, blur=2.5, strength=0.45)
    save(b[..., :3], 'tile_ruin')

# ------------------------------------------------------------------ shallow stream
def stream():
    d1, d2, idx = periodic_voronoi(260, 11)
    r = np.random.default_rng(12)
    tone = r.uniform(-1, 1, 260)
    peb = np.zeros((N, N, 3), np.float32)
    pcol = np.array([[120, 112, 96], [96, 92, 84], [140, 128, 104], [80, 86, 78]], np.float32)
    peb[...] = pcol[(idx % 4)] + (tone[idx] * 10)[..., None]
    rad = np.clip((d2 - d1) / 10.0, 0, 1)
    peb *= (0.55 + 0.45 * rad)[..., None]
    pebimg = Image.fromarray(np.clip(peb, 0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(2.2))
    peb = np.array(pebimg).astype(np.float32)
    # water colour over the bed, with depth variation
    depth = np.clip(pnoise(N, 70, 13) * 0.5 + 0.5, 0, 1)
    water = np.array([38, 110, 128], np.float32) * (1 - depth[..., None]) + np.array([22, 72, 100], np.float32) * depth[..., None]
    col = peb * (0.42 - 0.18 * depth[..., None]) + water * (0.58 + 0.18 * depth[..., None])
    # caustics: bright web from two warped voronoi layers
    e1, e2, _ = periodic_voronoi(90, 14)
    ca = np.clip(1 - (e2 - e1) / 5.0, 0, 1) ** 2
    warp = pnoise(N, 30, 15)
    ca = np.roll(ca, 7, 0) * 0.6 + ca * 0.4
    col += (ca * (0.5 + 0.5 * np.clip(warp, -1, 1)))[..., None] * np.array([70, 110, 110]) * 0.55
    # surface glints
    gl = np.clip((pnoise(N, 3, 16) - 2.2) * 4, 0, 1)
    col += gl[..., None] * 60
    save(col, 'tile_stream')

# ------------------------------------------------------------------ scorched ground with embers
def fire():
    lum = fbm(N, 21)
    col = base_rgb((40, 32, 28), lum, (10, 8, 7))
    ash = np.clip(pnoise(N, 22, 22) * 0.9, 0, 1)
    col = col * (1 - ash[..., None] * 0.6) + np.array([118, 110, 104]) * ash[..., None] * 0.6
    d1, d2, _ = periodic_voronoi(70, 23)
    crack = np.clip(1 - (d2 - d1) / 4.0, 0, 1)
    hot = np.clip(pnoise(N, 26, 24) + 0.3, 0, 1)
    glow = crack * hot
    gimg = Image.fromarray((glow * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(6))
    halo = np.array(gimg).astype(np.float32) / 255.0
    col += halo[..., None] * np.array([200, 70, 10]) * 0.9
    col = col * (1 - glow[..., None]) + np.array([255, 170, 60]) * glow[..., None]
    # charred twigs
    b = np.concatenate([col, np.full((N, N, 1), 255, np.float32)], -1)
    s, c = surface(); rr = random.Random(25)
    for _ in range(60):
        x, y, a = rr.uniform(0, N), rr.uniform(0, N), rr.uniform(0, 6.3)
        L = rr.uniform(20, 60)
        def tw(c, a=a, L=L):
            c.rotate(a); c.set_source_rgba(0.08, 0.07, 0.06, 1); c.set_line_width(rr.uniform(3, 6)); c.move_to(0, 0); c.line_to(L, rr.uniform(-6, 6)); c.stroke()
        wrapped(c, tw, x, y)
    b = shadowed(b, layer(s), off=2, blur=2, strength=0.4)
    save(b[..., :3], 'tile_fire')

# ------------------------------------------------------------------ miasma bog
def miasma():
    lum = fbm(N, 31)
    swirl = pnoise(N, 50, 32)
    col = base_rgb((62, 54, 74), lum, (14, 10, 16))
    sl = np.clip(swirl * 0.6 + 0.3, 0, 1)
    col = col * (1 - sl[..., None]) + (np.array([96, 128, 60]) + lum[..., None] * 16) * sl[..., None]
    b = np.concatenate([col, np.full((N, N, 1), 255, np.float32)], -1)
    s, c = surface(); rr = random.Random(33)
    for _ in range(90):   # bubbles
        x, y, rad = rr.uniform(0, N), rr.uniform(0, N), rr.uniform(4, 16)
        def bub(c, rad=rad):
            c.arc(0, 0, rad, 0, 6.3); c.set_source_rgba(0.62, 0.78, 0.42, 0.55); c.set_line_width(2); c.stroke()
            c.arc(-rad * 0.35, -rad * 0.35, rad * 0.25, 0, 6.3); c.set_source_rgba(0.9, 1, 0.8, 0.6); c.fill()
        wrapped(c, bub, x, y)
    for _ in range(16):   # bones
        x, y, a = rr.uniform(0, N), rr.uniform(0, N), rr.uniform(0, 6.3)
        def bone(c, a=a):
            c.rotate(a); c.set_source_rgba(0.88, 0.85, 0.74, 1); c.set_line_width(6); c.move_to(-16, 0); c.line_to(16, 0); c.stroke()
            for sx in (-1, 1):
                for sy in (-1, 1): c.arc(sx * 17, sy * 4, 4.5, 0, 6.3); c.fill()
        wrapped(c, bone, x, y)
    b = shadowed(b, layer(s), off=2, blur=2, strength=0.4)
    save(b[..., :3], 'tile_miasma')

# ------------------------------------------------------------------ glacier ice
def glacier():
    lum = fbm(N, 41)
    col = base_rgb((176, 214, 232), lum, (14, 12, 10))
    d1, d2, _ = periodic_voronoi(34, 42)
    e = d2 - d1
    crack = np.clip(1 - e / 3.0, 0, 1)
    col = col * (1 - crack[..., None] * 0.5) + np.array([90, 140, 170]) * crack[..., None] * 0.5
    hi = np.clip(1 - np.abs(e - 5) / 3.0, 0, 1)
    col += hi[..., None] * 35
    snow = np.clip((pnoise(N, 20, 43) - 0.3) * 2.2, 0, 1)
    col = col * (1 - snow[..., None]) + (np.array([244, 248, 250]) + lum[..., None] * 4) * snow[..., None]
    sp = np.clip((pnoise(N, 1.2, 44) - 2.6) * 4, 0, 1)
    col += sp[..., None] * 80
    save(col, 'tile_glacier')

# ------------------------------------------------------------------ fallen leaves
def leaves():
    lum = fbm(N, 51)
    col = base_rgb((70, 48, 30), lum, (14, 10, 6))
    b = np.concatenate([col, np.full((N, N, 1), 255, np.float32)], -1)
    rr = random.Random(52)
    for layer_i in range(3):
        s, c = surface()
        for _ in range(520):
            x, y, a = rr.uniform(0, N), rr.uniform(0, N), rr.uniform(0, 6.3)
            L = rr.uniform(26, 52)
            colr = rr.choice([(0.72, 0.33, 0.16), (0.85, 0.60, 0.22), (0.60, 0.25, 0.12), (0.78, 0.50, 0.20), (0.52, 0.36, 0.18)])
            wrapped(c, lambda c, a=a, L=L, colr=colr: (c.rotate(a), broadleaf(c, L, L * 0.42, colr, tuple(v * 0.55 for v in colr))), x, y)
        b = shadowed(b, layer(s), off=3, blur=2.5, strength=0.45)
    save(b[..., :3], 'tile_leaves')

# ------------------------------------------------------------------ cart track (Supply Line)
def path():
    lum = fbm(N, 61)
    col = base_rgb((118, 92, 62), lum, (16, 12, 8))
    yy, xx = np.mgrid[0:N, 0:N].astype(np.float32)
    for cx in (N * 0.30, N * 0.70):   # two ruts running the length (wrapping vertically)
        d = np.abs(xx - cx - np.sin(yy / N * 2 * math.pi) * 18)
        rut = np.clip(1 - d / 26, 0, 1)
        col *= (1 - 0.35 * rut)[..., None]
    grass = np.clip((np.abs(xx - N / 2) / (N / 2) - 0.82) * 6 + pnoise(N, 8, 62) * 0.5, 0, 1)
    col = col * (1 - grass[..., None]) + np.array([86, 120, 48]) * grass[..., None]
    peb = np.clip((pnoise(N, 2.0, 63) - 2.0) * 3, 0, 1)
    col = col * (1 - peb[..., None]) + np.array([160, 150, 132]) * peb[..., None]
    save(col, 'tile_path')

# ------------------------------------------------------------------ the tile sides: layered earth, roots and stones
def side():
    yy, xx = np.mgrid[0:N, 0:N].astype(np.float32)
    lum = fbm(N, 71)
    band = np.sin(yy / N * 2 * math.pi * 6 + pnoise(N, 40, 72) * 1.2)
    col = np.zeros((N, N, 3), np.float32); col[...] = (78, 56, 36)
    col += band[..., None] * np.array([10, 8, 5]) + lum[..., None] * np.array([12, 9, 6])
    top = np.clip(1 - yy / (N * 0.16), 0, 1)   # a mossy band along the top edge
    col = col * (1 - top[..., None]) + np.array([70, 96, 40]) * top[..., None]
    b = np.concatenate([col, np.full((N, N, 1), 255, np.float32)], -1)
    s, c = surface(); rr = random.Random(73)
    for _ in range(80):
        x, y, rad = rr.uniform(0, N), rr.uniform(N * 0.2, N), rr.uniform(6, 20)
        g = rr.uniform(0.38, 0.6)
        wrapped(c, lambda c, rad=rad, g=g: (c.scale(1.4, 1), c.arc(0, 0, rad, 0, 6.3), c.set_source_rgba(g, g * 0.96, g * 0.88, 1), c.fill()), x, y)
    for _ in range(26):
        x = rr.uniform(0, N)
        def root(c):
            c.set_source_rgba(0.24, 0.17, 0.11, 1); c.set_line_width(rr.uniform(2, 5)); c.move_to(0, 0)
            px, py = 0, 0
            for k in range(6): px += rr.uniform(-20, 20); py += rr.uniform(15, 40); c.line_to(px, py)
            c.stroke()
        wrapped(c, root, x, rr.uniform(0, N * 0.1))
    b = shadowed(b, layer(s), off=2, blur=2, strength=0.4)
    save(b[..., :3], 'tile_side')

# ------------------------------------------------------------------ the forest floor past the table (soft, so it never shows a repeat)
def floor():
    lum = fbm(N, 81, scales=((160, 1.0), (60, 0.6), (20, 0.3), (5, 0.12)))
    col = base_rgb((52, 70, 34), lum, (12, 16, 7))
    soil = np.clip(pnoise(N, 90, 82) * 0.8, 0, 1)
    col = col * (1 - soil[..., None] * 0.45) + np.array([66, 52, 34]) * soil[..., None] * 0.45
    b = np.concatenate([col, np.full((N, N, 1), 255, np.float32)], -1)
    s, c = surface(); rr = random.Random(83)
    for _ in range(260):
        x, y, a = rr.uniform(0, N), rr.uniform(0, N), rr.uniform(0, 6.3)
        colr = rr.choice([(0.30, 0.36, 0.17), (0.36, 0.30, 0.18), (0.26, 0.40, 0.18)])
        L = rr.uniform(10, 22)
        wrapped(c, lambda c, a=a, L=L, colr=colr: (c.rotate(a), broadleaf(c, L, L * 0.4, colr, tuple(v * 0.6 for v in colr))), x, y)
    b = shadowed(b, layer(s), off=1, blur=1, strength=0.25)
    save(b[..., :3], 'ground_floor')

if __name__ == '__main__':
    which = sys.argv[1:] or ['jungle', 'ruin', 'stream', 'fire', 'miasma', 'glacier', 'leaves', 'path', 'side', 'floor']
    for w in which: globals()[w]()
